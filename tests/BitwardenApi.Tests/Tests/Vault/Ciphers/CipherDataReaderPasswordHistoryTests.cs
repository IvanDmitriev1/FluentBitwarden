using System.Security.Cryptography;

using static BitwardenApi.Tests.Tests.Vault.Ciphers.VaultParserTestData;

namespace BitwardenApi.Tests.Tests.Vault.Ciphers;

public sealed partial class CipherDataReaderTests
{
    [Fact]
    public void Parses_password_history_in_wire_order_using_base_or_protected_key()
    {
        byte[] baseBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        byte[] cipherBytes = Enumerable.Range(65, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(baseBytes);
        DateTimeOffset later = DateTimeOffset.Parse("2026-10-02T03:04:05+05:30");
        DateTimeOffset earlier = DateTimeOffset.Parse("2026-09-01T01:02:03-04:00");
        const string hiddenLabel = "密码 🔐 • hidden field";

        foreach (bool protectedKey in new[] { false, true })
        {
            byte[] dataKey = protectedKey ? cipherBytes : baseBytes;
            byte[] payload = WritePayload(dataKey, (writer, key) =>
            {
                writer.WriteStartObject();
                writer.WritePropertyName("passwordHistory");
                writer.WriteStartArray();
                WriteHistoryEntry(writer, key, hiddenLabel, later.ToString("O"));
                WriteHistoryEntry(writer, key, "older password", earlier.ToString("O"));
                writer.WriteEndArray();
                writer.WriteEndObject();
            });
            var dto = CreateDto(CipherType.Login, payload) with { ProtectedCipherKey = protectedKey ? EncString.Encrypt(cipherBytes, baseBytes) : EncString.Empty };

            var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));
            Assert.Equal(new[] { new PasswordHistoryEntry { Password = hiddenLabel, LastUsedDate = later }, new PasswordHistoryEntry { Password = "older password", LastUsedDate = earlier } }, parsed.PasswordHistory);
            Assert.Equal(later.Offset, parsed.PasswordHistory[0].LastUsedDate.Offset);
            Assert.Equal(earlier.Offset, parsed.PasswordHistory[1].LastUsedDate.Offset);
        }
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("null")]
    [InlineData("empty")]
    public void Missing_null_and_empty_history_produce_empty_array(string variant)
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var key = new TestKey(keyBytes);
        byte[] payload = variant switch
        {
            "missing" => "{}"u8.ToArray(),
            "null" => "{\"passwordHistory\":null}"u8.ToArray(),
            _ => "{\"passwordHistory\":[]}"u8.ToArray()
        };

        foreach (CipherType type in Enum.GetValues<CipherType>())
        {
            var dto = CreateDto(type, payload);
            Assert.Empty(ParseCipher(in dto, payload, key).PasswordHistory);
        }
    }

    [Theory]
    [InlineData(CipherType.Login)]
    [InlineData(CipherType.SecureNote)]
    [InlineData(CipherType.Card)]
    [InlineData(CipherType.Identity)]
    [InlineData(CipherType.SshKey)]
    public void Blank_cipher_starts_with_empty_password_history(CipherType type)
        => Assert.Empty(Cipher.CreateBlankCipher(type).PasswordHistory);

    [Theory]
    [InlineData("missing-password")]
    [InlineData("null-password")]
    [InlineData("numeric-password")]
    [InlineData("missing-date")]
    [InlineData("null-date")]
    [InlineData("invalid-date")]
    [InlineData("wrong-date-type")]
    [InlineData("null-entry")]
    [InlineData("non-object-entry")]
    public void Rejects_invalid_password_history_entry(string scenario)
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var key = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, (writer, bytes) =>
        {
            writer.WriteStartObject(); writer.WritePropertyName("passwordHistory"); writer.WriteStartArray();
            switch (scenario)
            {
                case "null-entry": writer.WriteNullValue(); break;
                case "non-object-entry": writer.WriteStringValue("entry"); break;
                default:
                    writer.WriteStartObject();
                    if (scenario == "null-password") writer.WriteNull("password");
                    else if (scenario == "numeric-password") writer.WriteNumber("password", 42);
                    else if (scenario != "missing-password") WriteEncrypted(writer, "password", "valid encrypted password", bytes);
                    if (scenario != "missing-date")
                    {
                        if (scenario == "null-date") writer.WriteNull("lastUsedDate");
                        else if (scenario == "wrong-date-type") writer.WriteNumber("lastUsedDate", 42);
                        else writer.WriteString("lastUsedDate", scenario == "invalid-date" ? "not-a-date" : "2026-01-01T00:00:00Z");
                    }
                    writer.WriteEndObject();
                    break;
            }
            writer.WriteEndArray(); writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);
        Assert.Throws<JsonException>(() => ParseCipher(in dto, payload, key));
    }

    [Fact]
    public void Rejects_malformed_encrypted_history_password()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var key = new TestKey(keyBytes);
        byte[] payload = "{\"passwordHistory\":[{\"password\":\"1.x.y\",\"lastUsedDate\":\"2026-01-01T00:00:00Z\"}]}"u8.ToArray();
        var dto = CreateDto(CipherType.Login, payload);
        Assert.Throws<FormatException>(() => ParseCipher(in dto, payload, key));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("\"history\"")]
    public void Rejects_non_array_password_history(string history)
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var key = new TestKey(keyBytes);
        byte[] payload = System.Text.Encoding.UTF8.GetBytes($"{{\"passwordHistory\":{history}}}");
        var dto = CreateDto(CipherType.Login, payload);

        Assert.Throws<JsonException>(() => ParseCipher(in dto, payload, key));
    }

    [Fact]
    public void Parses_single_password_history_entry_on_non_login_cipher()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var key = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, (writer, bytes) =>
        {
            writer.WriteStartObject(); writer.WritePropertyName("passwordHistory"); writer.WriteStartArray();
            WriteHistoryEntry(writer, bytes, "note history", "2026-01-01T00:00:00Z");
            writer.WriteEndArray(); writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.SecureNote, payload);
        var parsed = Assert.IsType<SecureNoteCipher>(ParseCipher(in dto, payload, key));
        var entry = Assert.Single(parsed.PasswordHistory);
        Assert.Equal("note history", entry.Password);
        Assert.Equal(DateTimeOffset.Parse("2026-01-01T00:00:00Z"), entry.LastUsedDate);
    }

    [Fact]
    public void Does_not_truncate_password_history_and_reader_recovers_after_history_decryption_failure()
    {
        byte[] firstBaseBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        byte[] secondBaseBytes = Enumerable.Range(65, 64).Select(static value => (byte)value).ToArray();
        using var firstBase = new TestKey(firstBaseBytes);
        using var secondBase = new TestKey(secondBaseBytes);
        byte[] payload = WritePayload(secondBaseBytes, (writer, key) =>
        {
            writer.WriteStartObject(); writer.WritePropertyName("passwordHistory"); writer.WriteStartArray();
            for (int i = 0; i < 8; i++)
                WriteHistoryEntry(writer, key, $"entry {i}", $"2026-09-{i + 1:00}T00:00:00Z");
            writer.WriteEndArray(); writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);
        var reader = new BitwardenApi.Vault.Ciphers.Serialization.Converters.CipherDataReader();

        Assert.Throws<CryptographicException>(() => reader.Read(in dto, payload, firstBase));
        var parsed = Assert.IsType<LoginCipher>(reader.Read(in dto, payload, secondBase));
        Assert.Equal(8, parsed.PasswordHistory.Length);
        Assert.Equal("entry 0", parsed.PasswordHistory[0].Password);
        Assert.Equal("entry 7", parsed.PasswordHistory[7].Password);
    }
    private static void WriteHistoryEntry(System.Text.Json.Utf8JsonWriter writer, byte[] key, string password, string lastUsedDate)
    {
        writer.WriteStartObject();
        WriteEncrypted(writer, "password", password, key);
        writer.WriteString("lastUsedDate", lastUsedDate);
        writer.WriteEndObject();
    }
}




