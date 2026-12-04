using System.Security.Claims;
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// Controlador para que el estudiante acepte o rechace una oferta
// Hecho por: Jorge
// aqui esta lo mas importante del control de cupos:
// usamos una TRANSACCION de Firestore para que dos estudiantes no agarren el ultimo cupo al mismo tiempo
[ApiController]
[Route("api/offers")]
[Authorize(Roles = "estudiante")]
public class OffersController : ControllerBase
{
    private readonly FirebaseService _firebaseService;

    public OffersController(FirebaseService firebaseService)
    {
        _firebaseService = firebaseService;
    }

    // POST api/offers/{applicationId}/accept
    // el estudiante acepta la oferta. En una sola transaccion:
    //  1. se descuenta un cupo de la plaza (y si llega a 0 se cierra)
    //  2. la postulacion pasa a "aceptada"
    //  3. las demas postulaciones activas del estudiante se cancelan
    //  4. se crea la practica "en curso"
    [HttpPost("{applicationId}/accept")]
    public async Task<IActionResult> AcceptOffer(string applicationId)
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var applicationsCollection = _firebaseService.GetCollection("Applications");
        var positionsCollection = _firebaseService.GetCollection("Positions");
        var internshipsCollection = _firebaseService.GetCollection("Internships");
        var usersCollection = _firebaseService.GetCollection("Users");
        var careersCollection = _firebaseService.GetCollection("Careers");
        var historyCollection = _firebaseService.GetCollection("History");

        // sacamos la base de datos desde la coleccion para poder hacer la transaccion
        FirestoreDb db = applicationsCollection.Database;

