using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Shared.Abstractions;

/// <summary>
/// Almacenamiento local en disco para imágenes de productos, departamentos y subdepartamentos
/// fuera de SQL Server (en BD solo se persiste la ruta relativa en ImagenRuta).
/// </summary>
public interface ILocalImageStorageService
{
    string RootDirectory { get; }

    Task<Result<string>> GuardarImagenAsync(
        string sourceFilePath,
        string categoryFolder,
        string? previousStoredPath = null,
        CancellationToken cancellationToken = default);

    void EliminarImagenSiExiste(string? storedPath);

    string? ResolverRutaAbsolutaExistente(string? storedPath);
}
