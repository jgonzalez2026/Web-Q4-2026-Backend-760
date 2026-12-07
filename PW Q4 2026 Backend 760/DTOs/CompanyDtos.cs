namespace PW_Q4_2026_Backend_760.DTOs;
//hecha por: Jorge Valeriano
// DTOs que usa el panel de empresa para que una empresa cree su cuenta
public class RegisterCompanyDto
{
    // datos del encargado (el usuario que va a iniciar sesion)
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    // datos de la empresa
    public string CompanyName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
}

// para crear o editar una plaza
public class PositionDto
{
    public string Title { get; set; } = string.Empty;
    public string Career { get; set; } = string.Empty;
    public int Slots { get; set; } = 1;
    public string Modality { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Schedule { get; set; } = string.Empty;
    public string Duration { get; set; } = string.Empty;
    public string Functions { get; set; } = string.Empty;
}

// para cambiar el estado de una postulacion
public class ChangeStatusDto
{
    public string Status { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
}
