namespace PW_Q4_2026_Backend_760.DTOs;
//Estudiante asignado: Jesús Peña

// Aquí, van los datos que manda el estudiante al registrar horas en su bitácora (fecha, horas y descripción).
public class LogEntryDto
{
    public DateTime Date { get; set; }
    public double Hours { get; set; }
    public string Description { get; set; } = string.Empty;
}

// Aquí, va la observación que deja la empresa al aprobar o rechazar un registro de bitácora.
public class ReviewLogDto
{
    public string Comment { get; set; } = string.Empty;
}

// Aquí, van los datos para la calificación final (de 0 a 100) y la evaluación que pone la empresa.
public class EvaluationDto
{
    public int Grade { get; set; }
    public string Evaluation { get; set; } = string.Empty;
}