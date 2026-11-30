using System.Text;

namespace SmileTrack_MVC.Helpers;

public static class SecureFileValidation
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static async Task<(bool Valido, string? Extension, string? Error)> ValidarImagenOpcionAsync(
        IFormFile archivo,
        CancellationToken ct = default)
    {
        if (archivo is null || archivo.Length == 0)
            return (false, null, "No se recibió ningún archivo.");
        if (archivo.Length > 5 * 1024 * 1024)
            return (false, null, "El archivo supera el límite de 5 MB.");

        await using var stream = archivo.OpenReadStream();
        byte[] header = new byte[12];
        int read = await stream.ReadAsync(header, 0, header.Length, ct);
        if (read < 8)
            return (false, null, "El archivo está vacío o está dañado.");

        if (HeaderIgual(header, PngSignature, read))
            return archivo.ContentType.StartsWith("image/png", StringComparison.OrdinalIgnoreCase)
                ? (true, ".png", null)
                : (false, null, "El contenido no coincide con el tipo declarado.");

        if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return archivo.ContentType.StartsWith("image/jpeg", StringComparison.OrdinalIgnoreCase)
                ? (true, ".jpg", null)
                : (false, null, "El contenido no coincide con el tipo declarado.");

        if (read >= 12 &&
            header[0] == 82 && header[1] == 73 && header[2] == 70 && header[3] == 70 &&
            header[8] == 87 && header[9] == 69 && header[10] == 66 && header[11] == 80)
            return archivo.ContentType.StartsWith("image/webp", StringComparison.OrdinalIgnoreCase)
                ? (true, ".webp", null)
                : (false, null, "El contenido no coincide con el tipo declarado.");

        return (false, null, "El archivo no contiene una imagen JPG, PNG o WEBP válida.");
    }

    public static async Task<(bool Valido, string? Extension, string? Error)> ValidarEvidenciaPqrAsync(
        IFormFile archivo,
        CancellationToken ct = default)
    {
        if (archivo is null || archivo.Length == 0)
            return (false, null, "No se recibió ningún archivo.");
        if (archivo.Length > 5 * 1024 * 1024)
            return (false, null, "El archivo supera el límite de 5 MB.");

        await using var stream = archivo.OpenReadStream();
        byte[] header = new byte[12];
        int read = await stream.ReadAsync(header, 0, header.Length, ct);
        if (read < 8)
            return (false, null, "El archivo está vacío o está dañado.");

        if (HeaderIgual(header, PngSignature, read))
            return archivo.ContentType.Equals("image/png", StringComparison.OrdinalIgnoreCase)
                ? (true, ".png", null)
                : (false, null, "El contenido no coincide con el tipo declarado.");

        if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return archivo.ContentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
                ? (true, ".jpg", null)
                : (false, null, "El contenido no coincide con el tipo declarado.");

        if (read >= 5)
        {
            var pdfHeader = Encoding.ASCII.GetString(header[..Math.Min(read, 5)]);
            if (pdfHeader == "%PDF-" && archivo.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
                return (true, ".pdf", null);
        }

        return (false, null, "El archivo no contiene una imagen JPG, PNG o un PDF válido.");
    }

    private static bool HeaderIgual(byte[] header, byte[] signature, int read)
    {
        if (read < signature.Length) return false;
        for (int i = 0; i < signature.Length; i++)
            if (header[i] != signature[i]) return false;
        return true;
    }
}
