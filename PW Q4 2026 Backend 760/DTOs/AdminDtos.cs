namespace PW_Q4_2026_Backend_760.DTOs;

// los DTOs que usa el panel de administrado

// para editar los datos de una empresa
public class UpdateCompanyDto
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactName { get; set; } = string.Empty;
}

// para habilitar a un estudiante para la practica
public class EnableStudentDto
{
    public string Career { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
}

// para editar los datos de un estudiante
public class UpdateStudentDto
{
    public string FullName { get; set; } = string.Empty;
    public string Career { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
}

// para crear o editar una carrera con sus horas
public class CareerDto
{
    public string Name { get; set; } = string.Empty;
    public double RequiredHours { get; set; } = 0;
}
