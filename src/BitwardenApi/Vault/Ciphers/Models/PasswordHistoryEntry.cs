using MemoryPack;

namespace BitwardenApi.Vault.Ciphers.Models;

[MemoryPackable]
public readonly partial struct PasswordHistoryEntry
{
    public required string Password { get; init; }
    public required DateTimeOffset LastUsedDate { get; init; }
}
