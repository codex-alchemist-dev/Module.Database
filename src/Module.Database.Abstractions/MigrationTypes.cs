namespace Cdax.Database;

/// <summary>A migration that ran in one call.</summary>
public sealed record AppliedMigration(string Namespace, int Version, string Name);

/// <summary>Outcome of <see cref="IMigrationRunner.MigrateAsync"/>.</summary>
public sealed record MigrationResult(IReadOnlyList<AppliedMigration> Applied, int AlreadyApplied);

/// <summary>Where a database stands relative to the migration files in the binary.</summary>
public enum SchemaState
{
    /// <summary>Every file is applied and nothing unknown is recorded.</summary>
    Current,

    /// <summary>The history is missing, predates namespaces, or some files are not applied yet.</summary>
    Behind,

    /// <summary>The database records a migration this binary does not have.</summary>
    Ahead,
}

/// <summary>
/// Values migrations read while they run (a provider exposes them in its own way, for example a session setting). A setting named in
/// <see cref="FixedSettings"/> is recorded by the first run and a different value on a later run is refused.
/// </summary>
public sealed record MigrationOptions
{
    /// <summary>Setting name to value, for example <c>app.partition_count</c> to <c>16</c>.</summary>
    public IReadOnlyDictionary<string, string> Settings { get; init; } = new Dictionary<string, string>();

    /// <summary>Names from <see cref="Settings"/> that cannot change once the first migration ran.</summary>
    public IReadOnlyCollection<string> FixedSettings { get; init; } = [];
}
