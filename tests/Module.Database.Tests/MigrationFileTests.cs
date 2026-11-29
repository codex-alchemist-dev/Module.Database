using Cdax.Database;

namespace Cdax.Database.Tests;

public sealed class MigrationFileTests
{
    [Theory]
    [InlineData("0001_create_widgets.sql", 1, "create_widgets")]
    [InlineData("0042_a.sql", 42, "a")]
    [InlineData("9999_x_y_z.sql", 9999, "x_y_z")]
    public void TryParseFileNameAcceptsTheConvention(string fileName, int version, string name)
    {
        var parsed = MigrationFile.TryParseFileName(fileName, out var actualVersion, out var actualName);

        Assert.True(parsed);
        Assert.Equal(version, actualVersion);
        Assert.Equal(name, actualName);
    }

    [Theory]
    [InlineData("create.sql")]
    [InlineData("1_create.sql")]
    [InlineData("0001.sql")]
    [InlineData("0001_.sql")]
    [InlineData("00a1_create.sql")]
    [InlineData("0001-create.sql")]
    [InlineData("0001_create.txt")]
    [InlineData("0001_create")]
    [InlineData("")]
    public void TryParseFileNameRejectsOtherNames(string fileName)
    {
        var parsed = MigrationFile.TryParseFileName(fileName, out var version, out var name);

        Assert.False(parsed);
        Assert.Equal(0, version);
        Assert.Equal("", name);
    }

    [Fact]
    public void TryParseFileNameRejectsNull()
    {
        Assert.False(MigrationFile.TryParseFileName(null!, out _, out _));
    }

    [Fact]
    public void ChecksumIsTheSameForCrlfAndLf()
    {
        var lf = new MigrationFile("common", 1, "a", "CREATE TABLE a (id int);\nSELECT 1;\n");
        var crlf = new MigrationFile("common", 1, "a", "CREATE TABLE a (id int);\r\nSELECT 1;\r\n");

        Assert.Equal(lf.Checksum, crlf.Checksum);
    }

    [Fact]
    public void ChecksumChangesWhenTheTextChanges()
    {
        var before = new MigrationFile("common", 1, "a", "SELECT 1;\n");
        var after = new MigrationFile("common", 1, "a", "SELECT 2;\n");

        Assert.NotEqual(before.Checksum, after.Checksum);
    }

    [Fact]
    public void ChecksumIsLowercaseSha256Hex()
    {
        var file = new MigrationFile("common", 1, "a", "SELECT 1;");

        Assert.Matches("^[0-9a-f]{64}$", file.Checksum);
        Assert.Equal(file.Checksum, MigrationFile.ComputeChecksum("SELECT 1;"));
    }

    [Fact]
    public void ComputeChecksumRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => MigrationFile.ComputeChecksum(null!));
    }

    [Fact]
    public void NoTransactionMarkerOnFirstLineIsRecognised()
    {
        var lf = new MigrationFile("common", 2, "index", "-- @no-transaction\nCREATE INDEX CONCURRENTLY i ON t (id);\n");
        var crlf = new MigrationFile("common", 2, "index", "-- @no-transaction\r\nCREATE INDEX CONCURRENTLY i ON t (id);\r\n");

        Assert.True(lf.NoTransaction);
        Assert.True(crlf.NoTransaction);
    }

    [Fact]
    public void NoTransactionMarkerOnAnyOtherLineIsIgnored()
    {
        var second = new MigrationFile("common", 2, "index", "SELECT 1;\n-- @no-transaction\n");
        var inline = new MigrationFile("common", 2, "index", "SELECT 1; -- @no-transaction\n");

        Assert.False(second.NoTransaction);
        Assert.False(inline.NoTransaction);
    }

    [Fact]
    public void FileWithoutTheMarkerRunsInATransaction()
    {
        Assert.False(new MigrationFile("common", 1, "a", "CREATE TABLE a (id int);").NoTransaction);
    }

    [Fact]
    public void RecordsCompareByValue()
    {
        var a = new MigrationFile("common", 1, "a", "SELECT 1;");
        var b = new MigrationFile("common", 1, "a", "SELECT 1;");

        Assert.Equal(a, b);
    }
}

public class MigrationFileDigitTests
{
    [Theory]
    [InlineData("+001_x.sql")]
    [InlineData("-001_x.sql")]
    [InlineData(" 001_x.sql")]
    public void SignOrSpaceInVersionIsRefused(string name) => Assert.False(MigrationFile.TryParseFileName(name, out _, out _));

    [Fact]
    public void TrailingNewlineIsNotAValidNamespace() => Assert.False(MigrationNamespaces.IsValid("common\n"));

    [Fact]
    public void DiffLeavesSkippedFilesOutOfPending()
    {
        var plan = new[] { new MigrationFile("common", 1, "a", "select 1;"), new MigrationFile("billing", 1, "b", "select 2;") };
        var pending = MigrationPlanner.Diff(plan, new Dictionary<(string, int), string>(), throwIfAhead: true, new HashSet<string> { "billing" });
        Assert.Single(pending);
        Assert.Equal("common", pending[0].Namespace);
    }
}
