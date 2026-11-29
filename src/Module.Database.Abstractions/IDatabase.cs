using System.Data.Common;

namespace Cdax.Database;

/// <summary>What a provider can do. Callers check a flag and degrade or refuse; they never test the provider's name.</summary>
[Flags]
public enum DatabaseCapabilities
{
    /// <summary>Nothing beyond opening connections.</summary>
    None = 0,

    /// <summary>Multi-statement transactions.</summary>
    Transactions = 1,

    /// <summary>Named locks held across statements.</summary>
    AdvisoryLocks = 2,

    /// <summary>Publish and subscribe through <see cref="IChangeNotifier"/>.</summary>
    ChangeNotification = 4,

    /// <summary>Built-in text search.</summary>
    FullTextSearch = 8,

    /// <summary>Vector similarity search.</summary>
    VectorSearch = 16,

    /// <summary>Hash partitioning of large tables.</summary>
    HashPartitioning = 32,

    /// <summary>A native JSON column type.</summary>
    JsonDocuments = 64,
}

/// <summary>Which provider is behind an <see cref="IDatabase"/>.</summary>
/// <param name="Id">Lowercase provider id such as <c>postgres</c>; also the provider migration folder name.</param>
/// <param name="ServerVersion">Server version text as the server reports it; empty when unknown.</param>
public sealed record DatabaseProviderInfo(string Id, string ServerVersion = "");

/// <summary>Builds the few pieces of SQL code writes by hand. SQL files themselves are written per provider.</summary>
public interface ISqlDialect
{
    /// <summary>Quotes an identifier for this provider.</summary>
    string QuoteIdentifier(string name);

    /// <summary>The expression for the current UTC time.</summary>
    string CurrentTimestampExpression { get; }

    /// <summary>The placeholder for the zero-based parameter <paramref name="index"/> (for example <c>$1</c>).</summary>
    string Placeholder(int index);
}

/// <summary>A provider-neutral handle on one database. Stores take this (or its <see cref="DataSource"/>) and never name a provider package.</summary>
public interface IDatabase
{
    /// <summary>The pooled source of connections; use <see cref="DbCommand"/>, <see cref="DbBatch"/> and <see cref="DbParameter"/> on what it opens.</summary>
    DbDataSource DataSource { get; }

    /// <summary>Which provider this is.</summary>
    DatabaseProviderInfo Provider { get; }

    /// <summary>What it can do.</summary>
    DatabaseCapabilities Capabilities { get; }

    /// <summary>The provider's SQL dialect.</summary>
    ISqlDialect Dialect { get; }

    /// <summary>Applies migrations to this database.</summary>
    IMigrationRunner Migrations { get; }

    /// <summary>The change notifier, or null when <see cref="Capabilities"/> lacks <see cref="DatabaseCapabilities.ChangeNotification"/>.</summary>
    IChangeNotifier? Notifier { get; }
}
