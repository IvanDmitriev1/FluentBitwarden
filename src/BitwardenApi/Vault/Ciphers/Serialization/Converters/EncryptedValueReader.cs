using System.Buffers;
using System.Security.Cryptography;
using BitwardenApi.Cryptography.Encryption;

namespace BitwardenApi.Vault.Ciphers.Serialization.Converters;

internal static class EncryptedValueReader
{
    private const int MaxStackByteCount = 256;

    internal delegate T DecryptedValueParser<T>(scoped Span<byte> value);

    internal static T Parse<T>(EncString value, ReadOnlySpan<byte> key, DecryptedValueParser<T> parser)
    {
        int length = value.MaxPlaintextByteCount;
        if (length <= MaxStackByteCount)
        {
            Span<byte> scratch = stackalloc byte[length];
            return DecodeTo(value, key, scratch, parser);
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            return DecodeTo(value, key, rented.AsSpan(0, length), parser);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(rented);
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    internal static T DecodeTo<T>(
        EncString value,
        scoped ReadOnlySpan<byte> key,
        scoped Span<byte> scratch,
        DecryptedValueParser<T> parser)
    {
        try
        {
            int written = value.DecodeTo(key, scratch);
            return parser(scratch[..written]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(scratch);
        }
    }
}
