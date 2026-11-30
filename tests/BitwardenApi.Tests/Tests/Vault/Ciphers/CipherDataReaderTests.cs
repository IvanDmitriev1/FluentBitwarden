using System.Buffers;
using System.Security.Cryptography;
using BitwardenApi.Vault.Ciphers.Responses;
using BitwardenApi.Vault.Collections.Models;
using BitwardenApi.Vault.Collections.Responses;
using BitwardenApi.Vault.Attachments.Models;
using static BitwardenApi.Tests.Tests.Vault.Ciphers.VaultParserTestData;

namespace BitwardenApi.Tests.Tests.Vault.Ciphers;

public sealed partial class CipherDataReaderTests
{
    private readonly ITestOutputHelper _output;

    public CipherDataReaderTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Parses_encrypted_login_fields_using_the_base_key()
    {
        byte[] keyBytes = Enumerable.Range(0, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = CreateLoginPayload(keyBytes);
        DateTimeOffset revisionDate = DateTimeOffset.Parse("2026-09-30T12:00:00Z");
        DateTimeOffset creationDate = DateTimeOffset.Parse("2026-09-29T12:00:00Z");
        var dto = new CipherResponse
        {
            Id = CipherId.Parse("synthetic-cipher"),
            OrganizationId = OrganizationId.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            FolderId = FolderId.Parse("synthetic-folder"),
            VaultCipherType = CipherType.Login,
            RevisionDate = revisionDate,
            CreationDate = creationDate,
            Favorite = true,
            Reprompt = false,
            Edit = true,
            ViewPassword = false,
            Data = payload
        };

        var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));

