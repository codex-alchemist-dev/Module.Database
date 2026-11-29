using System.Security.Cryptography;
using System.Text;

namespace Cdax.Database;

/// <summary>One versioned migration file. <see cref="Namespace"/> is the folder it came from (a shared namespace, a provider folder, or a component namespace).</summary>
/// <param name="Namespace">Folder name; see <c>MigrationNamespaces.IsValid</c>.</param>
/// <param name="Version">Number local to the namespace.</param>
/// <param name="Name">Name part of <c>NNNN_name</c>.</param>
/// <param name="Sql">The file text (any dialect the provider understands).</param>
public sealed record MigrationFile(string Namespace, int Version, string Name, string Sql)
{
    /// <summary>Marker on the first line for files that must run outside a transaction (for example <c>CREATE INDEX CONCURRENTLY</c>).</summary>
    public const string NoTransactionMarker = "-- @no-transaction";

    /// <summary>True when the file asks to run outside a transaction. Such a file must hold a single statement.</summary>
    public bool NoTransaction { get; } = FirstLine(Sql).Trim().Equals(NoTransactionMarker, StringComparison.Ordinal);

    /// <summary>SHA-256 (lowercase hex) of the text with line endings normalised to LF, so a Windows checkout hashes the same.</summary>
    public string Checksum { get; } = ComputeChecksum(Sql);

    /// <summary>Computes the checksum of <paramref name="sql"/> the way <see cref="Checksum"/> does.</summary>
    public static string ComputeChecksum(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sql.Replace("\r\n", "\n", StringComparison.Ordinal))));
    }

    /// <summary>Parses <c>NNNN_name.sql</c>; returns false when the name does not follow the convention.</summary>
    public static bool TryParseFileName(string fileName, out int version, out string name)
    {
        version = 0;
        name = "";
        if (fileName is null || !fileName.EndsWith(".sql", StringComparison.Ordinal))
            return false;
        var stem = fileName[..^4];
        var underscore = stem.IndexOf('_', StringComparison.Ordinal);
        if (underscore != 4 || stem.Length == 5 || stem.AsSpan(0, 4).ContainsAnyExceptInRange('0', '9')
            || !int.TryParse(stem.AsSpan(0, 4), out version))
            return false;
        name = stem[5..];
        return true;
    }

    private static string FirstLine(string sql)
    {
        var end = sql.IndexOf('\n', StringComparison.Ordinal);
        return end < 0 ? sql : sql[..end];
    }
}
