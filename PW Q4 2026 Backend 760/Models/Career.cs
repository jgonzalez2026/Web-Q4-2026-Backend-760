using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// Carrera con las horas de practica que pide
// el admin define las horas de cada carrera
[FirestoreData]
public class Career
{
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Name { get; set; } = string.Empty;

    [FirestoreProperty]
    public double RequiredHours { get; set; } = 0;
}
