
using BitwardenApi.Cryptography.Encryption;
using BitwardenApi.Cryptography.Keys;
using BitwardenApi.Primitives;
using BitwardenApi.Vault.Attachments.Models;
using BitwardenApi.Vault.Attachments.Responses;
using BitwardenApi.Vault.Ciphers.Models;
using BitwardenApi.Vault.Ciphers.Responses;

namespace BitwardenApi.Vault.Ciphers.Serialization.Converters;

public sealed class CipherDataReader
{
    public Cipher Read(in CipherResponse response, ReadOnlySpan<byte> payload, SymmetricCryptoKey baseKey)
    {
        using CipherKey key = CipherKey.Create(response.ProtectedCipherKey, baseKey);
        Cipher cipher = response.VaultCipherType switch
        {
            CipherType.Login => Map(Read(payload, CipherDataPayloadJsonContext.View.LoginCipherDataPayload), key),
            CipherType.SecureNote => Map(Read(payload, CipherDataPayloadJsonContext.View.SecureNoteCipherDataPayload), key),
            CipherType.Card => Map(Read(payload, CipherDataPayloadJsonContext.View.CardCipherDataPayload), key),
            CipherType.Identity => Map(Read(payload, CipherDataPayloadJsonContext.View.IdentityCipherDataPayload), key),
            CipherType.SshKey => Map(Read(payload, CipherDataPayloadJsonContext.View.SshKeyCipherDataPayload), key),
            _ => throw new NotSupportedException($"Cipher type {response.VaultCipherType} cannot be read.")
        };

        cipher.Id = response.Id;
        cipher.FolderId = response.FolderId;
        cipher.OrganizationId = response.OrganizationId;
        cipher.Favorite = response.Favorite;
        cipher.Reprompt = response.Reprompt;
        cipher.RevisionDate = response.RevisionDate;
        cipher.CreationDate = response.CreationDate;
        cipher.DeletedDate = response.DeletedDate;
        cipher.Attachments = ParseAttachments(response.Id, response.Attachments, key);
        return cipher;
    }

    private static T Read<T>(ReadOnlySpan<byte> payload, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo)
        => JsonSerializer.Deserialize(payload, typeInfo) ?? throw new JsonException("Vault payload cannot be null.");

    private static LoginCipher Map(LoginCipherDataPayload data, scoped in CipherKey key)
    {
        var cipher = new LoginCipher
        {
            Id = CipherId.Empty, Favorite = false, Reprompt = false, RevisionDate = default, CreationDate = default, DeletedDate = null,
            Name = Decode(data.Name, key.Key),
            Notes = data.Notes.IsEmpty ? null : Decode(data.Notes, key.Key),
            Username = Optional(data.Username, key.Key),
            Password = Optional(data.Password, key.Key),
            Totp = data.Totp.IsEmpty ? null : EncryptedValueReader.Parse<TotpValue?>(data.Totp, key.Key, VaultPayloadValueParsers.ParseTotp),
            Uris = [],
            PasswordHistory = MapHistory(data.PasswordHistory, key.Key)
        };

        foreach (CipherLoginUriPayload? item in data.Uris)
        {
            if (item is null)
                throw new JsonException("URI item cannot be null.");
            var match = item.Match is null ? LoginUri.MatchType.Domain : ParseMatch(item.Match.Value);
            if (item.Uri.IsEmpty)
                continue;
            string value = Decode(item.Uri, key.Key);
            if (string.IsNullOrWhiteSpace(value))
                continue;
            cipher.Uris.Add(new LoginUri { Value = value, Match = match });
        }

        cipher.Fido2Credential = Fido2CredentialReader.ReadFirst(data.Fido2Credentials, key.Key);

        return cipher;
    }

    private static SecureNoteCipher Map(SecureNoteCipherDataPayload data, scoped in CipherKey key)
        => new()
        {
            Id = CipherId.Empty, Favorite = false, Reprompt = false, RevisionDate = default, CreationDate = default, DeletedDate = null,
            Name = Decode(data.Name, key.Key), Notes = data.Notes.IsEmpty ? null : Decode(data.Notes, key.Key),
            PasswordHistory = MapHistory(data.PasswordHistory, key.Key)
        };

