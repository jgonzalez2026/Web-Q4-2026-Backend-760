namespace PW_Q4_2026_Backend_760.DTOs;

// datos que manda el frontend cuando alguien se registra
// todos los nuevos que se registran salen como estudiante
public class RegisterDto
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Career { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
}
