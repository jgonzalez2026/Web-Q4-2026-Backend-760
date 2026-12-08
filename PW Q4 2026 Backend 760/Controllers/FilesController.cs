using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// para descargar el cv y la carta de una postulacion
// solo los puede ver el estudiante dueño, la empresa de la plaza o el admin
// lo hizo Isaias
[ApiController]
[Route("api/files")]
[Authorize]
public class FilesController : ControllerBase
{
    private readonly FirebaseService _firebaseService;
    private readonly IConfiguration _configuration;

    public FilesController(FirebaseService firebaseService, IConfiguration configuration)
    {
        _firebaseService = firebaseService;
        _configuration = configuration;
    }

    // descargar el curriculum
    [HttpGet("applications/{id}/cv")]
    public async Task<IActionResult> DownloadCv(string id)
    {
        return await DescargarDocumento(id, "cv");
    }

    // descargar la carta de presentacion
    [HttpGet("applications/{id}/cover-letter")]
    public async Task<IActionResult> DownloadCoverLetter(string id)
    {
        return await DescargarDocumento(id, "carta");
    }

    // aqui esta lo que hacen los dos de arriba, pa no repetir todo
    private async Task<IActionResult> DescargarDocumento(string applicationId, string cual)
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;
        string rol = User.FindFirst(ClaimTypes.Role)!.Value;

        var appSnap = await _firebaseService.GetCollection("Applications").Document(applicationId).GetSnapshotAsync();
        if (appSnap.Exists == false)
        {
            return NotFound(new { message = "La postulacion no existe" });
        }

        var app = appSnap.ConvertTo<Application>();

        // revisamos si tiene permiso
        bool puede = false;

        if (rol == "admin")
        {
            puede = true;
        }

        if (rol == "estudiante" && app.StudentId == userId)
        {
            puede = true;
        }

        if (rol == "empresa")
        {
            // la empresa del usuario tiene que ser la de la postulacion
            var userSnap = await _firebaseService.GetCollection("Users").Document(userId).GetSnapshotAsync();
            var user = userSnap.ConvertTo<User>();
            if (user.CompanyId == app.CompanyId)
            {
                puede = true;
            }
        }

        if (puede == false)
        {
            return StatusCode(403, new { message = "No tienes permiso para ver este documento" });
        }

        string ruta = app.CvUrl;
        if (cual == "carta")
        {
            ruta = app.CoverLetterUrl;
        }

        if (ruta == "")
        {
            return NotFound(new { message = "Esta postulacion no tiene ese documento" });
        }

        string bucket = _configuration["Firebase:Bucket"]!;
        byte[] bytes = await StorageHelper.Download(bucket, ruta);

        return File(bytes, "application/pdf", cual + "_" + applicationId + ".pdf");
    }
}
