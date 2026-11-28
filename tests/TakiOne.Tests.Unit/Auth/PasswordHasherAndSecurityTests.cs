using TakiOneWUI.Infrastructure.MercadoPago.Auth;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Events;
using Xunit;

namespace TakiOne.Tests.Unit.Auth;

public sealed class PasswordHasherAndSecurityTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void HashAndVerifyPassword_UsesRandomSaltAndConstantTimeCheck()
    {
        var hash1 = _hasher.HashPassword("Admin1234");
        var hash2 = _hasher.HashPassword("Admin1234");

        Assert.NotEqual(hash1, hash2);
        Assert.StartsWith("PBKDF2-SHA512$", hash1);
        Assert.True(_hasher.VerifyPassword("Admin1234", hash1));
        Assert.True(_hasher.VerifyPassword("Admin1234", hash2));
        Assert.False(_hasher.VerifyPassword("admin1234", hash1));
        Assert.False(_hasher.VerifyPassword("WrongPass1", hash1));
    }

    [Theory]
    [InlineData("1234", true)]
    [InlineData("12345678", true)]
    [InlineData("0000", true)]
    [InlineData("123", false)]
    [InlineData("123456789", false)]
    [InlineData("12a4", false)]
    [InlineData("", false)]
    public void PinFormatValidation_Enforces4To8Digits(string pin, bool expected)
    {
        Assert.Equal(expected, _hasher.IsValidPinFormat(pin));
    }

    [Fact]
    public void HashAndVerifyPin_WorksForValidPinsAndRejectsInvalid()
    {
        var hash = _hasher.HashPin("482910");

        Assert.True(_hasher.VerifyPin("482910", hash));
        Assert.False(_hasher.VerifyPin("482911", hash));
        Assert.Throws<ArgumentException>(() => _hasher.HashPin("12"));
    }

    [Theory]
    [InlineData("Pass1234", true)]
    [InlineData("short1", false)]
    [InlineData("onlyletters", false)]
    [InlineData("12345678", false)]
    public void PasswordStrength_Requires8CharsLettersAndDigits(string password, bool expected)
    {
        Assert.Equal(expected, _hasher.IsValidPasswordStrength(password));
    }

    [Theory]
    [InlineData("admin@takione.com", true)]
    [InlineData("invalido", false)]
    [InlineData("sin@dominio", false)]
    public void EmailValidation_MatchesDatabaseCheckConstraint(string email, bool expected)
    {
        Assert.Equal(expected, _hasher.IsValidEmail(email));
    }

    [Theory]
    [InlineData("#2563EB", true)]
    [InlineData("#a0b1c2", true)]
    [InlineData("2563EB", false)]
    [InlineData("#ZZZZZZ", false)]
    public void HexColorValidation_MatchesDatabaseCheckConstraint(string color, bool expected)
    {
        Assert.Equal(expected, _hasher.IsValidHexColor(color));
    }

    [Fact]
    public void SessionContext_TracksTerminalUserAndCashSessionIndependently()
    {
        var ctx = new SessionContext();
        Assert.False(ctx.EstaAutenticado);

        ctx.SetTerminalContext(1, "Ferreteria Taki", 10, "Matriz", 100, "Caja 1");
        ctx.SetUsuario(5, "Angel Admin", RolesConstants.Admin, esAdministradorPrincipal: true);
        ctx.SetSesionCaja(999);

        Assert.True(ctx.EstaAutenticado);
        Assert.True(ctx.EsAdministrador);
        Assert.True(ctx.TieneSesionCajaAbierta);

        // Al cerrar sesión de usuario, la caja y turno abierto permanecen ligados al equipo
        ctx.ClearUsuario();
        Assert.False(ctx.EstaAutenticado);
        Assert.Equal(100, ctx.CajaId);
        Assert.Equal(999, ctx.SesionCajaId);
    }

    [Fact]
    public async Task InMemoryEventBus_IsolatesFailingSubscriberFromHealthySubscribers()
    {
        var bus = new InMemoryEventBus();
        var healthyCalled = false;

        using var s1 = bus.Subscribe<StockBajoEvent>((_, _) => throw new InvalidOperationException("Fallo simulado"));
        using var s2 = bus.Subscribe<StockBajoEvent>((_, _) =>
        {
            healthyCalled = true;
            return Task.CompletedTask;
        });

        await bus.PublishAsync(
            new StockBajoEvent(1, "SKU-1", "Cable", 2, 5, "STOCK_BAJO", DateTime.UtcNow),
            TestContext.Current.CancellationToken);

        Assert.True(healthyCalled);
    }

    [Fact]
    public void TokenProtector_EncryptsAndDecryptsRoundTripWithDpapi()
    {
        var protector = new TokenProtector();
        const string secret = "APP_USR-1234567890-token-secreto";

        var cipher = protector.Protect(secret);
        var plain = protector.Unprotect(cipher);

        Assert.NotEmpty(cipher);
        Assert.Equal(secret, plain);
    }
}
