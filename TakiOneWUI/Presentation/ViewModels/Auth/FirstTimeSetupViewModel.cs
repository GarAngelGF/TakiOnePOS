using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Auth;

public sealed class FirstTimeSetupViewModel : ViewModelBase
{
    private readonly SetupInicialService _setupService;

    public FirstTimeSetupViewModel(SetupInicialService setupService)
    {
        _setupService = setupService;
    }

    public async Task<Result<SetupInicialResultadoDto>> GuardarSetupAsync(SetupInicialDto dto)
    {
        IsBusy = true;
        ClearStatus();
        try
        {
            var result = await _setupService.EjecutarSetupInicialAsync(dto);
            if (result.IsFailure)
                SetStatus(result.ErrorMessage ?? "Error en configuración inicial.", isError: true);
            else
                SetStatus("Configuración inicial completada correctamente.");

            return result;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
