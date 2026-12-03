using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// Empresa que ofrece plazas de practica 
// en esta los estados pueden ser: pendiente, aprobada o rechazada
[FirestoreData]
public class Company
{
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Name { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Email { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Phone { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Address { get; set; } = string.Empty;

    // nombre de la persona encargada de los practicantes
    [FirestoreProperty]
    public string ContactName { get; set; } = string.Empty;

    // id del usuario que maneja esta empresa
    [FirestoreProperty]
    public string UserId { get; set; } = string.Empty;

    // el admin tiene que aprobarla antes de que publique plazas
    [FirestoreProperty]
    public string Status { get; set; } = "pendiente";

    [FirestoreProperty]
    public bool IsActive { get; set; } = true;

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
