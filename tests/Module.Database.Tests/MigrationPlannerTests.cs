using Cdax.Database;

namespace Cdax.Database.Tests;

public sealed class MigrationPlannerTests
{
    private static readonly HashSet<string> _providerFolders = ["linux", "windows"];

    private static MigrationFile Mig(string ns, int version, string sql = "SELECT 1;") =>
        new(ns, version, $"m{version}", sql);

    private static InMemoryMigrationSource Source() => new(
    [
        Mig("zeta", 1),
        Mig("windows", 1),
        Mig("common", 2),
        Mig("linux", 1),
        Mig("billing", 2),
        Mig("common", 1),
        Mig("billing", 1),
    ]);

    private static List<(string Namespace, int Version)> Keys(IEnumerable<MigrationFile> files) =>
        files.Select(f => (f.Namespace, f.Version)).ToList();

    [Fact]
    public void PlanIncludesOnlyTheMatchingProviderFolder()
    {
        var plan = MigrationPlanner.Plan(Source(), "linux", _providerFolders, ["billing"]);

        Assert.DoesNotContain(plan, f => f.Namespace == "windows");
        Assert.Contains(plan, f => f.Namespace == "linux");
    }

    [Fact]
    public void PlanForAnotherHostLeavesTheOtherProviderFolderOut()
    {
        var plan = MigrationPlanner.Plan(Source(), "windows", _providerFolders, []);

        Assert.Contains(plan, f => f.Namespace == "windows");
        Assert.DoesNotContain(plan, f => f.Namespace == "linux");
    }

    [Fact]
    public void PlanOrdersNamespacesThenVersions()
    {
        var plan = MigrationPlanner.Plan(Source(), "linux", _providerFolders, ["billing"]);

        Assert.Equal(
            [("common", 1), ("common", 2), ("billing", 1), ("billing", 2), ("linux", 1), ("zeta", 1)],
            Keys(plan));
    }

    [Fact]
    public void PlanLeavesOutSkippedNamespaces()
    {
        var plan = MigrationPlanner.Plan(Source(), "linux", _providerFolders, ["billing"], new HashSet<string> { "billing" });

        Assert.DoesNotContain(plan, f => f.Namespace == "billing");
        Assert.Equal([("common", 1), ("common", 2), ("linux", 1), ("zeta", 1)], Keys(plan));
    }

    [Fact]
    public void PlanSortsFilesWithinANamespaceByVersion()
    {
        var source = new InMemoryMigrationSource([Mig("common", 3), Mig("common", 1), Mig("common", 2)]);

        var plan = MigrationPlanner.Plan(source, "linux", _providerFolders, []);

        Assert.Equal([1, 2, 3], plan.Select(f => f.Version));
    }

    [Fact]
    public void PlanRejectsTwoFilesWithTheSameVersionInOneNamespace()
    {
        var source = new InMemoryMigrationSource([Mig("common", 1, "SELECT 1;"), Mig("common", 1, "SELECT 2;")]);

        var error = Assert.Throws<MigrationException>(() => MigrationPlanner.Plan(source, "linux", _providerFolders, []));

        Assert.Contains("0001", error.Message);
    }

    [Fact]
    public void PlanRejectsANullSource()
    {
        Assert.Throws<ArgumentNullException>(() => MigrationPlanner.Plan(null!, "linux", _providerFolders, []));
    }

    [Fact]
    public void DiffWithNoHistoryReturnsEveryFileInPlanOrder()
    {
        var plan = MigrationPlanner.Plan(Source(), "linux", _providerFolders, ["billing"]);

        var pending = MigrationPlanner.Diff(plan, new Dictionary<(string Namespace, int Version), string>(), throwIfAhead: true);

        Assert.Equal(Keys(plan), Keys(pending));
    }

    [Fact]
    public void DiffReturnsOnlyPendingFilesInPlanOrder()
    {
        var plan = MigrationPlanner.Plan(Source(), "linux", _providerFolders, ["billing"]);
        var history = new Dictionary<(string Namespace, int Version), string>
        {
            [("common", 1)] = plan[0].Checksum,
            [("billing", 1)] = plan[2].Checksum,
        };

        var pending = MigrationPlanner.Diff(plan, history, throwIfAhead: true);

        Assert.Equal([("common", 2), ("billing", 2), ("linux", 1), ("zeta", 1)], Keys(pending));
    }

