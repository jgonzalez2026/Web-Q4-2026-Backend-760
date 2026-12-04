using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.DTOs;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// Controlador para que la empresa revise las postulaciones y seleccione practicantes
// Hecho por: Jorge
// la empresa solo puede ver las postulaciones de SUS plazas
[ApiController]
[Route("api/company/applications")]
[Authorize(Roles = "empresa")]
public class CompanyApplicationsController : ControllerBase
{
    private readonly FirebaseService _firebaseService;

    public CompanyApplicationsController(FirebaseService firebaseService)
    {
        _firebaseService = firebaseService;
    }

    // GET api/company/applications?positionId=xxxx
    // lista las postulaciones de mis plazas con el perfil del estudiante y sus documentos
    [HttpGet]
    public async Task<IActionResult> GetApplications(string positionId = "")
    {
        string companyId = await GetMyCompanyId();
        if (companyId == "")
        {
            return BadRequest(new { message = "No tienes una empresa registrada" });
        }

        var appsSnap = await _firebaseService.GetCollection("Applications")
            .WhereEqualTo("CompanyId", companyId)
            .GetSnapshotAsync();

        var lista = new List<object>();
        foreach (var doc in appsSnap.Documents)
        {
            var app = doc.ConvertTo<Application>();

            // si mandaron una plaza, solo mostramos las de esa plaza
            if (positionId != "" && app.PositionId != positionId)
            {
                continue;
            }

            // traemos los datos del estudiante
            var studentSnap = await _firebaseService.GetCollection("Users").Document(app.StudentId).GetSnapshotAsync();
            var student = new User();
            if (studentSnap.Exists)
            {
                student = studentSnap.ConvertTo<User>();
            }

            // traemos el nombre de la plaza
            var positionSnap = await _firebaseService.GetCollection("Positions").Document(app.PositionId).GetSnapshotAsync();
            string puesto = "";
            if (positionSnap.Exists)
            {
                puesto = positionSnap.ConvertTo<Position>().Title;
            }

            lista.Add(new
            {
                id = app.Id,
                status = app.Status,
                positionId = app.PositionId,
                positionTitle = puesto,
                cvUrl = app.CvUrl,
                coverLetterUrl = app.CoverLetterUrl,
                createdAt = app.CreatedAt,
                updatedAt = app.UpdatedAt,
                student = new
                {
                    id = student.Id,
                    fullName = student.FullName,
                    email = student.Email,
                    career = student.Career,
                    accountNumber = student.AccountNumber
                }
            });
        }

        return Ok(lista);
    }

    // PUT api/company/applications/{id}/status
    // cambia el estado de la postulacion: preseleccionada, entrevista o rechazada
    // (para "seleccionada" se usa el endpoint de offer)
    [HttpPut("{id}/status")]
    public async Task<IActionResult> ChangeStatus(string id, ChangeStatusDto dto)
    {
        if (dto.Status != "preseleccionada" && dto.Status != "entrevista" && dto.Status != "rechazada")
        {
            return BadRequest(new { message = "El estado tiene que ser preseleccionada, entrevista o rechazada" });
        }

        var docRef = _firebaseService.GetCollection("Applications").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La postulacion no existe" });
        }

        var app = doc.ConvertTo<Application>();

        // revisamos que sea de mi empresa
        string companyId = await GetMyCompanyId();
        if (app.CompanyId != companyId)
        {
            return StatusCode(403, new { message = "Esta postulacion no es de tu empresa" });
        }

        // solo se puede cambiar si la postulacion sigue en proceso
        if (app.Status != "enviada" && app.Status != "preseleccionada" && app.Status != "entrevista")
        {
            return BadRequest(new { message = "No se puede cambiar una postulacion que esta " + app.Status });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", dto.Status },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory(id, app.Status, dto.Status, dto.Comment);

        // le avisamos al estudiante
        await SendNotification(app.StudentId, id, "postulacion", "Tu postulacion cambio a: " + dto.Status);

        return Ok(new { message = "Estado actualizado a " + dto.Status });
    }

    // POST api/company/applications/{id}/offer
    // selecciona al estudiante y le manda la oferta de practica
    [HttpPost("{id}/offer")]
    public async Task<IActionResult> SendOffer(string id)
    {
        var docRef = _firebaseService.GetCollection("Applications").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La postulacion no existe" });
        }

        var app = doc.ConvertTo<Application>();

        string companyId = await GetMyCompanyId();
        if (app.CompanyId != companyId)
        {
            return StatusCode(403, new { message = "Esta postulacion no es de tu empresa" });
        }

        // solo se puede ofertar a alguien preseleccionado o que ya tuvo entrevista
        if (app.Status != "preseleccionada" && app.Status != "entrevista")
        {
            return BadRequest(new { message = "Primero tienes que preseleccionar o entrevistar al estudiante" });
        }

        // revisamos que la plaza siga publicada y con cupos
        var positionSnap = await _firebaseService.GetCollection("Positions").Document(app.PositionId).GetSnapshotAsync();
        if (positionSnap.Exists == false)
        {
            return BadRequest(new { message = "La plaza ya no existe" });
        }

        var position = positionSnap.ConvertTo<Position>();
        if (position.Status != "publicada" || position.AvailableSlots <= 0)
        {
            return BadRequest(new { message = "La plaza no esta publicada o ya no tiene cupos" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "Status", "seleccionada" },
            { "UpdatedAt", DateTime.UtcNow }
        };
        await docRef.UpdateAsync(cambios);

        await SaveHistory(id, app.Status, "seleccionada", "Oferta enviada");

        // notificacion al estudiante
        await SendNotification(app.StudentId, id, "oferta", "¡Recibiste una oferta de practica para " + position.Title + "!");

        return Ok(new { message = "Oferta enviada al estudiante" });
    }

    // =====================================================
    // ================ FUNCIONES DE AYUDA =================
    // =====================================================

    // devuelve el id de la empresa del usuario logueado ("" si no tiene)
    private async Task<string> GetMyCompanyId()
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var userSnap = await _firebaseService.GetCollection("Users").Document(userId).GetSnapshotAsync();
        if (userSnap.Exists == false)
        {
            return "";
        }

        var user = userSnap.ConvertTo<User>();
        return user.CompanyId;
    }

    // guarda el cambio de estado en el historial
    private async Task SaveHistory(string applicationId, string oldStatus, string newStatus, string comment)
    {
        var newDoc = _firebaseService.GetCollection("History").Document();

        var entry = new HistoryEntry();
        entry.Id = newDoc.Id;
        entry.Entity = "Application";
        entry.EntityId = applicationId;
        entry.OldStatus = oldStatus;
        entry.NewStatus = newStatus;
        entry.ChangedBy = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        entry.Comment = comment;
        entry.Date = DateTime.UtcNow;

        await newDoc.SetAsync(entry);
    }

    // crea una notificacion para el estudiante
    private async Task SendNotification(string userId, string applicationId, string type, string message)
    {
        var newDoc = _firebaseService.GetCollection("Notifications").Document();

        var notification = new Notification();
        notification.Id = newDoc.Id;
        notification.UserId = userId;
        notification.ApplicationId = applicationId;
        notification.Type = type;
        notification.Message = message;
        notification.IsRead = false;
        notification.CreatedAt = DateTime.UtcNow;

        await newDoc.SetAsync(notification);
    }
}
