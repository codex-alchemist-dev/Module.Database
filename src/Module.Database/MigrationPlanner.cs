namespace Cdax.Database;

/// <summary>Pure planning for a migration run: which files apply, in which order, and what is pending against a recorded history. Needs no database.</summary>
public static class MigrationPlanner
{
    /// <summary>
    /// The files one run applies, in apply order, for the given host provider folder. Includes every namespace the source holds except the
    /// provider folders of other hosts and the namespaces in <paramref name="skipped"/>.
    /// </summary>
    /// <param name="source">Where the files come from.</param>
    /// <param name="provider">The running host's provider folder (for example <c>linux</c>); other entries of <paramref name="providerFolders"/> are ignored.</param>
    /// <param name="providerFolders">Names that are host-provider folders and apply only for the matching host.</param>
    /// <param name="componentNamespaces">Component namespaces in dependency order.</param>
    /// <param name="skipped">Namespaces whose files are not applied (a switched-off component).</param>
    /// <exception cref="MigrationException">A namespace name is invalid, or a namespace holds two files with one version.</exception>
    public static IReadOnlyList<MigrationFile> Plan(
        IMigrationSource source,
        string provider,
        IReadOnlySet<string> providerFolders,
        IEnumerable<string> componentNamespaces,
        IReadOnlySet<string>? skipped = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(providerFolders);
        ArgumentNullException.ThrowIfNull(componentNamespaces);
        var included = source.Namespaces()
            .Where(ns => !providerFolders.Contains(ns) || (provider != MigrationNamespaces.Common && ns == provider))
            .Where(ns => skipped is null || !skipped.Contains(ns))
            .ToList();

        var plan = new List<MigrationFile>();
        foreach (var ns in MigrationNamespaces.Order(included, componentNamespaces))
        {
            var files = source.Load(ns).OrderBy(f => f.Version).ToList();
            var duplicate = files.GroupBy(f => f.Version).FirstOrDefault(g => g.Count() > 1);
            if (duplicate is not null)
                throw new MigrationException($"Two '{ns}' migrations share version {duplicate.Key:D4}.");
            plan.AddRange(files);
        }

        return plan;
    }

    /// <summary>
    /// Checks a recorded history (namespace and version to checksum) against the plan and returns the pending files in apply order.
    /// A not-yet-applied file below the highest applied number still runs, in plan order (branches merge in any order).
    /// </summary>
    /// <param name="plan">Result of <see cref="Plan"/>.</param>
    /// <param name="history">What the database recorded.</param>
    /// <param name="throwIfAhead">True to refuse a record the plan does not have; false for a read-only state check.</param>
    /// <param name="skipped">Namespaces left out of the check (a component that was on and is now off keeps its tables).</param>
    /// <exception cref="SchemaVersionException">The history holds a file the plan lacks and <paramref name="throwIfAhead"/> is true.</exception>
    /// <exception cref="MigrationChecksumException">An applied file was edited after it ran.</exception>
    public static IReadOnlyList<MigrationFile> Diff(
        IReadOnlyList<MigrationFile> plan,
        IReadOnlyDictionary<(string Namespace, int Version), string> history,
        bool throwIfAhead,
        IReadOnlySet<string>? skipped = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(history);
        foreach (var (key, checksum) in history)
        {
            if (skipped is not null && skipped.Contains(key.Namespace))
                continue;

            var file = plan.FirstOrDefault(f => f.Namespace == key.Namespace && f.Version == key.Version);
            if (file is null)
            {
                if (throwIfAhead)
                    throw new SchemaVersionException(
                        $"The database records {key.Namespace}/{key.Version:D4}, which this build does not have; run a newer build.");
                continue;
            }

            if (file.Checksum != checksum)
                throw new MigrationChecksumException(
                    $"Applied migration {file.Namespace}/{file.Version:D4}_{file.Name} was edited after it ran (recorded {Short(checksum)}, now {Short(file.Checksum)}). Add a new file instead.");
        }

        return [.. plan.Where(f => (skipped is null || !skipped.Contains(f.Namespace)) && !history.ContainsKey((f.Namespace, f.Version)))];
    }

    /// <summary>Read-only state of a history against a plan: <see cref="SchemaState.Ahead"/> beats <see cref="SchemaState.Behind"/>.</summary>
    public static SchemaState State(
        IReadOnlyList<MigrationFile> plan,
        IReadOnlyDictionary<(string Namespace, int Version), string> history,
        IReadOnlySet<string>? skipped = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(history);
        if (history.Keys.Any(k => (skipped is null || !skipped.Contains(k.Namespace)) && !plan.Any(f => f.Namespace == k.Namespace && f.Version == k.Version)))
            return SchemaState.Ahead;
        return plan.Any(f => !history.ContainsKey((f.Namespace, f.Version))) ? SchemaState.Behind : SchemaState.Current;
    }

    private static string Short(string checksum) => checksum.Length <= 12 ? checksum : checksum[..12];
}
