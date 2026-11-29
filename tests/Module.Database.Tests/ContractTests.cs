using System.Data.Common;
using Cdax.Database;

namespace Cdax.Database.Tests;

/// <summary>A data source that opens nothing; the fake database only needs an instance to hand out.</summary>
internal sealed class FakeDataSource : DbDataSource
{
    public override string ConnectionString => "";

    protected override DbConnection CreateDbConnection() => throw new NotSupportedException("The fake database opens no connections.");
}

internal sealed class FakeDialect : ISqlDialect
{
    public string QuoteIdentifier(string name) => $"\"{name}\"";

    public string CurrentTimestampExpression => "now()";

    public string Placeholder(int index) => $"${index + 1}";
}

internal sealed class FakeNoopSubscription : IAsyncDisposable
{
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal sealed class FakeNotifier : IChangeNotifier
{
    public List<(string Channel, string Payload)> Published { get; } = [];

    public Task PublishAsync(string channel, string payload, CancellationToken ct = default)
    {
        Published.Add((channel, payload));
        return Task.CompletedTask;
    }

    public Task<IAsyncDisposable> SubscribeAsync(string channel, Func<string, CancellationToken, Task> onMessage, CancellationToken ct = default) =>
        Task.FromResult<IAsyncDisposable>(new FakeNoopSubscription());
}

internal sealed class FakeMigrationRunner : IMigrationRunner
{
    public Task<MigrationResult> MigrateAsync(IMigrationSource source, string provider, CancellationToken ct = default) =>
        Task.FromResult(new MigrationResult([], 0));

    public Task<SchemaState> GetStateAsync(IMigrationSource source, string provider, CancellationToken ct = default) =>
        Task.FromResult(SchemaState.Behind);

    public Task EnsureCurrentAsync(IMigrationSource source, string provider, CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>A fake provider that shows what an implementer must supply.</summary>
internal sealed class FakeDatabase(DatabaseCapabilities capabilities, IChangeNotifier? notifier) : IDatabase
{
    public DbDataSource DataSource { get; } = new FakeDataSource();

    public DatabaseProviderInfo Provider { get; } = new("fake", "1.0");

    public DatabaseCapabilities Capabilities { get; } = capabilities;

    public ISqlDialect Dialect { get; } = new FakeDialect();

    public IMigrationRunner Migrations { get; } = new FakeMigrationRunner();

    public IChangeNotifier? Notifier { get; } = notifier;
}

public sealed class ContractTests
{
    [Fact]
    public void CapabilityFlagsCombine()
    {
        var combined = DatabaseCapabilities.Transactions | DatabaseCapabilities.ChangeNotification;

        Assert.Equal(5, (int)combined);
        Assert.True((combined & DatabaseCapabilities.Transactions) == DatabaseCapabilities.Transactions);
        Assert.False((combined & DatabaseCapabilities.AdvisoryLocks) == DatabaseCapabilities.AdvisoryLocks);
    }

    [Fact]
    public void CapabilityValuesAreDistinctPowersOfTwo()
    {
        var flags = Enum.GetValues<DatabaseCapabilities>().Where(c => c != DatabaseCapabilities.None).Select(c => (int)c).ToList();

        Assert.Equal(7, flags.Count);
        Assert.All(flags, f => Assert.Equal(f, f & -f));
        Assert.Equal(0, (int)DatabaseCapabilities.None);
    }

    [Fact]
    public void ProviderInfoDefaultsToAnUnknownVersion()
    {
        var info = new DatabaseProviderInfo("postgres");

        Assert.Equal("", info.ServerVersion);
        Assert.Equal(new DatabaseProviderInfo("postgres", ""), info);
    }

    [Fact]
    public void FakeDatabaseExposesItsCapabilities()
    {
        var database = new FakeDatabase(DatabaseCapabilities.Transactions | DatabaseCapabilities.JsonDocuments, notifier: null);

        Assert.Equal("fake", database.Provider.Id);
        Assert.Equal("1.0", database.Provider.ServerVersion);
        Assert.True(database.Capabilities.HasFlag(DatabaseCapabilities.JsonDocuments));
        Assert.False(database.Capabilities.HasFlag(DatabaseCapabilities.VectorSearch));
        Assert.Null(database.Notifier);
        Assert.Equal("\"name\"", database.Dialect.QuoteIdentifier("name"));
        Assert.Equal("$2", database.Dialect.Placeholder(1));
    }

    [Fact]
    public async Task FakeDatabaseNotifierIsPresentOnlyWhenAdvertised()
    {
        var notifier = new FakeNotifier();
        var database = new FakeDatabase(DatabaseCapabilities.ChangeNotification, notifier);

        Assert.True(database.Capabilities.HasFlag(DatabaseCapabilities.ChangeNotification));
        Assert.NotNull(database.Notifier);
        await database.Notifier.PublishAsync("gc", "7", TestContext.Current.CancellationToken);

        Assert.Equal([("gc", "7")], notifier.Published);
    }

    [Fact]
    public async Task FakeRunnerAnswersThroughTheContract()
    {
        var database = new FakeDatabase(DatabaseCapabilities.None, notifier: null);
        var source = new InMemoryMigrationSource([]);

        var state = await database.Migrations.GetStateAsync(source, "linux", TestContext.Current.CancellationToken);
        var result = await database.Migrations.MigrateAsync(source, "linux", TestContext.Current.CancellationToken);

        Assert.Equal(SchemaState.Behind, state);
        Assert.Empty(result.Applied);
        Assert.Equal(0, result.AlreadyApplied);
    }

    [Fact]
    public void MigrationOptionsDefaultToNoSettings()
    {
        var options = new MigrationOptions();

        Assert.Empty(options.Settings);
        Assert.Empty(options.FixedSettings);
    }
}