        // la transaccion devuelve un texto: "" si todo salio bien, o el mensaje de error
        string error = await db.RunTransactionAsync<string>(async transaction =>
        {
            // ---------- PRIMERO LEEMOS TODO (en firestore hay que leer antes de escribir) ----------

            // la postulacion
            var appRef = applicationsCollection.Document(applicationId);
            var appSnap = await transaction.GetSnapshotAsync(appRef);

            if (appSnap.Exists == false)
            {
                return "La postulacion no existe";
            }

            var app = appSnap.ConvertTo<Application>();

            if (app.StudentId != studentId)
            {
                return "Esta postulacion no es tuya";
            }

            if (app.Status != "seleccionada")
            {
                return "Esta postulacion no tiene una oferta pendiente";
            }

            // la plaza
            var positionRef = positionsCollection.Document(app.PositionId);
            var positionSnap = await transaction.GetSnapshotAsync(positionRef);

            if (positionSnap.Exists == false)
            {
                return "La plaza ya no existe";
            }

            var position = positionSnap.ConvertTo<Position>();

            if (position.AvailableSlots <= 0)
            {
                return "Lo sentimos, la plaza ya no tiene cupos disponibles";
            }

            // revisamos que el estudiante no tenga otra practica activa
            var misPracticas = await transaction.GetSnapshotAsync(internshipsCollection.WhereEqualTo("StudentId", studentId));
            foreach (var doc in misPracticas.Documents)
            {
                var practica = doc.ConvertTo<Internship>();
                if (practica.Status == "en curso")
                {
                    return "Ya tienes una practica activa, no puedes aceptar otra";
                }
            }

            // las demas postulaciones del estudiante (para cancelarlas)
            var misPostulaciones = await transaction.GetSnapshotAsync(applicationsCollection.WhereEqualTo("StudentId", studentId));

            // las horas que pide la carrera del estudiante
            var studentSnap = await transaction.GetSnapshotAsync(usersCollection.Document(studentId));
            var student = studentSnap.ConvertTo<User>();

            double horasRequeridas = 0;
            var carreraSnap = await transaction.GetSnapshotAsync(careersCollection.WhereEqualTo("Name", student.Career));
            if (carreraSnap.Count > 0)
            {
                horasRequeridas = carreraSnap.Documents[0].ConvertTo<Career>().RequiredHours;
            }

            // ---------- AHORA ESCRIBIMOS ----------

            // 1. descontamos el cupo
            int cuposLibres = position.AvailableSlots - 1;
            var cambiosPlaza = new Dictionary<string, object>
            {
                { "AvailableSlots", cuposLibres },
                { "UpdatedAt", DateTime.UtcNow }
            };

            // si era el ultimo cupo la plaza se cierra sola
            if (cuposLibres == 0)
            {
                cambiosPlaza["Status"] = "cerrada";
            }
            transaction.Update(positionRef, cambiosPlaza);

            // 2. la postulacion pasa a aceptada
            var cambiosPostulacion = new Dictionary<string, object>
            {
                { "Status", "aceptada" },
                { "UpdatedAt", DateTime.UtcNow }
            };
            transaction.Update(appRef, cambiosPostulacion);

            // 3. cancelamos las otras postulaciones que siguen activas
            foreach (var doc in misPostulaciones.Documents)
            {
                var otra = doc.ConvertTo<Application>();

                if (otra.Id == applicationId)
                {
                    continue; // esta es la que aceptamos
                }

                if (otra.Status == "enviada" || otra.Status == "preseleccionada" || otra.Status == "entrevista" || otra.Status == "seleccionada")
                {
                    var cambiosOtra = new Dictionary<string, object>
                    {
                        { "Status", "cancelada" },
                        { "UpdatedAt", DateTime.UtcNow }
                    };
                    transaction.Update(doc.Reference, cambiosOtra);

                    // historial de la cancelacion
                    var hCancel = new HistoryEntry();
                    var hCancelRef = historyCollection.Document();
                    hCancel.Id = hCancelRef.Id;
                    hCancel.Entity = "Application";
                    hCancel.EntityId = otra.Id;
                    hCancel.OldStatus = otra.Status;
                    hCancel.NewStatus = "cancelada";
                    hCancel.ChangedBy = studentId;
                    hCancel.Comment = "Cancelada automaticamente porque el estudiante acepto otra oferta";
                    hCancel.Date = DateTime.UtcNow;
                    transaction.Set(hCancelRef, hCancel);
                }
            }

            // 4. creamos la practica
            var internshipRef = internshipsCollection.Document();
            var internship = new Internship();
            internship.Id = internshipRef.Id;
            internship.StudentId = studentId;
            internship.PositionId = app.PositionId;
            internship.CompanyId = app.CompanyId;
            internship.RequiredHours = horasRequeridas;
            internship.ValidatedHours = 0;
            internship.Status = "en curso";
            internship.StartDate = DateTime.UtcNow;
            internship.UpdatedAt = DateTime.UtcNow;
            transaction.Set(internshipRef, internship);

            // historial de la aceptacion
            var hAccept = new HistoryEntry();
            var hAcceptRef = historyCollection.Document();
            hAccept.Id = hAcceptRef.Id;
            hAccept.Entity = "Application";
            hAccept.EntityId = applicationId;
            hAccept.OldStatus = "seleccionada";
            hAccept.NewStatus = "aceptada";
            hAccept.ChangedBy = studentId;
            hAccept.Comment = "Oferta aceptada, practica creada: " + internshipRef.Id;
            hAccept.Date = DateTime.UtcNow;
            transaction.Set(hAcceptRef, hAccept);

            return ""; // todo bien
        });

        if (error != "")
        {
            return BadRequest(new { message = error });
        }

        return Ok(new { message = "¡Oferta aceptada! Tu practica ya esta en curso" });
    }

    // POST api/offers/{applicationId}/reject
    // el estudiante rechaza la oferta (la postulacion queda como "declinada")
    [HttpPost("{applicationId}/reject")]
    public async Task<IActionResult> RejectOffer(string applicationId)
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var docRef = _firebaseService.GetCollection("Applications").Document(applicationId);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La postulacion no existe" });
        }

        var app = doc.ConvertTo<Application>();

        if (app.StudentId != studentId)
        {
            return StatusCode(403, new { message = "Esta postulacion no es tuya" });
        }

        if (app.Status != "seleccionada")
        {
            return BadRequest(new { message = "Esta postulacion no tiene una oferta pendiente" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", "declinada" },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        // historial
        var historyDoc = _firebaseService.GetCollection("History").Document();
        var entry = new HistoryEntry();
        entry.Id = historyDoc.Id;
        entry.Entity = "Application";
        entry.EntityId = applicationId;
        entry.OldStatus = "seleccionada";
        entry.NewStatus = "declinada";
        entry.ChangedBy = studentId;
        entry.Comment = "El estudiante rechazo la oferta";
        entry.Date = DateTime.UtcNow;
        await historyDoc.SetAsync(entry);

        return Ok(new { message = "Oferta rechazada" });
    }
}
