namespace TakiOneWUI.Infrastructure.Hardware.Printing;

/// <summary>
/// Convierte secuencias hexadecimales ESC/POS (por defecto 0x1B 0x70 0x00 0x19 0xFA) en bytes de pulso de cajón.
/// </summary>
public sealed class DrawerTrigger
{
    public static readonly byte[] DefaultPulse = [0x1B, 0x70, 0x00, 0x19, 0xFA];

    public byte[] ParsePulseCommand(string? hexCommand)
    {
        if (string.IsNullOrWhiteSpace(hexCommand))
            return DefaultPulse;

        var clean = hexCommand.Replace(" ", string.Empty).Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
        if (clean.Length < 4 || clean.Length % 2 != 0)
            return DefaultPulse;

        try
        {
            return Convert.FromHexString(clean);
        }
        catch (FormatException)
        {
            return DefaultPulse;
        }
    }
}
