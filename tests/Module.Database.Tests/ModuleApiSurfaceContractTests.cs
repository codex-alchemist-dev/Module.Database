using System.Reflection;
using Cdax.Database;
using Cdax.Testing.ModuleContracts;

namespace Cdax.Database.Tests;

/// <summary>The Module.Database.Abstractions public API contract (doc 49 section 8).</summary>
public sealed class DatabaseAbstractionsApiContract : ModuleApiSurfaceContractTests
{
    protected override Assembly ModuleAssembly => typeof(MigrationResult).Assembly;

    protected override ModuleApiVersion ApiVersion => new(1, 0, 0);

    protected override string SnapshotPath => ModuleContractPaths.ApiSnapshot("Module.Database.Abstractions");
}
