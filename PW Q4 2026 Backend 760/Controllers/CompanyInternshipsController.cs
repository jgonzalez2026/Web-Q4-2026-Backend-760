using System.Security.Claims;
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.DTOs;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;
// Estudiante asignado: Jesús Peña

// Aquí, se hace el controlador de la empresa y se conecta con Firebase.
[ApiController]
[Route("api/company/internships")]
[Authorize(Roles = "empresa")]
public class CompanyInternshipsController : ControllerBase
{
    private readonly FirebaseService _firebaseService;

    public CompanyInternshipsController(FirebaseService firebaseService)
    {
        _firebaseService = firebaseService;
    }

    // Aquí, se busca la empresa del usuario, se cargan sus prácticas (filtrando por estado si mandan uno) y se saca el nombre del estudiante y del puesto.
    [HttpGet]
    public async Task<IActionResult> GetMyInterns(string status = "")
    {
        var company = await GetMyCompany();
        if (company == null)
        {
            return BadRequest(new { message = "No tienes una empresa registrada" });
        }

        var snap = await _firebaseService.GetCollection("Internships")
            .WhereEqualTo("CompanyId", company.Id)
            .GetSnapshotAsync();

        var lista = new List<object>();
        foreach (var doc in snap.Documents)
        {
            var i = doc.ConvertTo<Internship>();

            if (status != "" && i.Status != status) continue;

            string estudiante = "";
            var userSnap = await _firebaseService.GetCollection("Users").Document(i.StudentId).GetSnapshotAsync();
            if (userSnap.Exists) estudiante = userSnap.ConvertTo<User>().FullName;

            string puesto = "";
            var posSnap = await _firebaseService.GetCollection("Positions").Document(i.PositionId).GetSnapshotAsync();
            if (posSnap.Exists) puesto = posSnap.ConvertTo<Position>().Title;

            /// Aquí, se revisan las entradas de bitácora de una práctica para sumar las horas pendientes y armar la respuesta con los datos del practicante.
            var logsSnap = await _firebaseService.GetCollection("LogEntries")
                .WhereEqualTo("InternshipId", i.Id)
                .GetSnapshotAsync();

            double pendientes = 0;
            foreach (var l in logsSnap.Documents)
            {
                var log = l.ConvertTo<LogEntry>();
                if (log.Status == "pendiente") pendientes = pendientes + log.Hours;
            }

            lista.Add(new
            {
                internship = i,
                studentName = estudiante,
                positionTitle = puesto,
                horasPendientes = pendientes
            });
        }

        return Ok(lista);
    }

// Aquí, se revisa que el usuario tenga empresa registrada y que la práctica exista en Firestore.
    [HttpGet("{id}/logs")]
    public async Task<IActionResult> GetLogs(string id)
    {
        var company = await GetMyCompany();
        if (company == null)
        {
            return BadRequest(new { message = "No tienes una empresa registrada" });
        }

        var snap = await _firebaseService.GetCollection("Internships").Document(id).GetSnapshotAsync();
        if (snap.Exists == false)
        {
            return NotFound(new { message = "La practica no existe" });
        }

        var internship = snap.ConvertTo<Internship>();

        /// Aquí, se comprueba que la práctica pertenezca a la empresa, se cargan las entradas de bitácora y se ordenan por fecha.
        if (internship.CompanyId != company.Id)
        {
            return StatusCode(403, new { message = "Este practicante no es de tu empresa" });
        }

        var logsSnap = await _firebaseService.GetCollection("LogEntries")
            .WhereEqualTo("InternshipId", id)
            .GetSnapshotAsync();

        var lista = new List<LogEntry>();
        foreach (var doc in logsSnap.Documents)
        {
            lista.Add(doc.ConvertTo<LogEntry>());
        }
        lista.Sort((a, b) => a.Date.CompareTo(b.Date));

        return Ok(lista);
    }

