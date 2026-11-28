namespace TakiOneWUI.Modules.Auth.Security;

public interface IPasswordHasher
{
    string HashPassword(string password);

    bool VerifyPassword(string password, string storedHash);

    string HashPin(string pin);

    bool VerifyPin(string pin, string storedHash);

    bool IsValidPinFormat(string? pin);

    bool IsValidPasswordStrength(string? password);

    bool IsValidEmail(string? email);

    bool IsValidHexColor(string? colorHex);
}
