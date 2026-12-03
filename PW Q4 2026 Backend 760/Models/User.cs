using Google.Cloud.Firestore;

namespace PW_Q4_2026_Backend_760.Models;

// Esta clase representa a un usuario del sistema
// Los roles pueden ser: admin, empresa o estudiante
[FirestoreData]
public class User
{
    // id del documento en firestore
    [FirestoreProperty]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty]
    public string FullName { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Email { get; set; } = string.Empty;

    // aqui no guardamos la contraseña normal, solo el hash
    [FirestoreProperty]
    public string PasswordHash { get; set; } = string.Empty;

    // rol del usuario, por defecto es estudiante
    [FirestoreProperty]
    public string Role { get; set; } = "estudiante";

    // datos que solo usa el estudiante
    [FirestoreProperty]
    public string Career { get; set; } = string.Empty;

    [FirestoreProperty]
    public string AccountNumber { get; set; } = string.Empty;

    // si la coordinacion ya lo habilito para hacer la practica
    [FirestoreProperty]
    public bool IsEnabledForInternship { get; set; } = false;

    // dato que solo usa la empresa (el id de su empresa)
    [FirestoreProperty]
    public string CompanyId { get; set; } = string.Empty;

    // si la cuenta esta activa o desactivada, porque no se borran los usuarios creados
    [FirestoreProperty]
    public bool IsActive { get; set; } = true;

    // para recuperar la contraseña
    [FirestoreProperty]
    public string ResetCode { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime? ResetCodeExpires { get; set; }

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
