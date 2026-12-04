using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.Platform.Storage;

/// <summary>
/// Administra copias locales persistentes de imágenes en LocalAppData\TakiOnePOS\Images
/// (subcarpetas Products, Departments y Business), compatible tanto con despliegue MSIX como unpackaged.
/// </summary>
public sealed class LocalImageStorageService : ILocalImageStorageService
{
    public const string ProductsFolder = "Products";
    public const string DepartmentsFolder = "Departments";
    public const string BusinessFolder = "Business";

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".bmp"
    };

    private static readonly HashSet<string> AllowedCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        ProductsFolder, DepartmentsFolder, BusinessFolder
    };

    public LocalImageStorageService()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TakiOnePOS",
            "Images"))
    {
    }

    public LocalImageStorageService(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
            throw new ArgumentException("La carpeta raíz de imágenes no puede estar vacía.", nameof(rootDirectory));

        RootDirectory = Path.GetFullPath(rootDirectory);
    }

    public string RootDirectory { get; }

    public async Task<Result<string>> GuardarImagenAsync(
        string sourceFilePath,
        string categoryFolder,
        string? previousStoredPath = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
            return Result.Fail<string>(ErrorCodes.NotFound, "El archivo de imagen seleccionado no existe.");

        var trimmedCategory = categoryFolder?.Trim() ?? string.Empty;
        var normalizedCategory = AllowedCategories.FirstOrDefault(c =>
            string.Equals(c, trimmedCategory, StringComparison.OrdinalIgnoreCase));

        if (normalizedCategory is null)
            return Result.Fail<string>(ErrorCodes.ValidationError, "Categoría de imagen inválida.");

        var ext = Path.GetExtension(sourceFilePath)?.ToLowerInvariant() ?? string.Empty;
        if (!AllowedExtensions.Contains(ext))
            return Result.Fail<string>(ErrorCodes.ValidationError, "Formato de imagen no soportado. Usa PNG, JPG, JPEG, WEBP o BMP.");

        try
        {
            var destDir = Path.Combine(RootDirectory, normalizedCategory);
            Directory.CreateDirectory(destDir);

            var fileName = $"{Guid.NewGuid():N}{ext}";
            var destFullPath = Path.Combine(destDir, fileName);

            await using (var src = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
            await using (var dst = new FileStream(destFullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await src.CopyToAsync(dst, cancellationToken).ConfigureAwait(false);
            }

            if (!string.IsNullOrWhiteSpace(previousStoredPath))
                EliminarImagenSiExiste(previousStoredPath);

            var relativePath = $"{normalizedCategory}/{fileName}";
            return Result.Ok(relativePath);
        }
        catch (Exception ex)
        {
            return Result.Fail<string>(ErrorCodes.UnexpectedError, $"No se pudo copiar la imagen local: {ex.Message}");
        }
    }

    public void EliminarImagenSiExiste(string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath))
            return;

        try
        {
            var candidate = ResolveCandidateFullPath(storedPath);
            if (candidate is null)
                return;

            // Seguridad: solo borrar archivos administrados dentro de RootDirectory
            var rootWithSep = RootDirectory.EndsWith(Path.DirectorySeparatorChar)
                ? RootDirectory
                : RootDirectory + Path.DirectorySeparatorChar;

            if (!candidate.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
                return;

            if (File.Exists(candidate))
                File.Delete(candidate);
        }
        catch
        {
            // No bloquear la operación si el archivo está temporalmente en uso
        }
    }

    public string? ResolverRutaAbsolutaExistente(string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath))
            return null;

        try
        {
            var candidate = ResolveCandidateFullPath(storedPath);
            return candidate is not null && File.Exists(candidate) ? candidate : null;
        }
        catch
        {
            return null;
        }
    }

    private string? ResolveCandidateFullPath(string storedPath)
    {
        var trimmed = storedPath.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return null;

        if (Path.IsPathRooted(trimmed))
            return Path.GetFullPath(trimmed);

        var combined = Path.GetFullPath(Path.Combine(RootDirectory, trimmed.Replace('/', Path.DirectorySeparatorChar)));
        var rootWithSep = RootDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? RootDirectory
            : RootDirectory + Path.DirectorySeparatorChar;

        // Prevenir path traversal (../)
        return combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase) ? combined : null;
    }
}
