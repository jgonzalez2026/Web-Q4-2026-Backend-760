using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// Postulacion de un estudiante a una plaza
// los estados pueden ser: enviada, preseleccionada, entrevista, seleccionada
// rechazada, aceptada o cancelada
[FirestoreData]
public class Application
{
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty]
    public string StudentId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string PositionId { get; set; } = string.Empty;

    // lo guardamos aquí tambien para buscar mas facil las postulaciones de una empresa
    [FirestoreProperty]
    public string CompanyId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Status { get; set; } = "enviada";

    // links de los archivos en firebase 
    [FirestoreProperty]
    public string CvUrl { get; set; } = string.Empty;

    [FirestoreProperty]
    public string CoverLetterUrl { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
