using Cdax.Database;

namespace Cdax.Database.Tests;

public sealed class MigrationSourceTests
{
    [Fact]
    public void InMemoryListsDistinctNamespacesInOrdinalOrder()
    {
        var source = new InMemoryMigrationSource(
        [
            new MigrationFile("linux", 1, "a", "SELECT 1;"),
            new MigrationFile("common", 1, "b", "SELECT 2;"),
            new MigrationFile("common", 2, "c", "SELECT 3;"),
        ]);

        Assert.Equal(["common", "linux"], source.Namespaces());
    }

    [Fact]
    public void InMemoryLoadsOnlyTheRequestedNamespaceInInsertionOrder()
    {
        var source = new InMemoryMigrationSource(
        [
            new MigrationFile("common", 2, "second", "SELECT 2;"),
            new MigrationFile("linux", 1, "other", "SELECT 9;"),
            new MigrationFile("common", 1, "first", "SELECT 1;"),
        ]);

        var files = source.Load("common");

        Assert.Equal([2, 1], files.Select(f => f.Version));
        Assert.Equal(["second", "first"], files.Select(f => f.Name));
    }

    [Fact]
    public void InMemoryLoadOfAMissingNamespaceIsEmpty()
    {
        var source = new InMemoryMigrationSource([]);

        Assert.Empty(source.Namespaces());
        Assert.Empty(source.Load("missing"));
    }

    [Fact]
    public void EmbeddedSourceReadsSqlResourcesFromTheTestAssembly()
    {
        var source = new EmbeddedMigrationSource(typeof(MigrationSourceTests).Assembly);

        Assert.Equal(["billing", "common"], source.Namespaces());
        Assert.Equal([1, 2], source.Load("common").Select(f => f.Version));
        Assert.Equal(["create_widgets", "index_widgets"], source.Load("common").Select(f => f.Name));
        Assert.Empty(source.Load("missing"));
    }

    [Fact]
    public void EmbeddedSourceCarriesTheFileTextAndTheNoTransactionMarker()
    {
        var source = new EmbeddedMigrationSource(typeof(MigrationSourceTests).Assembly);
        var files = source.Load("common");

        Assert.Contains("CREATE TABLE widgets", files[0].Sql);
        Assert.False(files[0].NoTransaction);
        Assert.True(files[1].NoTransaction);
    }

    [Fact]
    public void EmbeddedSourceRejectsANullAssembly()
    {
        Assert.Throws<ArgumentNullException>(() => new EmbeddedMigrationSource(null!));
    }
}
