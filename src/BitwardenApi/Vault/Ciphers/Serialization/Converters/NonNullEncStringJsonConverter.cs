using System.Text.Json.Serialization;
using BitwardenApi.Cryptography.Encryption;

namespace BitwardenApi.Vault.Ciphers.Serialization.Converters;

internal sealed class NonNullEncStringJsonConverter : JsonConverter<EncString>
{
    public override EncString Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
            throw new JsonException("Encrypted value cannot be null.");
        return EncString.CreateFrom(ref reader);
    }

    public override void Write(Utf8JsonWriter writer, EncString value, JsonSerializerOptions options)
        => throw new NotSupportedException();
}
