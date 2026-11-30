using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace BitwardenApi.Vault.Ciphers.Serialization.Converters;

internal sealed class SaveOnlyJsonConverter<T> : JsonConverter<T>
{
    public override bool HandleNull => true;

    public override T? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (options.UnmappedMemberHandling == JsonUnmappedMemberHandling.Skip)
        {
            reader.Skip();
            return default;
        }

        return JsonSerializer.Deserialize(ref reader, (JsonTypeInfo<T>)options.GetTypeInfo(typeof(T)));
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => throw new NotSupportedException();
}
