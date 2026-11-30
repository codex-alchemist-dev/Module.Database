# Cdax.Database

Provider-neutral database contracts and migration planning for .NET.

- **Packages:** `Cdax.Database.Abstractions` (contracts) and `Cdax.Database` (planner and sources)
- **Targets:** `net11.0` (current stable) and the `net12.0` preview (advisory)
- **Dependencies:** none beyond the .NET base library
- **Licence:** AGPL-3.0-only

The library is pure logic and contracts. It opens no connection and runs no SQL. A provider package implements the contracts below and does the database work.

## What it provides

| Area | Types | Purpose |
|---|---|---|
| Contracts | `IDatabase`, `IMigrationRunner`, `IMigrationSource`, `IChangeNotifier`, `ISqlDialect` | Handle on one database, migration runner, file source, change notifier and SQL dialect that providers implement. |
| Capabilities | `DatabaseCapabilities`, `DatabaseProviderInfo` | Flags a caller checks before it relies on a feature, and the provider's id and version. |
| Files | `MigrationFile`, `MigrationNamespaces` | One `NNNN_name.sql` file with its checksum, and snake_case namespace folders. |
| Planning | `MigrationPlanner` | Plan the files for a run, diff them against recorded history, and report the schema state. |
| Sources | `EmbeddedMigrationSource`, `InMemoryMigrationSource` | Read files embedded in an assembly, or a fixed list for tests. |
| Results | `MigrationResult`, `AppliedMigration`, `SchemaState`, `MigrationOptions` | Outcome of a run, applied files, schema state and runner settings. |
| Errors | `MigrationException`, `MigrationChecksumException`, `SchemaVersionException` | Refusals; the database stays at its last good version. |

## Usage

### Plan a run and diff it against the history

```csharp
using Cdax.Database;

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
```

`Plan` returns the files in apply order: `common` first, then the component namespaces in the order given, then the rest by name. `Diff` returns the files not yet recorded, in that same order, and throws `MigrationChecksumException` when a recorded file was edited. `State` is read-only and returns `Current`, `Behind` or `Ahead`.

### Embed migration files in a provider or application

Put files under `Sql/{namespace}/NNNN_name.sql` in the project, and mark them as embedded resources:

```xml
<ItemGroup>
  <EmbeddedResource Include="Sql\**\*.sql" />
</ItemGroup>
```

```csharp
var source = new EmbeddedMigrationSource(typeof(Program).Assembly);
```

A file whose first line is `-- @no-transaction` runs outside a transaction. Folder names are snake_case, because MSBuild rewrites `-` to `_` in resource names.

## Module boundary

This package has no provider. It does not reference a database driver, and it does not name Postgres or any other product.

- A provider package (for example `Cdax.Database.Postgres`) implements `IDatabase` and `IMigrationRunner`, and supplies an `ISqlDialect` and, when it can, an `IChangeNotifier`.
- Stores take an `IDatabase`, check `Capabilities` before they rely on a feature, and never test the provider's name.
- Each provider keeps its own SQL files in its own folder, named after its id (for example `Sql/postgres/`).

## Design rules

- **Provider-neutral:** no provider package, no SQL text, and no database connection in this library.
- **No Cdax.Core reference:** this module depends only on the .NET base library.
- **Deterministic plans:** the same files and history always give the same plan on every start.
- **Immutable history:** an applied file cannot change. Add a new file instead.

## Build and test

```
dotnet build Module.Database.slnx -c Release
dotnet format Module.Database.slnx --verify-no-changes
dotnet run --project tests/Module.Database.Tests -c Release
```

The solution builds with warnings as errors and generated XML documentation, so every public member needs a doc comment.

## Versioning

SemVer. Pre-1.0 minor versions may change the API. The first release is `0.1.0`.

## Licence

AGPL-3.0-only. Copyright The Bazaar Authors. See `LICENSE`.
