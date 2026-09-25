using A.Square.InternalSystem.Host;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class LocalDotEnvTests
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    [InlineData("")]
    [InlineData(null)]
    public void Repo_env_file_is_not_loaded_outside_Development(string? environmentName)
    {
        var (directory, key) = CreateEnvFile();
        try
        {
            var applied = LocalDotEnv.ApplyRepoFile(environmentName, directory);

            Assert.False(applied);
            Assert.Null(Environment.GetEnvironmentVariable(key));
        }
        finally
        {
            Cleanup(directory, key);
        }
    }

    [Fact]
    public void Repo_env_file_is_loaded_in_Development()
    {
        var (directory, key) = CreateEnvFile();
        try
        {
            var applied = LocalDotEnv.ApplyRepoFile("Development", directory);

            Assert.True(applied);
            Assert.Equal("loaded", Environment.GetEnvironmentVariable(key));
        }
        finally
        {
            Cleanup(directory, key);
        }
    }

    private static (string Directory, string Key) CreateEnvFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"local-dotenv-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var key = $"LOCAL_DOTENV_PROBE_{Guid.NewGuid():N}";
        File.WriteAllText(Path.Combine(directory, ".env"), $"{key}=loaded{Environment.NewLine}");
        return (directory, key);
    }

    private static void Cleanup(string directory, string key)
    {
        Environment.SetEnvironmentVariable(key, null);
        Directory.Delete(directory, recursive: true);
    }
}
