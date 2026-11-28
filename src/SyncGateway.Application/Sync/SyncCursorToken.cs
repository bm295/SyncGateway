using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SyncGateway.Application.Sync;

public static class SyncCursorToken
{
    private const string FormatVersion = "v1";

    public static string Create(string tenantId, string clientId, string entityType, long sequence)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sequence);
        return $"{FormatVersion}.{GetScopeFingerprint(tenantId, clientId, entityType)}."
            + sequence.ToString(CultureInfo.InvariantCulture);
    }

    public static bool TryRead(
        string? token,
        string tenantId,
        string clientId,
        string entityType,
        out long sequence)
    {
        sequence = 0;
        if (token is null)
            return true;

        var parts = token.Split('.');
        if (parts.Length != 3
            || !string.Equals(parts[0], FormatVersion, StringComparison.Ordinal)
            || !string.Equals(parts[1], GetScopeFingerprint(tenantId, clientId, entityType), StringComparison.Ordinal)
            || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out sequence)
            || sequence < 0)
        {
            sequence = 0;
            return false;
        }

        return true;
    }

    private static string GetScopeFingerprint(string tenantId, string clientId, string entityType)
    {
        var scope = JsonSerializer.Serialize(new[] { tenantId, clientId, entityType.ToUpperInvariant() });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(scope)));
    }
}