    [Fact]
    public void DiffStillRunsAnUnappliedLowerVersionBelowTheHighestApplied()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1), Mig("common", 2)]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string> { [("common", 2)] = plan[1].Checksum };

        var pending = MigrationPlanner.Diff(plan, history, throwIfAhead: true);

        Assert.Equal([("common", 1)], Keys(pending));
    }

    [Fact]
    public void DiffRefusesAnAppliedFileThatWasEdited()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1, "SELECT 1;")]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string> { [("common", 1)] = MigrationFile.ComputeChecksum("SELECT 2;") };

        var error = Assert.Throws<MigrationChecksumException>(() => MigrationPlanner.Diff(plan, history, throwIfAhead: true));

        Assert.Contains("common/0001_m1", error.Message);
    }

    [Fact]
    public void DiffThrowsForAheadRecordWhenThrowIfAheadIsTrue()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1)]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string>
        {
            [("common", 1)] = plan[0].Checksum,
            [("common", 9)] = "abc",
        };

        var error = Assert.Throws<SchemaVersionException>(() => MigrationPlanner.Diff(plan, history, throwIfAhead: true));

        Assert.Contains("common/0009", error.Message);
    }

    [Fact]
    public void DiffIgnoresAheadRecordWhenThrowIfAheadIsFalse()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1), Mig("common", 2)]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string> { [("common", 9)] = "abc" };

        var pending = MigrationPlanner.Diff(plan, history, throwIfAhead: false);

        Assert.Equal([("common", 1), ("common", 2)], Keys(pending));
    }

    [Fact]
    public void DiffIgnoresASkippedNamespaceInTheHistory()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1)]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string>
        {
            [("common", 1)] = plan[0].Checksum,
            [("retired", 1)] = "not-a-real-checksum",
            [("retired", 7)] = "also-not-real",
        };

        var pending = MigrationPlanner.Diff(plan, history, throwIfAhead: true, skipped: new HashSet<string> { "retired" });

        Assert.Empty(pending);
    }

    [Fact]
    public void DiffDoesNotCheckChecksumsOfASkippedNamespace()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1)]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string>
        {
            [("billing", 1)] = "edited-after-run",
            [("common", 1)] = plan[0].Checksum,
        };

        var pending = MigrationPlanner.Diff(plan, history, throwIfAhead: true, skipped: new HashSet<string> { "billing" });

        Assert.Empty(pending);
    }

    [Fact]
    public void StateIsBehindWithNoHistory()
    {
        var plan = MigrationPlanner.Plan(Source(), "linux", _providerFolders, ["billing"]);

        Assert.Equal(SchemaState.Behind, MigrationPlanner.State(plan, new Dictionary<(string Namespace, int Version), string>()));
    }

    [Fact]
    public void StateIsCurrentWhenEveryFileIsRecorded()
    {
        var plan = MigrationPlanner.Plan(Source(), "linux", _providerFolders, ["billing"]);
        var history = plan.ToDictionary(f => (f.Namespace, f.Version), f => f.Checksum);

        Assert.Equal(SchemaState.Current, MigrationPlanner.State(plan, history));
    }

    [Fact]
    public void StateIsCurrentForAnEmptyPlanWithAnEmptyHistory()
    {
        Assert.Equal(SchemaState.Current, MigrationPlanner.State([], new Dictionary<(string Namespace, int Version), string>()));
    }

    [Fact]
    public void StateIsAheadWhenTheHistoryHasAnUnknownRecord()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1)]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string> { [("common", 1)] = plan[0].Checksum, [("common", 5)] = "x" };

        Assert.Equal(SchemaState.Ahead, MigrationPlanner.State(plan, history));
    }

    [Fact]
    public void StateAheadBeatsBehind()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1), Mig("common", 2)]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string> { [("common", 9)] = "x" };

        Assert.Equal(SchemaState.Ahead, MigrationPlanner.State(plan, history));
    }

    [Fact]
    public void StateIgnoresAnUnknownRecordInASkippedNamespace()
    {
        var plan = MigrationPlanner.Plan(new InMemoryMigrationSource([Mig("common", 1)]), "linux", _providerFolders, []);
        var history = new Dictionary<(string Namespace, int Version), string> { [("common", 1)] = plan[0].Checksum, [("retired", 1)] = "x" };

        Assert.Equal(SchemaState.Current, MigrationPlanner.State(plan, history, new HashSet<string> { "retired" }));
    }
}
