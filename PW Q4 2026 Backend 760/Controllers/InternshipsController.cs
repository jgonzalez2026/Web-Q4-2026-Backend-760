using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.DTOs;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;
// Estudiante asignado: Jesús Peña

// Aquí, se crea el controlador de prácticas con su ruta y se guardan FirebaseService y la configuración para usarlos.
[ApiController]
[Route("api/internships")]
[Authorize]
public class InternshipsController : ControllerBase
{
    private readonly FirebaseService _firebaseService;
    private readonly IConfiguration _configuration;

    public InternshipsController(FirebaseService firebaseService, IConfiguration configuration)
    {
        _firebaseService = firebaseService;
        _configuration = configuration;
    }

    // Aquí, se consulta la práctica del estudiante, el puesto, la empresa, su avance y si ya puede descargar constancia.
    [Authorize(Roles = "estudiante")]
    [HttpGet("mine")]
    public async Task<IActionResult> GetMyInternship()
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var internship = await BuscarMiPractica(studentId);
        if (internship == null)
        {
            return NotFound(new { message = "Todavia no tienes una practica" });
        }
        
        string puesto = "";
        string empresa = "";

        var posSnap = await _firebaseService.GetCollection("Positions").Document(internship.PositionId).GetSnapshotAsync();
        if (posSnap.Exists) puesto = posSnap.ConvertTo<Position>().Title;

        var compSnap = await _firebaseService.GetCollection("Companies").Document(internship.CompanyId).GetSnapshotAsync();
        if (compSnap.Exists) empresa = compSnap.ConvertTo<Company>().Name;

        var avance = await CalcularAvance(internship);

