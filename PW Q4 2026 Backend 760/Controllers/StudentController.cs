using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.DTOs;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// controlador del panel del estudiante: buscar plazas y postular
// lo hizo Isaias
[ApiController]
[Route("api/student")]
[Authorize(Roles = "estudiante")]
public class StudentController : ControllerBase
{
    private readonly FirebaseService _firebaseService;
    private readonly IConfiguration _configuration;

    public StudentController(FirebaseService firebaseService, IConfiguration configuration)
    {
        _firebaseService = firebaseService;
        _configuration = configuration;
    }

    // buscar plazas abiertas, se puede filtrar por carrera, modalidad y ubicacion
    // ej: api/student/positions?career=Ingenieria en Sistemas&modality=remota
    [HttpGet("positions")]
    public async Task<IActionResult> SearchPositions(string career = "", string modality = "", string location = "")
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        // solo traemos las publicadas
        var positionsSnap = await _firebaseService.GetCollection("Positions")
            .WhereEqualTo("Status", "publicada")
            .GetSnapshotAsync();

        var companiesSnap = await _firebaseService.GetCollection("Companies").GetSnapshotAsync();

        // mis postulaciones, para marcar a cuales ya postule
        var misPostulaciones = await _firebaseService.GetCollection("Applications")
            .WhereEqualTo("StudentId", studentId)
            .GetSnapshotAsync();

        // guardamos las empresas en un diccionario pa buscarlas facil
        var empresas = new Dictionary<string, Company>();
        foreach (var doc in companiesSnap.Documents)
        {
            var c = doc.ConvertTo<Company>();
            empresas[c.Id] = c;
        }

        var lista = new List<object>();
        foreach (var doc in positionsSnap.Documents)
        {
            var p = doc.ConvertTo<Position>();

            // si ya no tiene cupos no la mostramos
            if (p.AvailableSlots <= 0) continue;

            // filtros
            if (career != "" && p.Career != career) continue;
            if (modality != "" && p.Modality != modality) continue;
            if (location != "" && p.Location.ToLower().Contains(location.ToLower()) == false) continue;

            // si la empresa no existe o esta desactivada tampoco
            if (empresas.ContainsKey(p.CompanyId) == false) continue;
            var empresa = empresas[p.CompanyId];
            if (empresa.IsActive == false) continue;

            // revisamos si ya postule a esta
            string miEstado = "";
            foreach (var appDoc in misPostulaciones.Documents)
            {
                var a = appDoc.ConvertTo<Application>();
                if (a.PositionId == p.Id)
                {
                    miEstado = a.Status;
                }
            }

            lista.Add(new
            {
                position = p,
                companyName = empresa.Name,
                yaPostule = miEstado != "",
                miEstado = miEstado
            });
        }

