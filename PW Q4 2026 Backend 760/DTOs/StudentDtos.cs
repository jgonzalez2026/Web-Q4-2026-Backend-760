namespace PW_Q4_2026_Backend_760.DTOs;

// lo que manda el estudiante para postular
// va como form-data porque lleva archivos
public class ApplyDto
{
    public string PositionId { get; set; } = string.Empty;

    // el curriculum es obligatorio, la carta no
    public IFormFile? Cv { get; set; }
    public IFormFile? CoverLetter { get; set; }
}
