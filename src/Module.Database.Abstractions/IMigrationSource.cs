namespace Cdax.Database;

/// <summary>Where migration files come from. A namespace is one folder: a shared one, a provider folder, or a component's own.</summary>
public interface IMigrationSource
{
    /// <summary>Names of the namespace folders that hold at least one file, in any order.</summary>
    IReadOnlyList<string> Namespaces();

    /// <summary>Files of one namespace, in any order. Empty when the namespace does not exist.</summary>
    IReadOnlyList<MigrationFile> Load(string ns);
}
