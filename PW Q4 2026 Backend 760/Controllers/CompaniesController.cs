using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PW_Q4_2026_Backend_760.DTOs;
using PW_Q4_2026_Backend_760.Models;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

// Controlador para el registro de empresas y ver los datos de mi empresa
// Hecho por: Jorge
[ApiController]
[Route("api/companies")]
public class CompaniesController : ControllerBase
{
    private readonly FirebaseService _firebaseService;

    public CompaniesController(FirebaseService firebaseService)
    {
        _firebaseService = firebaseService;
    }

    // POST api/companies/register
    // una empresa crea su cuenta, queda "pendiente" hasta que el admin la apruebe
    // se crea un usuario con rol "empresa" y un documento en Companies
    [HttpPost("register")]
    public async Task<IActionResult> RegisterCompany(RegisterCompanyDto dto)
    {
        // validaciones basicas
        if (dto.FullName == "" || dto.Email == "" || dto.Password == "" || dto.CompanyName == "")
        {
            return BadRequest(new { message = "Nombre del encargado, correo, contraseña y nombre de la empresa son obligatorios" });
        }

        if (dto.Password.Length < 6)
        {
            return BadRequest(new { message = "La contraseña debe tener al menos 6 caracteres" });
        }

        string email = dto.Email.Trim().ToLower();

        // revisamos que el correo no este usado
        var usersCollection = _firebaseService.GetCollection("Users");
        var existe = await usersCollection.WhereEqualTo("Email", email).GetSnapshotAsync();

        if (existe.Count > 0)
        {
            return BadRequest(new { message = "Ya existe una cuenta con ese correo" });
        }

        // creamos los dos documentos para tener los ids
        var userDoc = usersCollection.Document();
        var companyDoc = _firebaseService.GetCollection("Companies").Document();

        // 1. el usuario de la empresa
        var user = new User();
        user.Id = userDoc.Id;
        user.FullName = dto.FullName;
        user.Email = email;
        user.PasswordHash = HashPassword(dto.Password);
        user.Role = "empresa";
        user.CompanyId = companyDoc.Id;
        user.IsActive = true;
        user.CreatedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;

        // 2. la empresa
        var company = new Company();
        company.Id = companyDoc.Id;
        company.Name = dto.CompanyName;
        company.Email = email;
        company.Phone = dto.Phone;
        company.Address = dto.Address;
        company.ContactName = dto.FullName;
        company.UserId = userDoc.Id;
        company.Status = "pendiente";
        company.IsActive = true;
        company.CreatedAt = DateTime.UtcNow;
        company.UpdatedAt = DateTime.UtcNow;

        await userDoc.SetAsync(user);
        await companyDoc.SetAsync(company);

        return Ok(new
        {
            message = "Empresa registrada, espera a que la coordinacion apruebe tu cuenta",
            userId = user.Id,
            companyId = company.Id
        });
    }

    // GET api/companies/mine
    // la empresa ve sus propios datos y su estado de aprobacion
    [Authorize(Roles = "empresa")]
    [HttpGet("mine")]
    public async Task<IActionResult> GetMyCompany()
    {
        string userId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        // buscamos el usuario para saber el id de su empresa
        var userSnap = await _firebaseService.GetCollection("Users").Document(userId).GetSnapshotAsync();
        if (userSnap.Exists == false)
        {
            return NotFound(new { message = "Usuario no encontrado" });
        }

        var user = userSnap.ConvertTo<User>();

        var companySnap = await _firebaseService.GetCollection("Companies").Document(user.CompanyId).GetSnapshotAsync();
        if (companySnap.Exists == false)
        {
            return NotFound(new { message = "No tienes una empresa registrada" });
        }

        return Ok(companySnap.ConvertTo<Company>());
    }

    // misma funcion de hash que en AuthController (tiene que ser igual para que el login funcione)
    private string HashPassword(string password)
    {
        using (SHA256 sha256 = SHA256.Create())
        {
            byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));

            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < bytes.Length; i++)
            {
                builder.Append(bytes[i].ToString("x2"));
            }
            return builder.ToString();
        }
    }
}
