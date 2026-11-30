using System.Text.Json.Serialization;

using BitwardenApi.Vault.Ciphers.Models;

namespace BitwardenApi.Vault.Ciphers.Serialization;

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    GenerationMode = JsonSourceGenerationMode.Metadata,
    RespectNullableAnnotations = true,
    PropertyNameCaseInsensitive = true,
    NumberHandling = JsonNumberHandling.Strict,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(LoginCipherDataPayload))]
[JsonSerializable(typeof(SecureNoteCipherDataPayload))]
[JsonSerializable(typeof(CardCipherDataPayload))]
[JsonSerializable(typeof(IdentityCipherDataPayload))]
[JsonSerializable(typeof(SshKeyCipherDataPayload))]
[JsonSerializable(typeof(EncryptedCipherField))]
[JsonSerializable(typeof(List<EncryptedCipherField>))]
[JsonSerializable(typeof(DateTimeOffset?))]
[JsonSerializable(typeof(bool?))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(EncryptedPasswordHistory))]
[JsonSerializable(typeof(EncryptedLoginUri))]
[JsonSerializable(typeof(CipherLoginUriPayload))]
[JsonSerializable(typeof(EncryptedFido2Credential))]
internal sealed partial class CipherDataPayloadJsonContext : JsonSerializerContext
{
    internal static CipherDataPayloadJsonContext View { get; } = new(CreateOptions(JsonUnmappedMemberHandling.Skip));
    internal static CipherDataPayloadJsonContext Save { get; } = new(CreateOptions(JsonUnmappedMemberHandling.Disallow));

    private static JsonSerializerOptions CreateOptions(JsonUnmappedMemberHandling unmappedMemberHandling) => new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.Strict,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = unmappedMemberHandling
    };
}