    // Aquí, se preparan las colecciones de Firebase y se abre una transacción para validar las horas sin errores de concurrencia.
    [HttpPut("logs/{logId}/validate")]
    public async Task<IActionResult> ValidateLog(string logId, ReviewLogDto dto)
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var logsCollection = _firebaseService.GetCollection("LogEntries");
        var internshipsCollection = _firebaseService.GetCollection("Internships");
        var companiesCollection = _firebaseService.GetCollection("Companies");
        var historyCollection = _firebaseService.GetCollection("History");

        FirestoreDb db = logsCollection.Database;

        string error = await db.RunTransactionAsync<string>(async transaction =>
        {
            /// Aquí, se revisa que el registro siga pendiente, que la práctica esté en curso y que quien aprueba sea el dueño de la empresa.
            var logRef = logsCollection.Document(logId);
            var logSnap = await transaction.GetSnapshotAsync(logRef);

            if (logSnap.Exists == false)
            {
                return "El registro no existe";
            }

            var log = logSnap.ConvertTo<LogEntry>();
            
            if (log.Status != "pendiente")
            {
                return "Este registro ya fue revisado (" + log.Status + ")";
            }

            var internshipRef = internshipsCollection.Document(log.InternshipId);
            var internshipSnap = await transaction.GetSnapshotAsync(internshipRef);
            var internship = internshipSnap.ConvertTo<Internship>();

            if (internship.Status != "en curso")
            {
                return "La practica ya no esta en curso";
            }
            
            var companySnap = await transaction.GetSnapshotAsync(companiesCollection.Document(internship.CompanyId));
            var company = companySnap.ConvertTo<Company>();

            if (company.UserId != userId)
            {
                return "Solo el responsable de la empresa puede validar estas horas";
            }

            /// Aquí, se actualiza el registro a validada, se suman las horas a la práctica y se guarda el movimiento en el historial.
            var cambiosLog = new Dictionary<string, object>
            {
                { "Status", "validada" },
                { "Comment", dto.Comment },
                { "ValidatedBy", userId },
                { "ValidatedAt", DateTime.UtcNow }
            };
            transaction.Update(logRef, cambiosLog);
            
            var cambiosPractica = new Dictionary<string, object>
            {
                { "ValidatedHours", internship.ValidatedHours + log.Hours },
                { "UpdatedAt", DateTime.UtcNow }
            };
            transaction.Update(internshipRef, cambiosPractica);
            
            var hRef = historyCollection.Document();
            var h = new HistoryEntry();
            h.Id = hRef.Id;
            h.Entity = "LogEntry";
            h.EntityId = logId;
            h.OldStatus = "pendiente";
            h.NewStatus = "validada";
            h.ChangedBy = userId;
            h.Comment = log.Hours + " horas validadas. " + dto.Comment;
            h.Date = DateTime.UtcNow;
            transaction.Set(hRef, h);

            return "";
        });

        if (error != "")
        {
            return BadRequest(new { message = error });
        }

