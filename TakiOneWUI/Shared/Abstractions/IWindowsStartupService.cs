using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Shared.Abstractions;

public interface IWindowsStartupService
{
    bool EstaHabilitado();

    Result ConfigurarInicioAutomatico(bool habilitar, string? rutaEjecutable = null);
}
