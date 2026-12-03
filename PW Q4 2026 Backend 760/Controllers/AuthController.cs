using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using PW_Q4_2026_Backend_760.DTOs;
using PW_Q4_2026_Backend_760.Services;

namespace PW_Q4_2026_Backend_760.Controllers;

//controlador para lo de la autenticación

// registro, login, cerrar sesion, ver mi perfil y recuperar contraseña
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly FirebaseService _firebaseService;
    private readonly IConfiguration _configuration;

    public AuthController(FirebaseService firebaseService, IConfiguration configuration)
    {
        _firebaseService = firebaseService;
        _configuration = configuration;
    }

    // registro
    // todos los que se registran quedan como estudiante
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        // validamos que no venga nada vacio
        if (dto.FullName == "" || dto.Email == "" || dto.Password == "")
        {
            return BadRequest(new { message = "Nombre, correo y contraseña son obligatorios" });
        }

        if (dto.Password.Length < 6)
        {
            return BadRequest(new { message = "La contraseña debe tener al menos 6 caracteres" });
        }

        // pasamos el correo a minusculas para que no haya duplicados por mayusculas
        string email = dto.Email.Trim().ToLower();

        // revisamos y validamos si ya existe un usuario con ese correo
        var usersCollection = _firebaseService.GetCollection("Users");
        var query = await usersCollection.WhereEqualTo("Email", email).GetSnapshotAsync();

        if (query.Count > 0)
        {
            return BadRequest(new { message = "Ya existe una cuenta con ese correo" });
        }

        // creamos el documento nuevo para tener el id
        var newDoc = usersCollection.Document();

        var user = new Models.User();
        user.Id = newDoc.Id;
        user.FullName = dto.FullName;
        user.Email = email;
        user.PasswordHash = HashPassword(dto.Password);
        user.Role = "estudiante";
        user.Career = dto.Career;
        user.AccountNumber = dto.AccountNumber;
        // el admin lo tiene que habilitar despues
        user.IsEnabledForInternship = false; 
        user.IsActive = true;
        user.CreatedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;

        // guardamos en firestore
        await newDoc.SetAsync(user);

        return Ok(new { message = "Usuario registrado correctamente :)", id = user.Id });
    }

    // ==================== LOGIN ====================
    // POST api/auth/login
    // si el correo y contraseña estan bien le devolvemos el token
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        if (dto.Email == "" || dto.Password == "")
        {
            return BadRequest(new { message = "El Correo y Contraseña son obligatorios" });
        }

        string email = dto.Email.Trim().ToLower();

        // buscamos el usuario por correo
        var usersCollection = _firebaseService.GetCollection("Users");
        var query = await usersCollection.WhereEqualTo("Email", email).GetSnapshotAsync();

        if (query.Count == 0)
        {
            return Unauthorized(new { message = "El Correo o contraseña son incorrectos" });
        }

        // agarramos el primer usuario que encontro
        var user = query.Documents[0].ConvertTo<Models.User>();

        // comparamos el hash de la contraseña que mandó con el que esta guardado
        if (user.PasswordHash != HashPassword(dto.Password))
        {
            return Unauthorized(new { message = "Correo o contraseña incorrectos" });
        }

        // si la cuenta esta desactivada no lo dejamos entrar, que se aguante jsasj
        if (user.IsActive == false)
        {
            return Unauthorized(new { message = "Tu cuenta esta desactivada, contacta a la coordinacion" });
        }

        // creamos el token
        string token = CreateToken(user);

        // devolvemos el token y los datos del usuario sin la contraseña
        
        return Ok(new
        {
            token = token,
            user = new
            {
                id = user.Id,
                fullName = user.FullName,
                email = user.Email,
                role = user.Role,
                career = user.Career,
                accountNumber = user.AccountNumber,
                isEnabledForInternship = user.IsEnabledForInternship,
                companyId = user.CompanyId
            }
        });
    }

    // esta es la opcion de mi perfil
    
    // sirve para que el frontend revise si la sesion sigue activa
    // y para traer los datos actualizados del usuario
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        // sacamos el id del usuario que viene dentro del token
        string? userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (userId == null)
        {
            return Unauthorized(new { message = "Token no valido :(" });
        }

        var doc = await _firebaseService.GetCollection("Users").Document(userId).GetSnapshotAsync();

        if (doc.Exists == false)
        {
            return NotFound(new { message = "Usuario no encontrado :(" });
        }

        var user = doc.ConvertTo<Models.User>();

        if (user.IsActive == false)
        {
            return Unauthorized(new { message = "Tu cuenta está desactivada :(" });
        }

        return Ok(new
        {
            id = user.Id,
            fullName = user.FullName,
            email = user.Email,
            role = user.Role,
            career = user.Career,
            accountNumber = user.AccountNumber,
            isEnabledForInternship = user.IsEnabledForInternship,
            companyId = user.CompanyId
        });
    }

    // acá para cerrar la sesión
  
    // como usamos JWT el token se borra en el frontend
    // este endpoint es solo para confirmar
    [Authorize]
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        return Ok(new { message = "Sesion cerrada" });
    }

    // si el usuario olvidó la contraseña por no guardarla xd
    
  
    // genera un codigo de 6 numeros que dura 15 minutos
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordDto dto)
    {
        string email = dto.Email.Trim().ToLower();

        var usersCollection = _firebaseService.GetCollection("Users");
        var query = await usersCollection.WhereEqualTo("Email", email).GetSnapshotAsync();

        if (query.Count == 0)
        {
            return NotFound(new { message = "No existe una cuenta con ese correo" });
        }

        var userDoc = query.Documents[0];

        // con random generamos un codigo aleatorio de 6 digitos
        Random random = new Random();
        string code = random.Next(100000, 999999).ToString();

        // guardamos el codigo y cuando vence
        var cambios = new Dictionary<string, object>
        {
            
            { "ResetCode", code },
            { "ResetCodeExpires", DateTime.UtcNow.AddMinutes(15) },
            { "UpdatedAt", DateTime.UtcNow }
            
        };
        await userDoc.Reference.UpdateAsync(cambios);

        // acá el codigo se debería mandar por correo
        // por ahorita lo devolvemos en la respuesta para poder probar
        return Ok(new { message = "Codigo de recuperacion generado", code = code });
    }

    // cambiar contraseña con código
    
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordDto dto)
    {
        if (dto.NewPassword.Length < 6)
        {
            return BadRequest(new { message = "La contraseña debe tener por lo menos 6 caracteres" });
        }

        string email = dto.Email.Trim().ToLower();

        var usersCollection = _firebaseService.GetCollection("Users");
        var query = await usersCollection.WhereEqualTo("Email", email).GetSnapshotAsync();

        if (query.Count == 0)
        {
            return NotFound(new { message = "No existe una cuenta con ese correo" });
        }

        var userDoc = query.Documents[0];
        var user = userDoc.ConvertTo<Models.User>();

        // revisamos que el codigo sea el mismo
        if (user.ResetCode == "" || user.ResetCode != dto.Code)
        {
            return BadRequest(new { message = "El codigo no es correcto" });
        }

        // revisamos que no haya vencido
        if (user.ResetCodeExpires == null || user.ResetCodeExpires < DateTime.UtcNow)
        {
            return BadRequest(new { message = "El codigo ya vencio, pide otro" });
        }

        // guardamos la nueva contraseña y borramos el codigo
        var cambios = new Dictionary<string, object>
        {
            { "PasswordHash", HashPassword(dto.NewPassword) },
            { "ResetCode", "" },
            // lo ponemos vencido para que no se pueda usar otra vez
            { "ResetCodeExpires", DateTime.UtcNow }, 
            { "UpdatedAt", DateTime.UtcNow }
        };
        await userDoc.Reference.UpdateAsync(cambios);

        return Ok(new { message = "Contraseña actualizada correctamente" });
    }

    // estas son las funciones de ayuda

    // convierte la contraseña en un hash SHA256 para no guardarla en texto normal
    private string HashPassword(string password)
    {
        using (SHA256 sha256 = SHA256.Create())
        {
            byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));

            // convertimos ls bytes a texto
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < bytes.Length; i++)
            {
                builder.Append(bytes[i].ToString("x2"));
            }
            return builder.ToString();
        }
    }

    // crea el token JWT con el id, correo y rol del usuario
    private string CreateToken(Models.User user)
    {
        // leemos los datos del appsettings.json
        string key = _configuration["Jwt:Key"]!;
        string issuer = _configuration["Jwt:Issuer"]!;
        string audience = _configuration["Jwt:Audience"]!;
        int hours = int.Parse(_configuration["Jwt:ExpireHours"]!);

        // datos que van adentro del token
        var claims = new List<Claim>();
        claims.Add(new Claim(ClaimTypes.NameIdentifier, user.Id));
        claims.Add(new Claim(ClaimTypes.Email, user.Email));
        claims.Add(new Claim(ClaimTypes.Name, user.FullName));
        claims.Add(new Claim(ClaimTypes.Role, user.Role));

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            // el token vence despues de estas horas
            expires: DateTime.UtcNow.AddHours(hours), 
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
