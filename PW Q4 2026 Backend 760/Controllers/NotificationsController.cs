using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// notificaciones del usuario que tiene la sesion iniciada
// sirve pa cualquier rol (al estudiante le llegan las de sus postulaciones
// y a la empresa cuando alguien postula)
// lo hizo Isaias
[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly FirebaseService _firebaseService;

    public NotificationsController(FirebaseService firebaseService)
    {
        _firebaseService = firebaseService;
    }

    // mis notificaciones, las mas nuevas primero
    [HttpGet]
    public async Task<IActionResult> GetMyNotifications()
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var snap = await _firebaseService.GetCollection("Notifications")
            .WhereEqualTo("UserId", userId)
            .GetSnapshotAsync();

        var lista = new List<Notification>();
        foreach (var doc in snap.Documents)
        {
            lista.Add(doc.ConvertTo<Notification>());
        }

        // ordenamos de la mas nueva a la mas vieja
        lista.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));

        // contamos las que no ha leido pa la campanita
        int sinLeer = 0;
        foreach (var n in lista)
        {
            if (n.IsRead == false) sinLeer++;
        }

        return Ok(new { sinLeer = sinLeer, notificaciones = lista });
    }

    // marcar una como leida
    [HttpPut("{id}/read")]
    public async Task<IActionResult> MarkAsRead(string id)
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var docRef = _firebaseService.GetCollection("Notifications").Document(id);
        var doc = await docRef.GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "La notificacion no existe" });
        }

        // que no marque las de otro
        var n = doc.ConvertTo<Notification>();
        if (n.UserId != userId)
        {
            return StatusCode(403, new { message = "Esta notificacion no es tuya" });
        }

        var cambios = new Dictionary<string, object>
        {
            { "IsRead", true }
        };
        await docRef.UpdateAsync(cambios);

        return Ok(new { message = "Marcada como leida" });
    }

    // marcar todas como leidas de un solo
    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllAsRead()
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        var snap = await _firebaseService.GetCollection("Notifications")
            .WhereEqualTo("UserId", userId)
            .GetSnapshotAsync();

        int cuantas = 0;
        foreach (var doc in snap.Documents)
        {
            var n = doc.ConvertTo<Notification>();
            if (n.IsRead == false)
            {
                var cambios = new Dictionary<string, object>
                {
                    { "IsRead", true }
                };
                await doc.Reference.UpdateAsync(cambios);
                cuantas++;
            }
        }

        return Ok(new { message = "Se marcaron " + cuantas + " como leidas" });
    }
}
