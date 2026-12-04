namespace TakiOneWUI.Infrastructure.Hardware.Printing;

/// <summary>
/// Comando general estándar ESC/POS para apertura del cajón de efectivo (0x1B 0x70 0x00 0x19 0xFA).
/// </summary>
public sealed class DrawerTrigger
{
    public const string DefaultPulseHex = "1B700019FA";

    public static readonly byte[] DefaultPulse = [0x1B, 0x70, 0x00, 0x19, 0xFA];

    public byte[] ObtenerPulsoEstandar() => DefaultPulse;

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
