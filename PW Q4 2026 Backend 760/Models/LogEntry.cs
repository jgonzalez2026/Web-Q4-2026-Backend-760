using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// Registro de la bitacora del estudiante
// aca el estado puede ser: pendiente, validada o rechazada
// cuando es validada ya no se puede cambiar
[FirestoreData]
public class LogEntry
{
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty]
    public string InternshipId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string StudentId { get; set; } = string.Empty;

    // dia en que hizo las actividades
    [FirestoreProperty]
    public DateTime Date { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public double Hours { get; set; } = 0;

    [FirestoreProperty]
    public string Description { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Status { get; set; } = "pendiente";

    // comentario de la empresa cuando valida o rechaza
    [FirestoreProperty]
    public string Comment { get; set; } = string.Empty;

    // id del usuario de la empresa que valido
    [FirestoreProperty]
    public string ValidatedBy { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime? ValidatedAt { get; set; }

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
