using Microsoft.Win32;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.Hardware.System;

/// <summary>
/// Administra el arranque automático del POS con Windows mediante la clave HKCU\...\Run.
/// </summary>
public sealed class WindowsStartupService : IWindowsStartupService
{
    private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppRegistryValueName = "TakiOnePOS";

    public bool EstaHabilitado()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: false);
            return key?.GetValue(AppRegistryValueName) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    public Result ConfigurarInicioAutomatico(bool habilitar, string? rutaEjecutable = null)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, writable: true);
            if (key is null)
                return Result.Fail(ErrorCodes.UnexpectedError, "No se pudo abrir la clave de inicio de Windows en el Registro.");

            if (habilitar)
            {
                var exePath = string.IsNullOrWhiteSpace(rutaEjecutable)
                    ? global::System.Environment.ProcessPath
                    : rutaEjecutable.Trim();

                if (string.IsNullOrWhiteSpace(exePath))
                    return Result.Fail(ErrorCodes.ValidationError, "No se pudo determinar la ruta del ejecutable para inicio automático.");

                key.SetValue(AppRegistryValueName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(AppRegistryValueName, throwOnMissingValue: false);
            }

            return Result.Ok();
        }
        catch (global::System.Exception ex)
        {
            return Result.Fail(ErrorCodes.UnexpectedError, $"Error al configurar inicio automático: {ex.Message}");
        }
    }
}
