using System.Security.Cryptography;
using System.Text;
using TakiOne.MpGateway.Api.Options;

namespace TakiOne.MpGateway.Api.Security;

public sealed record EncryptedSecret(byte[] CipherText, string Algorithm, string KeyVersion);

public interface ISecretCipher
{
    EncryptedSecret Encrypt(string plainText);
    string Decrypt(byte[] cipherText, string? keyVersion = null);
}

/// <summary>
/// Cifrado autenticado AES-256-GCM en servidor (formato: nonce[12] || tag[16] || ciphertext).
/// Permite despliegue local por tienda compartido entre múltiples cajas/usuarios Windows y rotación vía KeyVersion.
/// </summary>
public sealed class AesGcmSecretCipher : ISecretCipher
{
    public const string AlgorithmName = "AES256-GCM";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly string _currentKeyVersion;
    private readonly IReadOnlyDictionary<string, byte[]> _keysByVersion;

    public AesGcmSecretCipher(MercadoPagoServerOptions options)
        : this(
            string.IsNullOrWhiteSpace(options.EncryptionKeyVersion) ? "v1" : options.EncryptionKeyVersion.Trim(),
            ResolveOrProvisionMasterKey(options.EncryptionMasterKeyBase64))
    {
    }

    public AesGcmSecretCipher(string keyVersion, byte[] masterKey32Bytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyVersion);
        if (masterKey32Bytes is null || masterKey32Bytes.Length != 32)
            throw new ArgumentException("La llave maestra AES-256-GCM debe medir exactamente 32 bytes (256 bits).", nameof(masterKey32Bytes));

        _currentKeyVersion = keyVersion;
        _keysByVersion = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [keyVersion] = (byte[])masterKey32Bytes.Clone()
        };
    }

    public AesGcmSecretCipher(string currentKeyVersion, IReadOnlyDictionary<string, byte[]> keyRing)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currentKeyVersion);
        if (!keyRing.ContainsKey(currentKeyVersion))
            throw new ArgumentException("El anillo de llaves debe incluir currentKeyVersion.", nameof(keyRing));

        _currentKeyVersion = currentKeyVersion;
        _keysByVersion = keyRing.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.Length == 32 ? (byte[])kv.Value.Clone() : throw new ArgumentException($"Llave inválida para versión {kv.Key}."),
            StringComparer.Ordinal);
    }

    public EncryptedSecret Encrypt(string plainText)
    {
        ArgumentException.ThrowIfNullOrEmpty(plainText);

        var key = _keysByVersion[_currentKeyVersion];
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Encrypt(nonce, plainBytes, cipherBytes, tag);
        }

        CryptographicOperations.ZeroMemory(plainBytes);

        var payload = new byte[NonceSize + TagSize + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, payload, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, payload, NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, payload, NonceSize + TagSize, cipherBytes.Length);

        return new EncryptedSecret(payload, AlgorithmName, _currentKeyVersion);
    }

    public string Decrypt(byte[] cipherText, string? keyVersion = null)
    {
        ArgumentNullException.ThrowIfNull(cipherText);
        if (cipherText.Length <= NonceSize + TagSize)
            throw new CryptographicException("Payload cifrado inválido o truncado.");

        var version = string.IsNullOrWhiteSpace(keyVersion) ? _currentKeyVersion : keyVersion.Trim();
        if (!_keysByVersion.TryGetValue(version, out var key))
            throw new CryptographicException($"Versión de llave de cifrado no disponible: {version}.");

        var nonce = cipherText.AsSpan(0, NonceSize);
        var tag = cipherText.AsSpan(NonceSize, TagSize);
        var cipher = cipherText.AsSpan(NonceSize + TagSize);
        var plainBytes = new byte[cipher.Length];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plainBytes);
            return Encoding.UTF8.GetString(plainBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    private static byte[] ResolveOrProvisionMasterKey(string? configuredBase64)
    {
        if (!string.IsNullOrWhiteSpace(configuredBase64))
        {
            var decoded = Convert.FromBase64String(configuredBase64.Trim());
            if (decoded.Length != 32)
                throw new InvalidOperationException("MercadoPago:EncryptionMasterKeyBase64 debe decodificar a exactamente 32 bytes (256 bits).");
            return decoded;
        }

        // Fallback seguro para instalación local por tienda: llave persistida fuera del repositorio en %ProgramData%\TakiOnePOS\keys
        var root = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        if (string.IsNullOrWhiteSpace(root))
            root = AppContext.BaseDirectory;

        var keyDir = Path.Combine(root, "TakiOnePOS", "keys");
        var keyPath = Path.Combine(keyDir, "mp-gateway-v1.key");

        Directory.CreateDirectory(keyDir);
        if (File.Exists(keyPath))
        {
            var existing = Convert.FromBase64String(File.ReadAllText(keyPath).Trim());
            if (existing.Length == 32)
                return existing;
        }

        var generated = RandomNumberGenerator.GetBytes(32);
        File.WriteAllText(keyPath, Convert.ToBase64String(generated));
        return generated;
    }
}
