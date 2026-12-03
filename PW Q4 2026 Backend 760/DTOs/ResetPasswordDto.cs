namespace PW_Q4_2026_Backend_760.DTOs;

// el usuario manda el codigo que recibio y la nueva contraseña
public class ResetPasswordDto
{
    public string Email { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}
