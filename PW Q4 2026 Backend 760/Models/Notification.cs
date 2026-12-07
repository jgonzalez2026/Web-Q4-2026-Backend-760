using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// notificacion pa un usuario (coleccion Notifications)
// ej: cuando cambia el estado de una postulacion o le llega una oferta
[FirestoreData]
public class Notification
{
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    // a quien le llega
    [FirestoreProperty]
    public string UserId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Message { get; set; } = string.Empty;

    // tipo: postulacion, oferta, bitacora, practica
    [FirestoreProperty]
    public string Type { get; set; } = string.Empty;

    // el id de la postulacion relacionada
    [FirestoreProperty]
    public string ApplicationId { get; set; } = string.Empty;

    [FirestoreProperty]
    public bool IsRead { get; set; } = false;

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
