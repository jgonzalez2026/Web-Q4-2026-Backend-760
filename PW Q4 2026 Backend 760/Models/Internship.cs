using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// Practica de un estudiante
// se crea cuando el estudiante acepta alguna oferta
// el estado puede ser: en curso o finalizada
[FirestoreData]
public class Internship
{
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty]
    public string StudentId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string PositionId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string CompanyId { get; set; } = string.Empty;

    // horas que pide la carrera del estudiante
    [FirestoreProperty]
    public double RequiredHours { get; set; } = 0;

    // horas que la empresa ya validó
    [FirestoreProperty]
    public double ValidatedHours { get; set; } = 0;

    [FirestoreProperty]
    public string Status { get; set; } = "en curso";

    // la evaluación final que pone la empresa
    [FirestoreProperty]
    public string FinalEvaluation { get; set; } = string.Empty;

    [FirestoreProperty]
    public int FinalGrade { get; set; } = 0;

    // link de la constancia en el firebase 
    [FirestoreProperty]
    public string CertificateUrl { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime StartDate { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime? EndDate { get; set; }

    [FirestoreProperty]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