        return Ok(lista);
    }

    // postular a una plaza con el cv y la carta (form-data)
    [HttpPost("applications")]
    public async Task<IActionResult> Apply([FromForm] ApplyDto dto)
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        if (dto.PositionId == "")
        {
            return BadRequest(new { message = "Falta la plaza a la que quieres postular" });
        }

        // el cv es obligatorio
        if (dto.Cv == null)
        {
            return BadRequest(new { message = "Tienes que adjuntar tu curriculum" });
        }

        // revisamos que los archivos sean pdf y no muy pesados
        string errorArchivo = RevisarArchivo(dto.Cv);
        if (errorArchivo != "")
        {
            return BadRequest(new { message = "Curriculum: " + errorArchivo });
        }

        if (dto.CoverLetter != null)
        {
            errorArchivo = RevisarArchivo(dto.CoverLetter);
            if (errorArchivo != "")
            {
                return BadRequest(new { message = "Carta: " + errorArchivo });
            }
        }

        // traemos al estudiante
        var studentSnap = await _firebaseService.GetCollection("Users").Document(studentId).GetSnapshotAsync();
        var student = studentSnap.ConvertTo<User>();

        // solo los habilitados por la coordinacion pueden postular
        if (student.IsEnabledForInternship == false)
        {
            return BadRequest(new { message = "Todavia no estas habilitado por la coordinacion para hacer la practica" });
        }

        // la plaza
        var positionSnap = await _firebaseService.GetCollection("Positions").Document(dto.PositionId).GetSnapshotAsync();
        if (positionSnap.Exists == false)
        {
            return NotFound(new { message = "La plaza no existe" });
        }

        var position = positionSnap.ConvertTo<Position>();

        if (position.Status != "publicada" || position.AvailableSlots <= 0)
        {
            return BadRequest(new { message = "Esta plaza ya no esta disponible" });
        }

        // tiene que ser de su carrera
        if (position.Career != student.Career)
        {
            return BadRequest(new { message = "Esta plaza es para la carrera " + position.Career });
        }

        // revisamos que no tenga una practica activa
        var practicasSnap = await _firebaseService.GetCollection("Internships")
            .WhereEqualTo("StudentId", studentId)
            .GetSnapshotAsync();

        foreach (var doc in practicasSnap.Documents)
        {
            var practica = doc.ConvertTo<Internship>();
            if (practica.Status == "en curso")
            {
                return BadRequest(new { message = "Ya tienes una practica en curso, no puedes postular a otra" });
            }
        }

        // revisamos sus postulaciones
        var misAppsSnap = await _firebaseService.GetCollection("Applications")
            .WhereEqualTo("StudentId", studentId)
            .GetSnapshotAsync();

        int activas = 0;
        foreach (var doc in misAppsSnap.Documents)
        {
            var a = doc.ConvertTo<Application>();

            // no puede postular 2 veces a la misma plaza
            if (a.PositionId == dto.PositionId)
            {
                return BadRequest(new { message = "Ya postulaste a esta plaza, tu postulacion esta: " + a.Status });
            }

            if (a.Status == "enviada" || a.Status == "preseleccionada" || a.Status == "entrevista" || a.Status == "seleccionada")
            {
                activas++;
            }
        }

        // maximo 5 activas a la vez
        if (activas >= 5)
        {
            return BadRequest(new { message = "Ya tienes 5 postulaciones activas, espera respuesta de alguna antes de postular a otra" });
        }

        // ya paso todo, creamos la postulacion
        var newDoc = _firebaseService.GetCollection("Applications").Document();
        string bucket = _configuration["Firebase:Bucket"]!;

        // subimos el cv a storage
        string rutaCv = "applications/documents/" + newDoc.Id + "_cv.pdf";
        using (var stream = dto.Cv.OpenReadStream())
        {
            await StorageHelper.Upload(bucket, rutaCv, stream, "application/pdf");
        }

        // y la carta si la mando
        string rutaCarta = "";
        if (dto.CoverLetter != null)
        {
            rutaCarta = "applications/documents/" + newDoc.Id + "_carta.pdf";
            using (var stream = dto.CoverLetter.OpenReadStream())
            {
                await StorageHelper.Upload(bucket, rutaCarta, stream, "application/pdf");
            }
        }

        var app = new Application();
        app.Id = newDoc.Id;
        app.StudentId = studentId;
        app.PositionId = position.Id;
        app.CompanyId = position.CompanyId;
        app.Status = "enviada";
        app.CvUrl = rutaCv;
        app.CoverLetterUrl = rutaCarta;
        app.CreatedAt = DateTime.UtcNow;
        app.UpdatedAt = DateTime.UtcNow;

        await newDoc.SetAsync(app);

        // guardamos en el historial
        var historyDoc = _firebaseService.GetCollection("History").Document();
        var entry = new HistoryEntry();
        entry.Id = historyDoc.Id;
        entry.Entity = "Application";
        entry.EntityId = app.Id;
        entry.OldStatus = "";
        entry.NewStatus = "enviada";
        entry.ChangedBy = studentId;
        entry.Date = DateTime.UtcNow;
        await historyDoc.SetAsync(entry);

        // le avisamos a la empresa que le llego una postulacion
        var companySnap = await _firebaseService.GetCollection("Companies").Document(position.CompanyId).GetSnapshotAsync();
        if (companySnap.Exists)
        {
            var company = companySnap.ConvertTo<Company>();

            var notiDoc = _firebaseService.GetCollection("Notifications").Document();
            var noti = new Notification();
            noti.Id = notiDoc.Id;
            noti.UserId = company.UserId;
            noti.ApplicationId = app.Id;
            noti.Type = "postulacion";
            noti.Message = student.FullName + " postuló a tu plaza " + position.Title;
            noti.CreatedAt = DateTime.UtcNow;
            await notiDoc.SetAsync(noti);
        }

        return Ok(new { message = "Postulacion enviada :)", id = app.Id });
    }

    // ver mis postulaciones y en que estado van
    [HttpGet("applications")]
    public async Task<IActionResult> GetMyApplications()
    {
        string studentId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var appsSnap = await _firebaseService.GetCollection("Applications")
            .WhereEqualTo("StudentId", studentId)
            .GetSnapshotAsync();

        var lista = new List<object>();
        foreach (var doc in appsSnap.Documents)
        {
            var a = doc.ConvertTo<Application>();

            // nombre de la plaza y de la empresa
            string puesto = "";
            string empresa = "";

            var posSnap = await _firebaseService.GetCollection("Positions").Document(a.PositionId).GetSnapshotAsync();
            if (posSnap.Exists)
            {
                puesto = posSnap.ConvertTo<Position>().Title;
            }

            var compSnap = await _firebaseService.GetCollection("Companies").Document(a.CompanyId).GetSnapshotAsync();
            if (compSnap.Exists)
            {
                empresa = compSnap.ConvertTo<Company>().Name;
            }

            lista.Add(new
            {
                id = a.Id,
                positionId = a.PositionId,
                positionTitle = puesto,
                companyName = empresa,
                status = a.Status,
                // si esta seleccionada es porque tiene una oferta esperando
                tieneOferta = a.Status == "seleccionada",
                createdAt = a.CreatedAt,
                updatedAt = a.UpdatedAt
            });
        }

        return Ok(lista);
    }

    // revisa que el archivo sea pdf y pese menos de 5 MB
    private string RevisarArchivo(IFormFile archivo)
    {
        if (archivo.Length == 0)
        {
            return "el archivo esta vacio";
        }

        if (archivo.Length > 5 * 1024 * 1024)
        {
            return "el archivo pesa mas de 5 MB";
        }

        if (archivo.FileName.ToLower().EndsWith(".pdf") == false)
        {
            return "solo se aceptan archivos PDF";
        }

        return "";
    }
}