    private static CardCipher Map(CardCipherDataPayload data, scoped in CipherKey key)
        => new()
        {
            Id = CipherId.Empty, Favorite = false, Reprompt = false, RevisionDate = default, CreationDate = default, DeletedDate = null,
            Name = Decode(data.Name, key.Key), Notes = data.Notes.IsEmpty ? null : Decode(data.Notes, key.Key),
            CardholderName = Optional(data.CardholderName, key.Key), Brand = Optional(data.Brand, key.Key),
            Number = Optional(data.Number, key.Key), ExpMonth = Optional(data.ExpMonth, key.Key),
            ExpYear = Optional(data.ExpYear, key.Key), Code = Optional(data.Code, key.Key),
            PasswordHistory = MapHistory(data.PasswordHistory, key.Key)
        };

    private static IdentityCipher Map(IdentityCipherDataPayload data, scoped in CipherKey key)
        => new()
        {
            Id = CipherId.Empty, Favorite = false, Reprompt = false, RevisionDate = default, CreationDate = default, DeletedDate = null,
            Name = Decode(data.Name, key.Key), Notes = data.Notes.IsEmpty ? null : Decode(data.Notes, key.Key),
            Title = Optional(data.Title, key.Key), FirstName = Optional(data.FirstName, key.Key),
            MiddleName = Optional(data.MiddleName, key.Key), LastName = Optional(data.LastName, key.Key),
            Address1 = Optional(data.Address1, key.Key), Address2 = Optional(data.Address2, key.Key),
            Address3 = Optional(data.Address3, key.Key), City = Optional(data.City, key.Key),
            State = Optional(data.State, key.Key), PostalCode = Optional(data.PostalCode, key.Key),
            Country = Optional(data.Country, key.Key), Company = Optional(data.Company, key.Key),
            Email = Optional(data.Email, key.Key), Phone = Optional(data.Phone, key.Key),
            Ssn = Optional(data.SSN, key.Key), Username = Optional(data.Username, key.Key),
            PassportNumber = Optional(data.PassportNumber, key.Key), LicenseNumber = Optional(data.LicenseNumber, key.Key),
            PasswordHistory = MapHistory(data.PasswordHistory, key.Key)
        };

    private static SshKeyCipher Map(SshKeyCipherDataPayload data, scoped in CipherKey key)
        => new()
        {
            Id = CipherId.Empty, Favorite = false, Reprompt = false, RevisionDate = default, CreationDate = default, DeletedDate = null,
            Name = Decode(data.Name, key.Key), Notes = data.Notes.IsEmpty ? null : Decode(data.Notes, key.Key),
            PrivateKey = Optional(data.PrivateKey, key.Key) ?? string.Empty,
            PublicKey = data.PublicKey.IsEmpty ? OpenSshPublicKey.Empty : EncryptedValueReader.Parse<OpenSshPublicKey>(data.PublicKey, key.Key, VaultPayloadValueParsers.ParseSshPublicKey),
            KeyFingerprint = Optional(data.KeyFingerprint, key.Key) ?? string.Empty,
            PasswordHistory = MapHistory(data.PasswordHistory, key.Key)
        };

    private static PasswordHistoryEntry[] MapHistory(List<EncryptedPasswordHistory>? history, ReadOnlySpan<byte> key)
    {
        if (history is not { Count: > 0 })
        {
            return [];
        }
        var result = new PasswordHistoryEntry[history.Count];
        for (int i = 0; i < result.Length; i++)
        {
            if (history[i] is null || history[i].Password.IsEmpty)
                throw new JsonException("Password history entry is missing its encrypted password.");
            result[i] = new PasswordHistoryEntry { Password = Decode(history[i].Password, key), LastUsedDate = history[i].LastUsedDate };
        }
        return result;
    }

    private static string? Optional(EncString value, ReadOnlySpan<byte> key) => value.IsEmpty ? null : Decode(value, key);
    private static string Decode(EncString value, ReadOnlySpan<byte> key) => value.IsEmpty ? string.Empty : EncryptedValueReader.Parse(value, key, VaultPayloadValueParsers.ParseString);

    private static LoginUri.MatchType ParseMatch(int value)
    {
        var match = (LoginUri.MatchType)value;
        return Enum.IsDefined(match) ? match : throw new JsonException("URI match must be a defined Int32 value.");
    }

    private static CipherAttachment[] ParseAttachments(CipherId id, ReadOnlySpan<AttachmentDownloadResponse> dtos, scoped in CipherKey key)
    {
        var result = new CipherAttachment[dtos.Length];
        for (int i = 0; i < result.Length; i++)
        {
            ref readonly var dto = ref dtos[i];
            result[i] = new CipherAttachment { Id = dto.Id, CipherId = id, FileName = dto.EncryptedFileName.Decode(key), Size = dto.Size };
        }
        return result;
    }
}
