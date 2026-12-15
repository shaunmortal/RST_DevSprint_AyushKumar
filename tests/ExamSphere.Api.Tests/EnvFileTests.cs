using ExamSphere.Api.Configuration;

namespace ExamSphere.Api.Tests;

public sealed class EnvFileTests : IDisposable
{
    // Unique names so these tests never touch real settings.
    private readonly string _prefix = $"ES_TEST_{Guid.NewGuid():N}_";
    private readonly string _path = Path.GetTempFileName();

    [Fact]
    public void Load_ReadsValues_SkipsCommentsAndStripsQuotes()
    {
        File.WriteAllLines(
            _path,
            ["# a comment", "", $"{_prefix}PLAIN=hello", $"{_prefix}QUOTED=\"with spaces\"", $"{_prefix}EQUALS=a=b"]
        );

        EnvFile.Load(_path);

        Assert.Equal("hello", Environment.GetEnvironmentVariable($"{_prefix}PLAIN"));
        Assert.Equal("with spaces", Environment.GetEnvironmentVariable($"{_prefix}QUOTED"));
        Assert.Equal("a=b", Environment.GetEnvironmentVariable($"{_prefix}EQUALS"));
    }

    [Fact]
    public void Load_DoesNotOverrideVariablesThatAreAlreadySet()
    {
        Environment.SetEnvironmentVariable($"{_prefix}EXISTING", "from-shell");
        File.WriteAllText(_path, $"{_prefix}EXISTING=from-file");

        EnvFile.Load(_path);

        Assert.Equal("from-shell", Environment.GetEnvironmentVariable($"{_prefix}EXISTING"));
    }

    [Fact]
    public void Load_IgnoresAMissingFile()
    {
        var exception = Record.Exception(() => EnvFile.Load(Path.Combine(_path, "missing.env")));

        Assert.Null(exception);
    }

    public void Dispose()
    {
        File.Delete(_path);
        foreach (var name in new[] { "PLAIN", "QUOTED", "EQUALS", "EXISTING" })
        {
            Environment.SetEnvironmentVariable(_prefix + name, null);
        }
    }
}