        return Ok(new
        {
            internship = internship,
            positionTitle = puesto,
            companyName = empresa,
            avance = avance,
            puedeDescargarConstancia = internship.Status == "finalizada" && internship.CertificateUrl != ""
        });
    }

    // Aquí, se devuelven los registros de bitácora de la práctica del estudiante.
    [Authorize(Roles = "estudiante")]
    [HttpGet("mine/logs")]
    public async Task<IActionResult> GetMyLogs()
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var internship = await BuscarMiPractica(studentId);
        if (internship == null)
        {
            return NotFound(new { message = "Todavia no tienes una practica" });
        }

        var logs = await TraerBitacora(internship.Id);
        return Ok(logs);
    }

    // Aquí, se agrega un nuevo registro a la bitácora si la práctica está en curso y los datos pasan la validación.
    [Authorize(Roles = "estudiante")]
    [HttpPost("mine/logs")]
    public async Task<IActionResult> AddLog(LogEntryDto dto)
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var internship = await BuscarMiPractica(studentId);
        if (internship == null || internship.Status != "en curso")
        {
            return BadRequest(new { message = "No tienes una practica en curso" });
        }

        string error = ValidarRegistro(dto, internship);
        if (error != "")
        {
            return BadRequest(new { message = error });
        }

        var newDoc = _firebaseService.GetCollection("LogEntries").Document();

        var log = new LogEntry();
        log.Id = newDoc.Id;
        log.InternshipId = internship.Id;
        log.StudentId = studentId;
        log.Date = DateTime.SpecifyKind(dto.Date.Date, DateTimeKind.Utc);
        log.Hours = dto.Hours;
        log.Description = dto.Description;
        log.Status = "pendiente";
        log.CreatedAt = DateTime.UtcNow;

        await newDoc.SetAsync(log);

        return Ok(new { message = "Registro agregado, espera que la empresa lo valide", id = log.Id });
    }

    // Aquí, se revisa que el registro exista, pertenezca al estudiante y no esté validado antes de permitir editarlo.
    [Authorize(Roles = "estudiante")]
    [HttpPut("mine/logs/{id}")]
    public async Task<IActionResult> UpdateLog(string id, LogEntryDto dto)
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var docRef = _firebaseService.GetCollection("LogEntries").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "El registro no existe" });
        }

        var log = doc.ConvertTo<LogEntry>();

        if (log.StudentId != studentId)
        {
            return StatusCode(403, new { message = "Este registro no es tuyo" });
        }
        
        if (log.Status == "validada")
        {
            return BadRequest(new { message = "Este registro ya fue validado, no se puede modificar" });
        }
        /// Aquí, se comprueba que la práctica siga en curso, se validan los nuevos datos y el registro vuelve a pendiente.
        var internshipSnap = await _firebaseService.GetCollection("Internships").Document(log.InternshipId).GetSnapshotAsync();
        var internship = internshipSnap.ConvertTo<Internship>();

        if (internship.Status != "en curso")
        {
            return BadRequest(new { message = "La practica ya no esta en curso" });
        }

        string error = ValidarRegistro(dto, internship);
        if (error != "")
        {
            return BadRequest(new { message = error });
        }
        
        var cambios = new Dictionary<string, object>
        {
            { "Date", DateTime.SpecifyKind(dto.Date.Date, DateTimeKind.Utc) },
            { "Hours", dto.Hours },
            { "Description", dto.Description },
            { "Status", "pendiente" },
            { "Comment", "" }
        };
        await docRef.UpdateAsync(cambios);

        return Ok(new { message = "Registro actualizado" });
    }

    // Aquí, se descarga la constancia en HTML desde Firebase Storage si el usuario tiene permiso y la práctica ya finalizó.
    [HttpGet("{id}/certificate")]
    public async Task<IActionResult> DownloadCertificate(string id)
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        string rol = User.FindFirst(ClaimTypes.Role)!.Value;

        var snap = await _firebaseService.GetCollection("Internships").Document(id).GetSnapshotAsync();
        if (snap.Exists == false)
        {
            return NotFound(new { message = "La practica no existe" });
        }

        var internship = snap.ConvertTo<Internship>();

        if (rol != "admin" && internship.StudentId != userId)
        {
            return StatusCode(403, new { message = "No puedes ver esta constancia" });
        }

        if (internship.Status != "finalizada" || internship.CertificateUrl == "")
        {
            return BadRequest(new { message = "La constancia todavia no esta lista, la coordinacion tiene que cerrar la practica" });
        }

        string bucket = _configuration["Firebase:Bucket"]!;
        byte[] bytes = await StorageHelper.Download(bucket, internship.CertificateUrl);

        return File(bytes, "text/html", "constancia_practica.html");
    }

    // Aquí, se listan todas las prácticas (con filtro opcional por estado) junto con el nombre del estudiante y de la empresa.
    [Authorize(Roles = "admin")]
    [HttpGet("all")]
    public async Task<IActionResult> GetAll(string status = "")
    {
        var snap = await _firebaseService.GetCollection("Internships").GetSnapshotAsync();

        var lista = new List<object>();
        foreach (var doc in snap.Documents)
        {
            var i = doc.ConvertTo<Internship>();

            if (status != "" && i.Status != status) continue;
            
            string estudiante = "";
            var userSnap = await _firebaseService.GetCollection("Users").Document(i.StudentId).GetSnapshotAsync();
            if (userSnap.Exists) estudiante = userSnap.ConvertTo<User>().FullName;
            
            string empresa = "";
            var compSnap = await _firebaseService.GetCollection("Companies").Document(i.CompanyId).GetSnapshotAsync();
            if (compSnap.Exists) empresa = compSnap.ConvertTo<Company>().Name;

            lista.Add(new
            {
                internship = i,
                studentName = estudiante,
                companyName = empresa
            });
        }

        return Ok(lista);
    }

    // Aquí, se arma el expediente completo de una práctica con datos del estudiante, puesto, empresa, avance, bitácora y el historial.
    [Authorize(Roles = "admin")]
    [HttpGet("{id}")]
    public async Task<IActionResult> GetExpediente(string id)
    {
        var snap = await _firebaseService.GetCollection("Internships").Document(id).GetSnapshotAsync();
        if (snap.Exists == false)
        {
            return NotFound(new { message = "La practica no existe" });
        }

        var internship = snap.ConvertTo<Internship>();

        var userSnap = await _firebaseService.GetCollection("Users").Document(internship.StudentId).GetSnapshotAsync();
        var student = userSnap.ConvertTo<User>();

        var posSnap = await _firebaseService.GetCollection("Positions").Document(internship.PositionId).GetSnapshotAsync();
        var position = posSnap.ConvertTo<Position>();

        var compSnap = await _firebaseService.GetCollection("Companies").Document(internship.CompanyId).GetSnapshotAsync();
        var company = compSnap.ConvertTo<Company>();

        var logs = await TraerBitacora(id);
        var avance = await CalcularAvance(internship);
        
        // el historial se guarda con el id de lo que cambio, asi que juntamos
        // los cambios de la practica, de cada registro de la bitacora y de la postulacion aceptada
        var idsHistorial = new List<string>();
        idsHistorial.Add(id);
        foreach (var l in logs)
        {
            idsHistorial.Add(l.Id);
        }

        // buscamos la postulacion que el estudiante acepto para esta plaza
        var appsSnap = await _firebaseService.GetCollection("Applications")
            .WhereEqualTo("StudentId", internship.StudentId)
            .GetSnapshotAsync();
        foreach (var doc in appsSnap.Documents)
        {
            var app = doc.ConvertTo<Application>();
            if (app.PositionId == internship.PositionId && app.Status == "aceptada")
            {
                idsHistorial.Add(app.Id);
            }
        }

        var historial = new List<HistoryEntry>();
        foreach (var idCambio in idsHistorial)
        {
            var historySnap = await _firebaseService.GetCollection("History")
                .WhereEqualTo("EntityId", idCambio)
                .GetSnapshotAsync();

            foreach (var doc in historySnap.Documents)
            {
                historial.Add(doc.ConvertTo<HistoryEntry>());
            }
        }
        historial.Sort((a, b) => a.Date.CompareTo(b.Date));

        return Ok(new
        {
            internship = internship,
            student = new
            {
                id = student.Id,
                fullName = student.FullName,
                email = student.Email,
                career = student.Career,
                accountNumber = student.AccountNumber
            },
            position = position,
            company = company,
            avance = avance,
            bitacora = logs,
            historial = historial
        });
    }

    // Aquí, se revisa que la práctica esté en curso, tenga las horas completas y evaluación final antes de cerrarla.
    [Authorize(Roles = "admin")]
    [HttpPut("{id}/close")]
    public async Task<IActionResult> ClosePractice(string id)
    {
        string adminId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var docRef = _firebaseService.GetCollection("Internships").Document(id);
        var snap = await docRef.GetSnapshotAsync();

        if (snap.Exists == false)
        {
            return NotFound(new { message = "La practica no existe" });
        }

        var internship = snap.ConvertTo<Internship>();

        if (internship.Status != "en curso")
        {
            return BadRequest(new { message = "Esta practica ya esta finalizada" });
        }
        
        if (internship.ValidatedHours < internship.RequiredHours)
        {
            return BadRequest(new { message = "Todavia le faltan " + (internship.RequiredHours - internship.ValidatedHours) + " horas validadas" });
        }
        
        if (internship.FinalEvaluation == "")
        {
            return BadRequest(new { message = "La empresa todavia no ha registrado la evaluacion final" });
        }

        /// Aquí, se sube la constancia en HTML a Storage, se marca la práctica como finalizada y se registra en historial y notificaciones.
        var userSnap = await _firebaseService.GetCollection("Users").Document(internship.StudentId).GetSnapshotAsync();
        var student = userSnap.ConvertTo<User>();

        var posSnap = await _firebaseService.GetCollection("Positions").Document(internship.PositionId).GetSnapshotAsync();
        var position = posSnap.ConvertTo<Position>();

        var compSnap = await _firebaseService.GetCollection("Companies").Document(internship.CompanyId).GetSnapshotAsync();
        var company = compSnap.ConvertTo<Company>();

        DateTime fechaFin = DateTime.UtcNow;
        
        string html = ArmarConstancia(student, position, company, internship, fechaFin);
        string ruta = "internships/certificates/" + internship.Id + ".html";
        string bucket = _configuration["Firebase:Bucket"]!;

        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(html)))
        {
            await StorageHelper.Upload(bucket, ruta, stream, "text/html");
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", "finalizada" },
            { "EndDate", fechaFin },
            { "CertificateUrl", ruta },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);
        
        var historyDoc = _firebaseService.GetCollection("History").Document();
        var entry = new HistoryEntry();
        entry.Id = historyDoc.Id;
        entry.Entity = "Internship";
        entry.EntityId = id;
        entry.OldStatus = "en curso";
        entry.NewStatus = "finalizada";
        entry.ChangedBy = adminId;
        entry.Comment = "Practica cerrada por la coordinacion, constancia emitida";
        entry.Date = DateTime.UtcNow;
        await historyDoc.SetAsync(entry);
        
        var notiDoc = _firebaseService.GetCollection("Notifications").Document();
        var noti = new Notification();
        noti.Id = notiDoc.Id;
        noti.UserId = internship.StudentId;
        noti.Type = "practica";
        noti.Message = "¡Tu practica fue finalizada! Ya puedes descargar tu constancia";
        noti.CreatedAt = DateTime.UtcNow;
        await notiDoc.SetAsync(noti);

        return Ok(new { message = "Practica finalizada y constancia emitida" });
    }

    // Aquí, se busca la práctica activa del estudiante o, si no hay activa, la más reciente por fecha de inicio.
    private async Task<Internship?> BuscarMiPractica(string studentId)
    {
        var snap = await _firebaseService.GetCollection("Internships")
            .WhereEqualTo("StudentId", studentId)
            .GetSnapshotAsync();

        Internship? ultima = null;
        foreach (var doc in snap.Documents)
        {
            var i = doc.ConvertTo<Internship>();

            if (i.Status == "en curso")
            {
                return i;
            }

            if (ultima == null || i.StartDate > ultima.StartDate)
            {
                ultima = i;
            }
        }

        return ultima;
    }

    // Aquí, se obtienen los registros de bitácora de una práctica y se ordenan por fecha.
    private async Task<List<LogEntry>> TraerBitacora(string internshipId)
    {
        var snap = await _firebaseService.GetCollection("LogEntries")
            .WhereEqualTo("InternshipId", internshipId)
            .GetSnapshotAsync();

        var lista = new List<LogEntry>();
        foreach (var doc in snap.Documents)
        {
            lista.Add(doc.ConvertTo<LogEntry>());
        }

        lista.Sort((a, b) => a.Date.CompareTo(b.Date));
        return lista;
    }

    // Aquí, se calculan las horas registradas, pendientes, rechazadas, faltantes y el porcentaje de avance.
    private async Task<object> CalcularAvance(Internship internship)
    {
        var logs = await TraerBitacora(internship.Id);

        double registradas = 0;
        double pendientes = 0;
        double rechazadas = 0;

        foreach (var l in logs)
        {
            registradas = registradas + l.Hours;

            if (l.Status == "pendiente") pendientes = pendientes + l.Hours;
            if (l.Status == "rechazada") rechazadas = rechazadas + l.Hours;
        }

        double porcentaje = 0;
        if (internship.RequiredHours > 0)
        {
            porcentaje = Math.Round(internship.ValidatedHours / internship.RequiredHours * 100, 1);
            if (porcentaje > 100) porcentaje = 100;
        }

        double faltan = internship.RequiredHours - internship.ValidatedHours;
        if (faltan < 0) faltan = 0;

        return new
        {
            requeridas = internship.RequiredHours,
            registradas = registradas,
            validadas = internship.ValidatedHours,
            pendientes = pendientes,
            rechazadas = rechazadas,
            faltan = faltan,
            porcentaje = porcentaje
        };
    }

    // Aquí, se valida que el registro tenga descripción, entre 1 y 12 horas y una fecha válida dentro de la práctica.
    private string ValidarRegistro(LogEntryDto dto, Internship internship)
    {
        if (dto.Description == "")
        {
            return "Tienes que poner que actividades hiciste";
        }

        if (dto.Hours <= 0 || dto.Hours > 12)
        {
            return "Las horas tienen que ser mas de 0 y maximo 12 por dia";
        }

        // las fechas se comparan con la hora local (Honduras) y no con la UTC
        // porque si no, despues de las 6pm ya cuenta como el dia siguiente
        DateTime hoy = DateTime.Now.Date;
        DateTime inicio = internship.StartDate.ToLocalTime().Date;

        if (dto.Date.Date > hoy)
        {
            return "No puedes registrar horas de dias que todavia no pasan";
        }

        if (dto.Date.Date < inicio)
        {
            return "La fecha es antes de que empezara tu practica";
        }

        return "";
    }

    // Aquí, se arma el HTML de la constancia de finalización con los datos de la práctica.
    private string ArmarConstancia(User student, Position position, Company company, Internship internship, DateTime fechaFin)
    {
        string html = "<!DOCTYPE html><html><head><meta charset='utf-8'><title>Constancia de practica</title>";
        html += "<style>body{font-family:Arial;margin:60px;text-align:center} h1{color:#1a3c6e} p{font-size:18px;line-height:1.6}</style>";
        html += "</head><body>";
        html += "<h1>Constancia de Finalizacion de Practica Profesional</h1>";
        html += "<p>La Coordinacion de Practicas hace constar que</p>";
        html += "<h2>" + student.FullName + "</h2>";
        html += "<p>con numero de cuenta <b>" + student.AccountNumber + "</b>, de la carrera <b>" + student.Career + "</b>,</p>";
        html += "<p>completo su practica profesional en <b>" + company.Name + "</b> en el puesto de <b>" + position.Title + "</b>,</p>";
        html += "<p>cumpliendo <b>" + internship.ValidatedHours + " horas</b> validadas, desde el " + internship.StartDate.ToString("dd/MM/yyyy") + " hasta el " + fechaFin.ToString("dd/MM/yyyy") + ".</p>";
        html += "<p>Calificacion final: <b>" + internship.FinalGrade + "</b></p>";
        html += "<br><br><p>______________________________<br>Coordinacion de Practicas Profesionales</p>";
        html += "<p style='font-size:12px;color:gray'>Codigo de constancia: " + internship.Id + "</p>";
        html += "</body></html>";

        return html;
    }
}
