using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// Historial de cambios de estado (coleccion "History")
// cada vez que algo cambia de estado guardamos un registro aqui
// asi tenemos la trazabilidad que pide el proyecto
[FirestoreData]
public class HistoryEntry
{
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    // que cosa cambio: "Company", "Position", "Application", "User", "Internship"
    [FirestoreProperty]
    public string Entity { get; set; } = string.Empty;

    // id del documento que cambio
    [FirestoreProperty]
    public string EntityId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string OldStatus { get; set; } = string.Empty;

    [FirestoreProperty]
    public string NewStatus { get; set; } = string.Empty;

    // quien hizo el cambio
    [FirestoreProperty]
    public string ChangedBy { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Comment { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime Date { get; set; } = DateTime.UtcNow;
}