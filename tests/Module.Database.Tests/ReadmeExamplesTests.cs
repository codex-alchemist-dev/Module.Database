using Cdax.Database;

namespace Cdax.Database.Tests;

/// <summary>Runs the calls shown in README.md, so the documented usage stays true.</summary>
public sealed class ReadmeExamplesTests
{
    [Fact]
    public void PlannerExampleAppliesOnlyWhatIsPending()
    {
        var common = new MigrationFile("common", 1, "create_widgets", "CREATE TABLE widgets (id int);");
        var billing = new MigrationFile("billing", 1, "create_invoices", "CREATE TABLE invoices (id int);");
        var source = new InMemoryMigrationSource([common, billing]);

        IReadOnlyList<MigrationFile> plan = MigrationPlanner.Plan(
            source,
            provider: "linux",
            providerFolders: new HashSet<string>(["linux", "windows"]),
            componentNamespaces: ["billing"]);

        var history = new Dictionary<(string Namespace, int Version), string>
        {
            [("common", 1)] = common.Checksum,
        };

        IReadOnlyList<MigrationFile> pending = MigrationPlanner.Diff(plan, history, throwIfAhead: true);
        SchemaState state = MigrationPlanner.State(plan, history);

        Assert.Equal([("billing", 1)], pending.Select(f => (f.Namespace, f.Version)));
        Assert.Equal(SchemaState.Behind, state);
    }
}
