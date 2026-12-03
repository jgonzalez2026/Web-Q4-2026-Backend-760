using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// Plaza de practica que publica una empresa
// el estado puede ser: pendiente, publicada,cerrada o suspendida
// la modalidad aquí puede ser: presencial, remota o hibrida
[FirestoreData]
public class Position
{
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty]
    public string CompanyId { get; set; } = string.Empty;

    // nombre del puesto
    [FirestoreProperty]
    public string Title { get; set; } = string.Empty;

    // carrera que se necesita para la plaza
    [FirestoreProperty]
    public string Career { get; set; } = string.Empty;

    // cuantos practicantes acepta en total
    [FirestoreProperty]
    public int Slots { get; set; } = 1;

    // cuantos cupos quedan libres
    [FirestoreProperty]
    public int AvailableSlots { get; set; } = 1;

    [FirestoreProperty]
    public string Modality { get; set; } = "presencial";

    [FirestoreProperty]
    public string Location { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Schedule { get; set; } = string.Empty;

    // por ejemplo "3 meses"
    [FirestoreProperty]
    public string Duration { get; set; } = string.Empty;

    // lo que va a hacer el practicante
    [FirestoreProperty]
    public string Functions { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Status { get; set; } = "pendiente";

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
