using Cdax.Database;

namespace Cdax.Database.Tests;

public sealed class MigrationNamespacesTests
{
    [Theory]
    [InlineData("common")]
    [InlineData("linux")]
    [InlineData("example_db2")]
    [InlineData("a")]
    public void SnakeCaseNamesAreValid(string name)
    {
        Assert.True(MigrationNamespaces.IsValid(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Common")]
    [InlineData("1abc")]
    [InlineData("_x")]
    [InlineData("my-ns")]
    [InlineData("a b")]
    [InlineData("a.b")]
    public void OtherNamesAreInvalid(string name)
    {
        Assert.False(MigrationNamespaces.IsValid(name));
    }

    [Fact]
    public void OrderPutsCommonFirstThenComponentsInGivenOrderThenOthersByName()
    {
        string[] namespaces = ["linux", "zeta", "common", "alpha", "billing", "beta"];

        var ordered = MigrationNamespaces.Order(namespaces, ["billing", "beta"]);

        Assert.Equal(["common", "billing", "beta", "alpha", "linux", "zeta"], ordered);
    }

    [Fact]
    public void OrderHonoursTheComponentListNotTheNameOrder()
    {
        string[] namespaces = ["alpha", "beta", "zeta"];

        var ordered = MigrationNamespaces.Order(namespaces, ["zeta", "alpha"]);

        Assert.Equal(["zeta", "alpha", "beta"], ordered);
    }

    [Fact]
    public void OrderIgnoresComponentsThatHaveNoFolder()
    {
        var ordered = MigrationNamespaces.Order(["common", "linux"], ["missing_component"]);

        Assert.Equal(["common", "linux"], ordered);
    }

    [Fact]
    public void OrderWithoutCommonKeepsEverythingElse()
    {
        var ordered = MigrationNamespaces.Order(["b", "a"], ["b"]);

        Assert.Equal(["b", "a"], ordered);
    }

    [Fact]
    public void OrderRejectsAnInvalidNamespaceName()
    {
        var error = Assert.Throws<MigrationException>(() => MigrationNamespaces.Order(["common", "Bad"], []));

        Assert.Contains("'Bad'", error.Message);
    }

    [Fact]
    public void OrderRejectsAnInvalidNameEvenWhenItIsAComponent()
    {
        Assert.Throws<MigrationException>(() => MigrationNamespaces.Order(["common", "bad-name"], ["bad-name"]));
    }

    [Fact]
    public void OrderRejectsCommonAsAComponent()
    {
        Assert.Throws<MigrationException>(() => MigrationNamespaces.Order(["common"], ["common"]));
    }

    [Fact]
    public void OrderRejectsADuplicateComponent()
    {
        var error = Assert.Throws<MigrationException>(() => MigrationNamespaces.Order(["alpha"], ["alpha", "alpha"]));

        Assert.Contains("'alpha'", error.Message);
    }

    [Fact]
    public void OrderRejectsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() => MigrationNamespaces.Order(null!, []));
        Assert.Throws<ArgumentNullException>(() => MigrationNamespaces.Order([], null!));
    }
}
