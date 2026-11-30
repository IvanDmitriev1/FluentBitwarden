using BitwardenApi.Cryptography.Encryption;
using BitwardenApi.Vault.Ciphers.Models;

namespace BitwardenApi.Vault.Ciphers.Serialization.Converters;

internal static class Fido2CredentialReader
{
    internal static Fido2Credential? ReadFirst(List<EncryptedFido2Credential>? credentials, ReadOnlySpan<byte> key)
    {
        if (credentials is not { Count: > 0})
            return null;

        var credential = credentials[0];
        ValidateCredential(credential);
        Fido2Credential parsed = MapCredential(credential, key);
        return parsed;
    }

    private static Fido2Credential MapCredential(EncryptedFido2Credential data, ReadOnlySpan<byte> key)
    {
        var credentialId = EncryptedValueReader.Parse(data.CredentialId, key, VaultPayloadValueParsers.ParseGuid);
        var keyType = EncryptedValueReader.Parse(data.KeyType, key, static value => Fido2CredentialEnumExtensions.ParseKeyType(value));
        var keyAlgorithm = EncryptedValueReader.Parse(data.KeyAlgorithm, key, static value => Fido2CredentialEnumExtensions.ParseKeyAlgorithm(value));
        var keyCurve = EncryptedValueReader.Parse(data.KeyCurve, key, static value => Fido2CredentialEnumExtensions.ParseKeyCurve(value));
        var keyValue = EncryptedValueReader.Parse(data.KeyValue, key, VaultPayloadValueParsers.ParseBase64Url);
        var userHandle = EncryptedValueReader.Parse(data.UserHandle, key, VaultPayloadValueParsers.ParseBase64Url);
        uint counter = EncryptedValueReader.Parse(data.Counter, key, VaultPayloadValueParsers.ParseNumber<uint>);
        bool discoverable = EncryptedValueReader.Parse(data.Discoverable, key, VaultPayloadValueParsers.ParseBoolean);

        return new Fido2Credential
        {
            CredentialId = credentialId,
            KeyType = keyType,
            KeyAlgorithm = keyAlgorithm,
            KeyCurve = keyCurve,
            KeyValue = keyValue,
            RpId = Decode(data.RpId, key),
            RpName = Decode(data.RpName, key),
            UserHandle = userHandle,
            UserName = Decode(data.UserName, key),
            UserDisplayName = Decode(data.UserDisplayName, key),
            Counter = counter,
            Discoverable = discoverable,
            CreationDate = data.CreationDate
        };
    }

    private static string Decode(EncString value, ReadOnlySpan<byte> key)
        => EncryptedValueReader.Parse(value, key, VaultPayloadValueParsers.ParseString);

    private static void ValidateCredential(EncryptedFido2Credential value)
    {
        if (value.CredentialId.IsEmpty || value.KeyType.IsEmpty || value.KeyAlgorithm.IsEmpty || value.KeyCurve.IsEmpty ||
            value.KeyValue.IsEmpty || value.RpId.IsEmpty || value.RpName.IsEmpty || value.UserHandle.IsEmpty ||
            value.UserName.IsEmpty || value.UserDisplayName.IsEmpty || value.Counter.IsEmpty || value.Discoverable.IsEmpty)
        {
            throw new JsonException("FIDO2 credential is missing a required encrypted value.");
        }
    }
}
