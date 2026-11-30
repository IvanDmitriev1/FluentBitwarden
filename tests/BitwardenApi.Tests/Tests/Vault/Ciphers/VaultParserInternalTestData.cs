using System.Buffers;
using BitwardenApi.Vault.Ciphers.Serialization.Converters;
using BitwardenApi.Vault.Ciphers.Responses;

namespace BitwardenApi.Tests.Tests.Vault.Ciphers;

internal static partial class VaultParserTestData
{
    internal static Cipher ParseCipher(ref readonly CipherResponse dto, ReadOnlySpan<byte> payload, SymmetricCryptoKey key)
        => new CipherDataReader().Read(in dto, payload, key);

    internal static long MeasureAllocatedBytes(CipherDataReader parser, in CipherResponse dto, byte[] payload, SymmetricCryptoKey key)
    {
        for (int i = 0; i < 32; i++) _ = parser.Read(in dto, payload, key);
        const int iterations = 100;
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < iterations; i++) _ = parser.Read(in dto, payload, key);
        return (GC.GetAllocatedBytesForCurrentThread() - start) / iterations;
    }

    internal static T DecodeEncryptedValueInPlace<T>(EncString value, ReadOnlySpan<byte> key, Span<byte> scratch, EncryptedValueReader.DecryptedValueParser<T> parser)
        => EncryptedValueReader.DecodeTo(value, key, scratch, parser);

    internal static byte[] CreateDirtyScratch(int length) => Enumerable.Repeat((byte)0xA5, length).ToArray();
    internal static void AssertScratchCleared(byte[] scratch) => Assert.All(scratch, static value => Assert.Equal((byte)0, value));

}
