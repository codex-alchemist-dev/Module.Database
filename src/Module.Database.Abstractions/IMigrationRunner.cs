namespace Cdax.Database;

/// <summary>Applies migrations to one database. Providers implement it.</summary>
public interface IMigrationRunner
{
    /// <summary>Applies every pending file for the given host provider folder. Concurrent runners queue; the later one finds nothing to do.</summary>
    /// <exception cref="MigrationException">A file was refused or failed; the database stays at the last good version.</exception>
    Task<MigrationResult> MigrateAsync(IMigrationSource source, string provider, CancellationToken ct = default);

    /// <summary>Read-only comparison of the database with the binary's files. Changes nothing.</summary>
    Task<SchemaState> GetStateAsync(IMigrationSource source, string provider, CancellationToken ct = default);

    /// <summary>Startup check: throws <see cref="SchemaVersionException"/> unless the schema matches the binary exactly. Never runs DDL.</summary>
    Task EnsureCurrentAsync(IMigrationSource source, string provider, CancellationToken ct = default);
}
