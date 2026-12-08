using Google.Cloud.Storage.V1;

namespace PW_Q4_2026_Backend_760.Services;

// esta clase es para subir y bajar archivos de firebase storage
// la usan las postulaciones (cv y carta) y las constancias
public class StorageHelper
{
    // el cliente de storage, lo creamos una sola vez
    private static StorageClient? _client;

    private static StorageClient GetClient()
    {
        if (_client == null)
        {
            // usamos las mismas credenciales de firebase que el FirebaseService
            var path = Path.Combine(AppContext.BaseDirectory, "Config", "firebase-credentials.json");
            Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", path);

            _client = StorageClient.Create();
        }
        return _client;
    }

    // sube un archivo al bucket en la ruta que le digamos
    public static async Task Upload(string bucket, string ruta, Stream archivo, string tipo)
    {
        var client = GetClient();
        await client.UploadObjectAsync(bucket, ruta, tipo, archivo);
    }

    // baja un archivo del bucket y lo devuelve en bytes
    public static async Task<byte[]> Download(string bucket, string ruta)
    {
        var client = GetClient();

        using (var memoria = new MemoryStream())
        {
            await client.DownloadObjectAsync(bucket, ruta, memoria);
            return memoria.ToArray();
        }
    }
}
