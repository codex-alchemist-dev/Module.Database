using System.Text.RegularExpressions;

namespace Cdax.Database;

/// <summary>
/// Migration namespaces. Each is one folder holding its own numbered files. <see cref="Common"/> is the shared namespace and applies
/// first; component namespaces apply in the order the caller gives (dependencies first); any other namespace applies after them in name order.
/// </summary>
public static partial class MigrationNamespaces
{
    /// <summary>The shared namespace.</summary>
    public const string Common = "common";

    /// <summary>A valid name is snake_case: a lowercase letter, then lowercase letters, digits or underscores. MSBuild writes folder names into embedded resource names with <c>-</c> replaced by <c>_</c>, so only snake_case survives the round trip.</summary>
    public static bool IsValid(string name) => !string.IsNullOrEmpty(name) && ValidName().IsMatch(name);

    /// <summary>
    /// Orders namespaces for one run: <see cref="Common"/> first, then the namespaces in <paramref name="componentNamespaces"/> order
    /// (the caller already sorted them, dependencies first), then every other namespace in ordinal name order. Deterministic on every start.
    /// </summary>
    /// <exception cref="MigrationException">A namespace name is invalid, or a component namespace is <see cref="Common"/> or repeated.</exception>
    public static IReadOnlyList<string> Order(IEnumerable<string> namespaces, IEnumerable<string> componentNamespaces)
    {
        ArgumentNullException.ThrowIfNull(namespaces);
        ArgumentNullException.ThrowIfNull(componentNamespaces);
        var remaining = new HashSet<string>(namespaces, StringComparer.Ordinal);
        foreach (var ns in remaining)
        {
            if (!IsValid(ns))
                throw new MigrationException($"Migration namespace '{ns}' is not a valid name; use lowercase letters, digits and underscores, starting with a letter.");
        }

        var ordered = new List<string>(remaining.Count);
        if (remaining.Remove(Common))
            ordered.Add(Common);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ns in componentNamespaces)
        {
            if (ns == Common || !seen.Add(ns))
                throw new MigrationException($"Component migration namespace '{ns}' is already taken.");
            if (remaining.Remove(ns))
                ordered.Add(ns);
        }

        ordered.AddRange(remaining.Order(StringComparer.Ordinal));
        return ordered;
    }

    [GeneratedRegex(@"^[a-z][a-z0-9_]*\z")]
    private static partial Regex ValidName();
}
