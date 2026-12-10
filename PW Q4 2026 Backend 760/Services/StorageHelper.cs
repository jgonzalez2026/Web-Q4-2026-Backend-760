namespace PW_Q4_2026_Backend_760.Services;

// esta clase sube y baja los archivos (cv, carta y constancias)
// firebase storage pide el plan de pago, pero el inge nos dejó a nuestra elección, así que lo simulamos
// guardamos los archivos en la carpeta "Storage" del proyecto con las mismas rutas que tendria el bucket (applications/documents/ y internships/certificates/)
public class StorageHelper
{
    // la carpeta donde quedan los archivos
    private static string GetCarpeta()
    {
        return Path.Combine(Directory.GetCurrentDirectory(), "Storage");
    }

    // guarda un archivo en la ruta que le digamos
    // el bucket ya no se usa pero lo dejamos pa no cambiar los controladores
    public static async Task Upload(string bucket, string ruta, Stream archivo, string tipo)
    {
        string rutaCompleta = Path.Combine(GetCarpeta(), ruta);

        // si la carpeta no existe la creamos
        Directory.CreateDirectory(Path.GetDirectoryName(rutaCompleta)!);

        using (var destino = File.Create(rutaCompleta))
        {
            await archivo.CopyToAsync(destino);
        }
    }

    // lee un archivo guardado y lo devuelve en bytes
    public static async Task<byte[]> Download(string bucket, string ruta)
    {
        string rutaCompleta = Path.Combine(GetCarpeta(), ruta);

        if (File.Exists(rutaCompleta) == false)
        {
            throw new FileNotFoundException("No se encontro el archivo " + ruta);
        }

        return await File.ReadAllBytesAsync(rutaCompleta);
    }
}