        return Ok(new { message = "Horas validadas" });
    }

    // Aquí, se inicia el rechazo de un registro de bitácora, exigiendo primero que haya un motivo escrito y que no haya sido revisado antes.
    [HttpPut("logs/{logId}/reject")]
    public async Task<IActionResult> RejectLog(string logId, ReviewLogDto dto)
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        if (dto.Comment == "")
        {
            return BadRequest(new { message = "Pon un comentario de por que rechazas las horas" });
        }

        var logRef = _firebaseService.GetCollection("LogEntries").Document(logId);
        var logSnap = await logRef.GetSnapshotAsync();

        if (logSnap.Exists == false)
        {
            return NotFound(new { message = "El registro no existe" });
        }

        var log = logSnap.ConvertTo<LogEntry>();

        if (log.Status != "pendiente")
        {
            return BadRequest(new { message = "Este registro ya fue revisado (" + log.Status + ")" });
        }

        /// Aquí, se comprueba que quien revisa sea el responsable de la empresa y se marca el registro como rechazada.
        var internshipSnap = await _firebaseService.GetCollection("Internships").Document(log.InternshipId).GetSnapshotAsync();
        var internship = internshipSnap.ConvertTo<Internship>();

        var companySnap = await _firebaseService.GetCollection("Companies").Document(internship.CompanyId).GetSnapshotAsync();
        var company = companySnap.ConvertTo<Company>();

        if (company.UserId != userId)
        {
            return StatusCode(403, new { message = "Solo el responsable de la empresa puede revisar estas horas" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", "rechazada" },
            { "Comment", dto.Comment },
            { "ValidatedBy", userId },
            { "ValidatedAt", DateTime.UtcNow }
        };
        await logRef.UpdateAsync(cambios);

            /// Aquí, se guarda el movimiento en el historial y se le manda una notificación al estudiante.
        var historyDoc = _firebaseService.GetCollection("History").Document();
        var entry = new HistoryEntry();
        entry.Id = historyDoc.Id;
        entry.Entity = "LogEntry";
        entry.EntityId = logId;
        entry.OldStatus = "pendiente";
        entry.NewStatus = "rechazada";
        entry.ChangedBy = userId;
        entry.Comment = dto.Comment;
        entry.Date = DateTime.UtcNow;
        await historyDoc.SetAsync(entry);
        
        var notiDoc = _firebaseService.GetCollection("Notifications").Document();
        var noti = new Notification();
        noti.Id = notiDoc.Id;
        noti.UserId = log.StudentId;
        noti.Type = "bitacora";
        noti.Message = "Te rechazaron " + log.Hours + " horas de la bitacora: " + dto.Comment;
        noti.CreatedAt = DateTime.UtcNow;
        await notiDoc.SetAsync(noti);

        return Ok(new { message = "Horas rechazadas" });
    }

    // Aquí, se guarda la evaluación final y la nota del practicante, revisando primero que los datos enviados sean válidos y que la práctica exista.
    [HttpPost("{id}/evaluation")]
    public async Task<IActionResult> SaveEvaluation(string id, EvaluationDto dto)
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        if (dto.Evaluation == "")
        {
            return BadRequest(new { message = "Escribe la evaluacion del practicante" });
        }

        if (dto.Grade < 0 || dto.Grade > 100)
        {
            return BadRequest(new { message = "La nota tiene que ser de 0 a 100" });
        }

        var docRef = _firebaseService.GetCollection("Internships").Document(id);
        var snap = await docRef.GetSnapshotAsync();

        if (snap.Exists == false)
        {
            return NotFound(new { message = "La practica no existe" });
        }

        var internship = snap.ConvertTo<Internship>();
        
        /// Aquí, se confirma que el usuario sea el dueño de la empresa, que la práctica siga activa, que ya tenga sus horas completas y se guarda la evaluación.
        var companySnap = await _firebaseService.GetCollection("Companies").Document(internship.CompanyId).GetSnapshotAsync();
        var company = companySnap.ConvertTo<Company>();

        if (company.UserId != userId)
        {
            return StatusCode(403, new { message = "Solo el responsable de la empresa puede evaluar" });
        }

        if (internship.Status != "en curso")
        {
            return BadRequest(new { message = "La practica ya esta finalizada" });
        }
        
        if (internship.ValidatedHours < internship.RequiredHours)
        {
            return BadRequest(new { message = "El practicante todavia no completa sus horas (" + internship.ValidatedHours + " de " + internship.RequiredHours + ")" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "FinalEvaluation", dto.Evaluation },
            { "FinalGrade", dto.Grade },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        return Ok(new { message = "Evaluacion guardada, ahora la coordinacion puede cerrar la practica" });
    }

    // Aquí, se busca en Firebase cuál es la empresa asociada al usuario que inició sesión.
    private async Task<Company?> GetMyCompany()
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var userSnap = await _firebaseService.GetCollection("Users").Document(userId).GetSnapshotAsync();
        if (userSnap.Exists == false) return null;

        var user = userSnap.ConvertTo<User>();
        if (user.CompanyId == "") return null;

        var companySnap = await _firebaseService.GetCollection("Companies").Document(user.CompanyId).GetSnapshotAsync();
        if (companySnap.Exists == false) return null;

        return companySnap.ConvertTo<Company>();
    }
}
