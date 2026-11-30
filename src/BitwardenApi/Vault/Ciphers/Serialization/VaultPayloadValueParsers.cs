using System.Text;
using System.Buffers.Text;
using BitwardenApi.Primitives;
using BitwardenApi.Vault.Ciphers.Models;

namespace BitwardenApi.Vault.Ciphers.Serialization;

internal static class VaultPayloadValueParsers
{
    public static string ParseString(Span<byte> value) => System.Text.Encoding.UTF8.GetString(value);

    public static TotpValue? ParseTotp(Span<byte> value)
        => TotpValue.TryParse(value, out var totp) ? totp : null;

    public static OpenSshPublicKey ParseSshPublicKey(Span<byte> value)
    {
        string rawKey = System.Text.Encoding.UTF8.GetString(value);
        return OpenSshPublicKey.TryParse(rawKey, out var publicKey)
            ? publicKey
            : OpenSshPublicKey.CreateUnparsed(rawKey);
    }

    public static T ParseNumber<T>(Span<byte> value) where T : IUtf8SpanParsable<T>
        => T.TryParse(value, provider: null, out T? parsed)
            ? parsed
            : throw new JsonException("Encrypted number is invalid.");

    public static bool ParseBoolean(Span<byte> value)
        => Ascii.EqualsIgnoreCase(value, "true"u8) || value.SequenceEqual("1"u8) ||
           (Ascii.EqualsIgnoreCase(value, "false"u8) || value.SequenceEqual("0"u8)
               ? false
               : throw new JsonException("Encrypted Boolean is invalid."));

    public static byte[] ParseBase64Url(Span<byte> value) => Base64Url.DecodeFromUtf8(value);

    public static byte[] ParseGuid(Span<byte> value)
        => Guid.TryParse(value, out Guid guid)
            ? guid.ToByteArray(bigEndian: true)
            : throw new JsonException("Encrypted GUID is invalid.");
}