        Assert.Equal("Synthetic item", parsed.Name);
        Assert.Equal("synthetic-user", parsed.Username);
        Assert.Equal("synthetic-password", parsed.Password);
        Assert.Equal(dto.Id, parsed.Id);
        Assert.Equal(dto.FolderId, parsed.FolderId);
        Assert.Equal(dto.OrganizationId, parsed.OrganizationId);
        Assert.Equal(dto.Favorite, parsed.Favorite);
        Assert.Equal(dto.Reprompt, parsed.Reprompt);
        Assert.Equal(revisionDate, parsed.RevisionDate);
        Assert.Equal(creationDate, parsed.CreationDate);
    }

    [Fact]
    public void Payload_fields_do_not_override_database_metadata()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "Name", "Synthetic item", key);
            WriteEncrypted(writer, "Username", "synthetic-user", key);
            WriteEncrypted(writer, "Password", "synthetic-password", key);
            writer.WriteString("Id", "json-override");
            writer.WriteBoolean("favorite", false);
            writer.WriteString("creationDate", "1900-01-01T00:00:00Z");
            writer.WriteString("deletedDate", "1900-01-01T00:00:00Z");
            writer.WriteString("folderId", "json-folder-override");
            writer.WriteString("type", "secureNote");
            writer.WriteStartObject("attachments");
            writer.WriteString("size", "not a file size");
            writer.WriteEndObject();
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(
            ParseCipher(in dto, payload, baseKey));

        Assert.Equal("Synthetic item", parsed.Name);
        Assert.Equal("synthetic-user", parsed.Username);
        Assert.Equal("synthetic-password", parsed.Password);
        Assert.Equal(dto.Id, parsed.Id);
        Assert.True(parsed.Favorite);
        Assert.Equal(dto.CreationDate, parsed.CreationDate);
    }

    [Fact]
    public void Missing_login_fields_keep_their_existing_defaults()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = "{}"u8.ToArray();
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(
            ParseCipher(in dto, payload, baseKey));

        Assert.Equal(string.Empty, parsed.Name);
        Assert.Null(parsed.Username);
        Assert.Null(parsed.Password);
    }

    [Fact]
    public void View_ignores_malformed_save_only_payload_properties()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] loginPayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "name", "Visible login", key);
            writer.WriteNumber("fields", 7);
            writer.WriteNumber("uri", 7);
            writer.WriteString("passwordRevisionDate", "invalid date");
            writer.WriteString("autofillOnPageLoad", "invalid boolean");
            writer.WriteEndObject();
        });
        var loginDto = CreateDto(CipherType.Login, loginPayload);

        LoginCipher login = Assert.IsType<LoginCipher>(ParseCipher(in loginDto, loginPayload, baseKey));

        Assert.Equal("Visible login", login.Name);

        byte[] notePayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "name", "Visible note", key);
            writer.WriteString("type", "invalid type");
            writer.WriteEndObject();
        });
        var noteDto = CreateDto(CipherType.SecureNote, notePayload);

        SecureNoteCipher note = Assert.IsType<SecureNoteCipher>(ParseCipher(in noteDto, notePayload, baseKey));

        Assert.Equal("Visible note", note.Name);
    }

    [Fact]
    public void Parses_collection_name_and_access_flags_with_the_supplied_key()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var key = new TestKey(keyBytes);
        var dto = new CollectionResponse
        {
            Id = CollectionId.Parse("synthetic-collection"),
            OrganizationId = OrganizationId.Empty,
            ReadOnly = true,
            Manage = false,
            HidePasswords = true,
            Type = 2,
            EncryptedName = EncString.Encrypt("Synthetic collection", keyBytes)
        };

        Collection parsed = BitwardenApi.Vault.Serialization.VaultMetadataReader
            .ReadCollection(in dto, key);

        Assert.Equal(dto.Id, parsed.Id);
        Assert.Equal("Synthetic collection", parsed.Name);
        Assert.True(parsed.HidePasswords);
        Assert.True(parsed.ReadOnly);
        Assert.False(parsed.Manage);
    }

    [Fact]
    public void Explicit_null_login_credentials_are_rejected()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        foreach (string requiredProperty in new[] { "username", "password" })
        {
            byte[] payload = WritePayload(keyBytes, (writer, key) =>
            {
                writer.WriteStartObject();
                WriteEncrypted(writer, "name", "Synthetic item", key);
                writer.WriteNull(requiredProperty);
                writer.WriteEndObject();
            });
            var dto = CreateDto(CipherType.Login, payload);

            Assert.Throws<JsonException>(() => ParseCipher(in dto, payload, baseKey));
        }
    }

    [Fact]
    public void Optional_notes_card_and_identity_values_accept_explicit_null()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] notePayload = "{\"notes\":null}"u8.ToArray();
        byte[] cardPayload = "{\"cardholderName\":null,\"number\":null}"u8.ToArray();
        byte[] identityPayload = "{\"firstName\":null,\"phone\":null}"u8.ToArray();
        var noteDto = CreateDto(CipherType.SecureNote, notePayload);
        var cardDto = CreateDto(CipherType.Card, cardPayload);
        var identityDto = CreateDto(CipherType.Identity, identityPayload);

        var note = Assert.IsType<SecureNoteCipher>(ParseCipher(in noteDto, notePayload, baseKey));
        var card = Assert.IsType<CardCipher>(ParseCipher(in cardDto, cardPayload, baseKey));
        var identity = Assert.IsType<IdentityCipher>(ParseCipher(in identityDto, identityPayload, baseKey));

        Assert.Null(note.Notes);
        Assert.Null(card.CardholderName);
        Assert.Null(card.Number);
        Assert.Null(identity.FirstName);
        Assert.Null(identity.Phone);
    }

    [Fact]
    public void Null_and_invalid_totp_values_keep_existing_null_fallback()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] nullPayload = "{\"totp\":null}"u8.ToArray();
        byte[] invalidPayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "totp", "%%%not-base32%%%", key);
            writer.WriteEndObject();
        });

        foreach (byte[] payload in new[] { nullPayload, invalidPayload })
        {
            var dto = CreateDto(CipherType.Login, payload);
            var login = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));
            Assert.Null(login.Totp);
        }
    }

    [Fact]
    public void Records_warmed_allocations_for_small_login_and_long_secure_note()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        long setupStart = GC.GetAllocatedBytesForCurrentThread();
        var parser = new BitwardenApi.Vault.Ciphers.Serialization.Converters.CipherDataReader();
        long setupBytes = GC.GetAllocatedBytesForCurrentThread() - setupStart;

        byte[] loginPayload = CreateLoginPayload(keyBytes);
        var loginDto = CreateDto(CipherType.Login, loginPayload);
        long loginBytes = MeasureAllocatedBytes(parser, in loginDto, loginPayload, baseKey);

        byte[] complexPayload = CreateLoginPayloadWithUriAndFido2(keyBytes);
        var complexDto = CreateDto(CipherType.Login, complexPayload);
        long complexBytes = MeasureAllocatedBytes(parser, in complexDto, complexPayload, baseKey);

        byte[] notePayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "name", "Long synthetic note", key);
            WriteEncrypted(writer, "notes", new string('x', 4096), key);
            writer.WriteEndObject();
        });
        var noteDto = CreateDto(CipherType.SecureNote, notePayload);
        long noteBytes = MeasureAllocatedBytes(parser, in noteDto, notePayload, baseKey);

        _output.WriteLine($"Parser instance setup allocation (source-generated resolver already initialized): {setupBytes} B.");
        _output.WriteLine($"Warmed parser allocation per parse: small login={loginBytes} B; login with URI/FIDO2={complexBytes} B; long secure note={noteBytes} B.");
        Assert.True(loginBytes > 0);
        Assert.True(complexBytes > 0);
        Assert.True(noteBytes > 0);
    }

    [Fact]
    public void Accepts_camel_case_and_pascal_case_properties()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "Name", "Pascal item", key);
            WriteEncrypted(writer, "Username", "Pascal user", key);
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(
            ParseCipher(in dto, payload, baseKey));

        Assert.Equal("Pascal item", parsed.Name);
        Assert.Equal("Pascal user", parsed.Username);
    }

    [Fact]
    public void Preserves_totp_parsing_and_parses_ssh_public_keys()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] loginPayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "name", "TOTP item", key);
            WriteEncrypted(writer, "totp", "JBSWY3DPEHPK3PXP", key);
            writer.WriteEndObject();
        });
        var loginDto = CreateDto(CipherType.Login, loginPayload);
        var login = Assert.IsType<LoginCipher>(
            ParseCipher(in loginDto, loginPayload, baseKey));

        byte[] sshPayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "name", "SSH item", key);
            WriteEncrypted(writer, "publicKey", "ssh-ed25519 AQID", key);
            writer.WriteEndObject();
        });
        var sshDto = CreateDto(CipherType.SshKey, sshPayload);
        var ssh = Assert.IsType<SshKeyCipher>(
            ParseCipher(in sshDto, sshPayload, baseKey));

        Assert.NotNull(login.Totp);
        Assert.Equal("ssh-ed25519 AQID", ssh.PublicKey.RawKey);
        Assert.Equal(new byte[] { 1, 2, 3 }, ssh.PublicKey.KeyBlob);
    }

    [Fact]
    public void Parses_each_cipher_type_with_database_metadata_and_attachments()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        CipherResponse[] cases =
        [
            CreateDto(CipherType.Login, CreateLoginPayload(keyBytes)),
            CreateDto(CipherType.SecureNote, WritePayload(keyBytes, static (writer, key) =>
            {
                writer.WriteStartObject();
                WriteEncrypted(writer, "name", "note", key);
                WriteEncrypted(writer, "notes", "note body", key);
                writer.WriteEndObject();
            })),
            CreateDto(CipherType.Card, WritePayload(keyBytes, static (writer, key) =>
            {
                writer.WriteStartObject();
                WriteEncrypted(writer, "name", "card", key);
                WriteEncrypted(writer, "cardholderName", "holder", key);
                WriteEncrypted(writer, "brand", "brand", key);
                WriteEncrypted(writer, "number", "number", key);
                WriteEncrypted(writer, "expMonth", "month", key);
                WriteEncrypted(writer, "expYear", "year", key);
                WriteEncrypted(writer, "code", "code", key);
                writer.WriteEndObject();
            })),
            CreateDto(CipherType.Identity, WritePayload(keyBytes, static (writer, key) =>
            {
                writer.WriteStartObject();
                WriteEncrypted(writer, "name", "identity", key);
                WriteEncrypted(writer, "title", "title", key);
                WriteEncrypted(writer, "firstName", "first", key);
                WriteEncrypted(writer, "middleName", "middle", key);
                WriteEncrypted(writer, "lastName", "last", key);
                WriteEncrypted(writer, "address1", "address1", key);
                WriteEncrypted(writer, "address2", "address2", key);
                WriteEncrypted(writer, "address3", "address3", key);
                WriteEncrypted(writer, "city", "city", key);
                WriteEncrypted(writer, "state", "state", key);
                WriteEncrypted(writer, "postalCode", "postal", key);
                WriteEncrypted(writer, "country", "country", key);
                WriteEncrypted(writer, "company", "company", key);
                WriteEncrypted(writer, "email", "email", key);
                WriteEncrypted(writer, "phone", "phone", key);
                WriteEncrypted(writer, "ssn", "ssn", key);
                WriteEncrypted(writer, "username", "username", key);
                WriteEncrypted(writer, "passportNumber", "passport", key);
                WriteEncrypted(writer, "licenseNumber", "license", key);
                writer.WriteEndObject();
            })),
            CreateDto(CipherType.SshKey, WritePayload(keyBytes, static (writer, key) =>
            {
                writer.WriteStartObject();
                WriteEncrypted(writer, "name", "ssh", key);
                WriteEncrypted(writer, "privateKey", "private", key);
                WriteEncrypted(writer, "publicKey", "legacy public key", key);
                WriteEncrypted(writer, "keyFingerprint", "fingerprint", key);
                writer.WriteEndObject();
            }))
        ];

        DateTimeOffset deletedDate = DateTimeOffset.Parse("2026-09-28T12:00:00Z");
        for (int i = 0; i < cases.Length; i++)
        {
            cases[i] = cases[i] with
            {
                DeletedDate = deletedDate,
                Attachments = [CreateAttachment($"synthetic-attachment-{i}", $"file-{i}.txt", 12 + i, keyBytes)]
            };
        }

        var parsed = cases.Select(dto =>
            ParseCipher(in dto, dto.Data, baseKey)).ToArray();

        Assert.IsType<LoginCipher>(parsed[0]);
        Assert.Equal("note body", Assert.IsType<SecureNoteCipher>(parsed[1]).Notes);
        var card = Assert.IsType<CardCipher>(parsed[2]);
        Assert.Equal(("holder", "brand", "number", "month", "year", "code"),
            (card.CardholderName, card.Brand, card.Number, card.ExpMonth, card.ExpYear, card.Code));
        var identity = Assert.IsType<IdentityCipher>(parsed[3]);
        Assert.Equal(("title", "first", "middle", "last", "address1", "address2", "address3", "city", "state", "postal", "country", "company", "email", "phone", "ssn", "username", "passport", "license"),
            (identity.Title, identity.FirstName, identity.MiddleName, identity.LastName, identity.Address1, identity.Address2, identity.Address3, identity.City, identity.State, identity.PostalCode, identity.Country, identity.Company, identity.Email, identity.Phone, identity.Ssn, identity.Username, identity.PassportNumber, identity.LicenseNumber));
        var ssh = Assert.IsType<SshKeyCipher>(parsed[4]);
        Assert.Equal(("private", "legacy public key", "fingerprint"), (ssh.PrivateKey, ssh.PublicKey.RawKey, ssh.KeyFingerprint));
        for (int i = 0; i < parsed.Length; i++)
        {
            Cipher cipher = parsed[i];
            Assert.Equal(cases[0].Id, cipher.Id);
            Assert.Equal(cases[0].FolderId, cipher.FolderId);
            Assert.Equal(cases[0].Favorite, cipher.Favorite);
            Assert.Equal(cases[0].Reprompt, cipher.Reprompt);
            Assert.Equal(cases[0].RevisionDate, cipher.RevisionDate);
            Assert.Equal(cases[0].CreationDate, cipher.CreationDate);
            Assert.Equal(deletedDate, cipher.DeletedDate);
            CipherAttachment attachment = Assert.Single(cipher.Attachments);
            Assert.Equal(cases[i].Attachments![0].Id, attachment.Id);
            Assert.Equal(cipher.Id, attachment.CipherId);
            Assert.Equal($"file-{i}.txt", attachment.FileName);
            Assert.Equal(cases[i].Attachments![0].Size, attachment.Size);
        }
    }

    [Fact]
    public void Uses_individual_cipher_key_for_payload_and_attachment_name()
    {
        byte[] baseKeyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        byte[] cipherKeyBytes = Enumerable.Range(65, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(baseKeyBytes);
        byte[] payload = CreateLoginPayload(cipherKeyBytes);
        var dto = CreateDto(CipherType.Login, payload) with
        {
            ProtectedCipherKey = EncString.Encrypt(cipherKeyBytes, baseKeyBytes),
            Attachments =
            [
                new()
                {
                    Id = AttachmentId.Parse("synthetic-attachment"),
                    Url = "https://example.invalid/attachment",
                    EncryptedFileName = EncString.Encrypt("synthetic.txt", cipherKeyBytes),
                    ProtectedAttachmentKey = EncString.Empty,
                    Size = BitwardenApi.Primitives.FileSize.FromBytes(12)
                }
            ]
        };

        var parsed = Assert.IsType<LoginCipher>(
            ParseCipher(in dto, payload, baseKey));

        Assert.Equal("synthetic-password", parsed.Password);
        CipherAttachment attachment = Assert.Single(parsed.Attachments);
        Assert.Equal(AttachmentId.Parse("synthetic-attachment"), attachment.Id);
        Assert.Equal(parsed.Id, attachment.CipherId);
        Assert.Equal("synthetic.txt", attachment.FileName);
        Assert.Equal(BitwardenApi.Primitives.FileSize.FromBytes(12), attachment.Size);
    }

    [Fact]
    public void Parses_uri_lists_and_projects_the_first_fido2_credential()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "name", "credential item", key);
            writer.WritePropertyName("uris");
            writer.WriteStartArray();
            writer.WriteStartObject();
            WriteEncrypted(writer, "uri", " https://example.com ", key);
            writer.WriteNumber("match", (int)LoginUri.MatchType.Exact);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345678");
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345679");
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(
            ParseCipher(in dto, payload, baseKey));

        Assert.Equal("https://example.com", Assert.Single(parsed.Uris).Value);
        Assert.Equal(LoginUri.MatchType.Exact, parsed.Uris[0].Match);
        Fido2Credential credential = parsed.Fido2Credential!;
        Assert.Equal(Guid.Parse("12345678-1234-5678-9abc-def012345678").ToByteArray(bigEndian: true), credential.CredentialId);
        Assert.Equal(Fido2CredentialKeyType.PublicKey, credential.KeyType);
        Assert.Equal(Fido2CredentialKeyAlgorithm.Ecdsa, credential.KeyAlgorithm);
        Assert.Equal(Fido2CredentialKeyCurve.P256, credential.KeyCurve);
        Assert.Equal(new byte[] { 1, 2, 3 }, credential.KeyValue);
        Assert.Equal("example.com", credential.RpId);
        Assert.Equal("Example", credential.RpName);
        Assert.Equal(new byte[] { 1, 2, 3 }, credential.UserHandle);
        Assert.Equal("user", credential.UserName);
        Assert.Equal("User", credential.UserDisplayName);
        Assert.Equal(0u, credential.Counter);
        Assert.False(credential.Discoverable);
        Assert.Equal(DateTimeOffset.Parse("2026-09-30T12:00:00Z"), credential.CreationDate);
    }

    [Fact]
    public void Rejects_malformed_later_fido2_credentials()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345678");
            writer.WriteStringValue("not an encrypted credential");
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        Assert.ThrowsAny<JsonException>(() => ParseCipher(in dto, payload, baseKey));
    }

    [Fact]
    public void Projects_first_fido2_credential_when_later_entry_has_invalid_typed_value()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345678");
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345679", invalidCounter: true);
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));
        Assert.NotNull(parsed.Fido2Credential);
        Assert.Equal(Guid.Parse("12345678-1234-5678-9abc-def012345678").ToByteArray(bigEndian: true),
            parsed.Fido2Credential.CredentialId);
        Assert.Equal(0u, parsed.Fido2Credential.Counter);
    }

    [Fact]
    public void Projects_first_fido2_credential_when_later_entry_cannot_be_decrypted()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        byte[] wrongKey = Enumerable.Range(65, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345678");
            WriteFido2Credential(writer, wrongKey, "12345678-1234-5678-9abc-def012345679");
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));
        Assert.NotNull(parsed.Fido2Credential);
        Assert.Equal(Guid.Parse("12345678-1234-5678-9abc-def012345678").ToByteArray(bigEndian: true),
            parsed.Fido2Credential.CredentialId);
        Assert.Equal(0u, parsed.Fido2Credential.Counter);
    }

    [Fact]
    public void Accepts_uppercase_uri_and_fido2_wire_names()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "NAME", "uppercase item", key);
            writer.WritePropertyName("URIS");
            writer.WriteStartArray();
            writer.WriteStartObject();
            WriteEncrypted(writer, "URI", "https://uppercase.example", key);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WritePropertyName("FIDO2CREDENTIALS");
            writer.WriteStartArray();
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345678", uppercase: true);
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));

        Assert.Equal("https://uppercase.example", Assert.Single(parsed.Uris).Value);
        Assert.Equal(LoginUri.MatchType.Domain, parsed.Uris[0].Match);
        Assert.NotNull(parsed.Fido2Credential);
    }

    [Fact]
    public void Duplicate_uri_arrays_replace_previous_values()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "name", "duplicate URI item", key);
            writer.WritePropertyName("uris");
            writer.WriteStartArray();
            WriteLoginUri(writer, key, "https://discarded.example");
            writer.WriteEndArray();
            writer.WritePropertyName("uris");
            writer.WriteStartArray();
            WriteLoginUri(writer, key, "https://retained.example");
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));

        Assert.Equal("https://retained.example", Assert.Single(parsed.Uris).Value);
    }

    [Fact]
    public void Omits_blank_uri_items_and_preserves_valid_values_order_and_match()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("uris");
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteNumber("match", (int)LoginUri.MatchType.Domain);
            writer.WriteEndObject();
            writer.WriteStartObject();
            writer.WriteNull("uri");
            writer.WriteNumber("match", (int)LoginUri.MatchType.Host);
            writer.WriteEndObject();
            writer.WriteStartObject();
            WriteEncrypted(writer, "uri", string.Empty, key);
            writer.WriteNumber("match", (int)LoginUri.MatchType.StartsWith);
            writer.WriteEndObject();
            writer.WriteStartObject();
            WriteEncrypted(writer, "uri", " https://valid.example ", key);
            writer.WriteNumber("match", (int)LoginUri.MatchType.Exact);
            writer.WriteEndObject();
            writer.WriteStartObject();
            WriteEncrypted(writer, "uri", " \t ", key);
            writer.WriteNumber("match", (int)LoginUri.MatchType.RegularExpression);
            writer.WriteEndObject();
            writer.WriteStartObject();
            WriteEncrypted(writer, "uri", "ftp://legacy.example/path", key);
            writer.WriteNumber("match", (int)LoginUri.MatchType.Never);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));

        Assert.Equal(new[] { "https://valid.example", "ftp://legacy.example/path" },
            parsed.Uris.Select(static uri => uri.Value));
        Assert.Equal(
            new[] { LoginUri.MatchType.Exact, LoginUri.MatchType.Never },
            parsed.Uris.Select(static uri => uri.Match));
    }

    [Fact]
    public void Missing_uri_lists_and_only_blank_uri_items_produce_empty_lists()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] blankUris = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("uris");
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteEndObject();
            writer.WriteStartObject();
            writer.WriteNull("uri");
            writer.WriteEndObject();
            writer.WriteStartObject();
            WriteEncrypted(writer, "uri", string.Empty, key);
            writer.WriteEndObject();
            writer.WriteStartObject();
            WriteEncrypted(writer, "uri", " \t ", key);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        byte[][] payloads = ["{}"u8.ToArray(), "{\"uris\":[]}"u8.ToArray(), blankUris];

        foreach (byte[] payload in payloads)
        {
            var dto = CreateDto(CipherType.Login, payload);
            var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));
            Assert.Empty(parsed.Uris);
        }
    }

    [Fact]
    public void Legacy_scalar_uri_is_not_projected_as_a_login_uri()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "uri", "https://legacy.example", key);
            writer.WriteEndObject();
        });
        var dto = CreateDto(CipherType.Login, payload);

        LoginCipher login = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));

        Assert.Empty(login.Uris);
    }

    [Fact]
    public void Rejects_invalid_uri_values_and_invalid_match_values()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] stringMatch = CreateUriMatchPayload(keyBytes, static writer => writer.WriteString("match", "exact"));
        byte[] numericStringMatch = CreateUriMatchPayload(keyBytes, static writer => writer.WriteString("match", "0"));
        byte[] undefinedMatch = CreateUriMatchPayload(keyBytes, static writer => writer.WriteNumber("match", 99));
        byte[] nullUriList = "{\"uris\":null}"u8.ToArray();
        byte[] nonStringUri = WritePayload(keyBytes, static (writer, _) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("uris");
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteNumber("uri", 42);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        byte[] invalidCiphertext = WritePayload(keyBytes, static (writer, _) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("uris");
            writer.WriteStartArray();
            writer.WriteStartObject();
            writer.WriteString("uri", "not-encrypted");
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        byte[][] payloads = [stringMatch, numericStringMatch, undefinedMatch, nullUriList, nonStringUri, invalidCiphertext];

        foreach (byte[] payload in payloads)
        {
            var dto = CreateDto(CipherType.Login, payload);
            Assert.ThrowsAny<Exception>(() => ParseCipher(in dto, payload, baseKey));
        }
    }

    [Fact]
    public void Null_uri_match_defaults_to_domain_for_projection()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] payload = CreateUriMatchPayload(keyBytes, static writer => writer.WriteNull("match"));
        var dto = CreateDto(CipherType.Login, payload);

        LoginUri parsed = Assert.Single(Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey)).Uris);

        Assert.Equal(LoginUri.MatchType.Domain, parsed.Match);
    }

    [Fact]
    public void Null_and_empty_fido2_arrays_produce_no_credential()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[][] payloads = ["{\"fido2Credentials\":null}"u8.ToArray(), "{\"fido2Credentials\":[]}"u8.ToArray()];

        foreach (byte[] payload in payloads)
        {
            var dto = CreateDto(CipherType.Login, payload);
            var parsed = Assert.IsType<LoginCipher>(ParseCipher(in dto, payload, baseKey));
            Assert.Null(parsed.Fido2Credential);
        }
    }

    [Fact]
    public void Rejects_invalid_first_fido2_credential()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] invalidFirstPayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            writer.WriteStringValue("not an object");
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        byte[] missingRequiredPayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            writer.WriteStartObject();
            WriteEncrypted(writer, "credentialId", "12345678-1234-5678-9abc-def012345678", key);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        byte[] nullEntryPayload = "{\"fido2Credentials\":[null]}"u8.ToArray();
        foreach (byte[] payload in new[] { invalidFirstPayload, missingRequiredPayload, nullEntryPayload })
        {
            var dto = CreateDto(CipherType.Login, payload);
            Assert.ThrowsAny<Exception>(() => ParseCipher(in dto, payload, baseKey));
        }
    }

    [Fact]
    public void Rejects_null_fido2_required_values_including_creation_date()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] nullCredentialIdPayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345678", nullCredentialId: true);
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        byte[] nullCreationDatePayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345678", nullCreationDate: true);
            writer.WriteEndArray();
            writer.WriteEndObject();
        });
        byte[] missingCreationDatePayload = WritePayload(keyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("fido2Credentials");
            writer.WriteStartArray();
            WriteFido2Credential(writer, key, "12345678-1234-5678-9abc-def012345678", includeCreationDate: false);
            writer.WriteEndArray();
            writer.WriteEndObject();
        });

        foreach (byte[] payload in new[] { nullCredentialIdPayload, nullCreationDatePayload, missingCreationDatePayload })
        {
            var dto = CreateDto(CipherType.Login, payload);
            Assert.ThrowsAny<Exception>(() => ParseCipher(in dto, payload, baseKey));
        }
    }

    [Fact]
    public void Rejects_invalid_roots_truncated_json_and_non_string_encrypted_values()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[][] payloads = ["[]"u8.ToArray(), "{"u8.ToArray(), "{\"name\":"u8.ToArray(), "{\"name\":1}"u8.ToArray()];

        foreach (byte[] payload in payloads)
        {
            var dto = CreateDto(CipherType.Login, payload);
            Assert.Throws<JsonException>(() => ParseCipher(in dto, payload, baseKey));
        }
    }

    [Fact]
    public void Parser_recovers_after_authentication_failure_and_separate_instances_isolate_keys()
    {
        byte[] baseKeyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        byte[] firstCipherKey = Enumerable.Range(65, 64).Select(static value => (byte)value).ToArray();
        byte[] secondCipherKey = Enumerable.Range(129, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(baseKeyBytes);
        var parser = new BitwardenApi.Vault.Ciphers.Serialization.Converters.CipherDataReader();
        byte[] invalidPayload = CreateLoginPayload(secondCipherKey);
        var invalidDto = CreateDto(CipherType.Login, invalidPayload) with
        {
            ProtectedCipherKey = EncString.Encrypt(firstCipherKey, baseKeyBytes)
        };

        Assert.ThrowsAny<Exception>(() => parser.Read(in invalidDto, invalidPayload, baseKey));

        byte[] validPayload = CreateLoginPayload(secondCipherKey);
        var validDto = CreateDto(CipherType.Login, validPayload) with
        {
            ProtectedCipherKey = EncString.Encrypt(secondCipherKey, baseKeyBytes)
        };
        var recovered = Assert.IsType<LoginCipher>(parser.Read(in validDto, validPayload, baseKey));
        Assert.Equal("Synthetic item", recovered.Name);

        byte[] otherPayload = CreateLoginPayload(firstCipherKey);
        var otherDto = CreateDto(CipherType.Login, otherPayload) with
        {
            ProtectedCipherKey = EncString.Encrypt(firstCipherKey, baseKeyBytes)
        };
        var isolated = Assert.IsType<LoginCipher>(
            new BitwardenApi.Vault.Ciphers.Serialization.Converters.CipherDataReader()
                .Read(in otherDto, otherPayload, baseKey));
        Assert.Equal("Synthetic item", isolated.Name);
    }

    [Fact]
    public void Parser_reuses_contracts_across_cipher_types_and_cipher_keys()
    {
        byte[] baseKeyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        byte[] loginKeyBytes = Enumerable.Range(65, 64).Select(static value => (byte)value).ToArray();
        byte[] noteKeyBytes = Enumerable.Range(129, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(baseKeyBytes);
        var parser = new BitwardenApi.Vault.Ciphers.Serialization.Converters.CipherDataReader();

        byte[] loginPayload = CreateLoginPayload(loginKeyBytes);
        var loginDto = CreateDto(CipherType.Login, loginPayload) with
        {
            ProtectedCipherKey = EncString.Encrypt(loginKeyBytes, baseKeyBytes)
        };
        var login = Assert.IsType<LoginCipher>(parser.Read(in loginDto, loginPayload, baseKey));

        byte[] notePayload = WritePayload(noteKeyBytes, static (writer, key) =>
        {
            writer.WriteStartObject();
            WriteEncrypted(writer, "name", "Second key note", key);
            WriteEncrypted(writer, "notes", "second key body", key);
            writer.WriteEndObject();
        });
        var noteDto = CreateDto(CipherType.SecureNote, notePayload) with
        {
            ProtectedCipherKey = EncString.Encrypt(noteKeyBytes, baseKeyBytes)
        };
        var note = Assert.IsType<SecureNoteCipher>(parser.Read(in noteDto, notePayload, baseKey));

        Assert.Equal("synthetic-password", login.Password);
        Assert.Equal("Second key note", note.Name);
        Assert.Equal("second key body", note.Notes);
    }

    [Fact]
    public void Encrypted_value_reader_clears_scratch_after_success_mac_failure_callback_failure_and_short_destination()
    {
        byte[] key = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        EncString smallValue = EncString.Encrypt("small value", key);
        EncString largeValue = EncString.Encrypt(new string('x', 512), key);

        byte[] smallScratch = CreateDirtyScratch(smallValue.MaxPlaintextByteCount);
        Assert.Equal("small value".Length,
            DecodeEncryptedValueInPlace<int>(smallValue, key, smallScratch, static value => value.Length));
        AssertScratchCleared(smallScratch);

        byte[] largeScratch = CreateDirtyScratch(largeValue.MaxPlaintextByteCount);
        Assert.Equal(512,
            DecodeEncryptedValueInPlace<int>(largeValue, key, largeScratch, static value => value.Length));
        AssertScratchCleared(largeScratch);

        byte[] wrongKey = Enumerable.Range(65, 64).Select(static value => (byte)value).ToArray();
        smallScratch = CreateDirtyScratch(smallValue.MaxPlaintextByteCount);
        Assert.Throws<CryptographicException>(() =>
            DecodeEncryptedValueInPlace<int>(smallValue, wrongKey, smallScratch, static value => value.Length));
        AssertScratchCleared(smallScratch);

        byte[] callbackScratch = CreateDirtyScratch(largeValue.MaxPlaintextByteCount);
        Assert.Throws<InvalidOperationException>(() => DecodeEncryptedValueInPlace<int>(
            largeValue, key, callbackScratch, static _ => throw new InvalidOperationException()));
        AssertScratchCleared(callbackScratch);

        byte[] shortScratch = CreateDirtyScratch("small value"u8.Length - 1);
        Assert.Throws<ArgumentException>(() =>
            DecodeEncryptedValueInPlace<int>(smallValue, key, shortScratch, static value => value.Length));
        AssertScratchCleared(shortScratch);
    }

    [Fact]
    public void Rejects_null_required_values_and_invalid_ciphertext_without_echoing_payload()
    {
        byte[] keyBytes = Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray();
        using var baseKey = new TestKey(keyBytes);
        byte[] nullNamePayload = "{\"name\":null}"u8.ToArray();
        var nullNameDto = CreateDto(CipherType.Login, nullNamePayload);
        Assert.Throws<JsonException>(() =>
            ParseCipher(in nullNameDto, nullNamePayload, baseKey));

        byte[] malformedPayload = "{\"name\":\"private-payload-marker\"}"u8.ToArray();
        var malformedDto = CreateDto(CipherType.Login, malformedPayload);
        var error = Assert.ThrowsAny<Exception>(() =>
            ParseCipher(in malformedDto, malformedPayload, baseKey));
        Assert.DoesNotContain("private-payload-marker", error.ToString(), StringComparison.Ordinal);
}

    [Theory]
    [InlineData("privateKey")]
    [InlineData("publicKey")]
    [InlineData("keyFingerprint")]
    public void Explicit_null_ssh_key_fields_are_rejected(string propertyName)
    {
        byte[] payload = System.Text.Encoding.UTF8.GetBytes($"{{\"{propertyName}\":null}}");
        var dto = CreateDto(CipherType.SshKey, payload);
        using var baseKey = new TestKey(Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray());

        Assert.Throws<JsonException>(() => ParseCipher(in dto, payload, baseKey));
    }

    [Fact]
    public void Missing_ssh_key_fields_keep_their_empty_defaults()
    {
        byte[] payload = "{}"u8.ToArray();
        var dto = CreateDto(CipherType.SshKey, payload);
        using var baseKey = new TestKey(Enumerable.Range(1, 64).Select(static value => (byte)value).ToArray());

        SshKeyCipher parsed = Assert.IsType<SshKeyCipher>(ParseCipher(in dto, payload, baseKey));

        Assert.Equal(string.Empty, parsed.PrivateKey);
        Assert.Equal(string.Empty, parsed.PublicKey.RawKey);
        Assert.Equal(string.Empty, parsed.KeyFingerprint);
    }
}
