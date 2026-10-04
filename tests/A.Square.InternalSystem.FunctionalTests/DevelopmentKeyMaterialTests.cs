using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// Local key material must not depend on the directory the Host is launched from (Phase 3 Task 2): the key ring and the
/// RSA proof-signing pair are pinned to the repository's <c>keys/</c>, and worker seeds are found by solution file.
/// </summary>
public sealed class DevelopmentKeyMaterialTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"dev-key-material-{Guid.NewGuid():N}");

    public DevelopmentKeyMaterialTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Repository_root_is_found_from_any_nested_directory()
    {
        File.WriteAllText(Path.Combine(_root, IdentityKeyDirectory.SolutionFileName), string.Empty);
        var nested = Directory.CreateDirectory(Path.Combine(_root, "src", "Host", "bin", "Debug")).FullName;

        Assert.Equal(_root, IdentityKeyDirectory.FindRepositoryRoot(nested));
        Assert.Equal(_root, IdentityKeyDirectory.FindRepositoryRoot(Path.Combine(_root, "missing"), nested));
    }

    [Fact]
    public void Repository_root_is_null_without_a_solution_file()
    {
        Assert.Null(IdentityKeyDirectory.FindRepositoryRoot(_root));
    }

    [Fact]
    public void Configured_keys_directory_wins_in_every_environment()
    {
        var configured = Path.Combine(_root, "custom");
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [IdentityKeyDirectory.ConfigurationKey] = configured })
            .Build();

        Assert.Equal(configured, IdentityKeyDirectory.Resolve(configuration, Environment("Production")));
        Assert.Equal(configured, IdentityKeyDirectory.Resolve(configuration, Environment("Development")));
    }

    [Fact]
    public void Development_pins_keys_to_the_repository_root_and_other_environments_do_not()
    {
        var empty = new ConfigurationBuilder().Build();

        var development = IdentityKeyDirectory.Resolve(empty, Environment("Development"));

        Assert.NotNull(development);
        Assert.Equal("keys", Path.GetFileName(development));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(development)!, IdentityKeyDirectory.SolutionFileName)));
        Assert.Null(IdentityKeyDirectory.Resolve(empty, Environment("Production")));
        Assert.Null(IdentityKeyDirectory.Resolve(empty, Environment("Testing")));
    }

    [Fact]
    public void Generated_development_key_pair_signs_and_validates_a_human_access_token()
    {
        var keys = Path.Combine(_root, "keys");

        var (privatePem, publicPem) = MfaPendingProofKeyFiles.GenerateDevelopmentKeyPair(keys);
        var (readPrivate, readPublic) = MfaPendingProofKeyFiles.TryRead(keys);

        Assert.Equal(privatePem, readPrivate);
        Assert.Equal(publicPem, readPublic);
        using var service = new RsaSignedProofService(readPrivate, readPublic);
        var employeeId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var token = ((IHumanAccessTokenIssuer)service).Issue(employeeId, now);
        var validated = ((IHumanAccessTokenValidator)service).Validate(token, now);
        Assert.True(validated.Succeeded);
        Assert.Equal(employeeId, validated.Value!.EmployeeId);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(
                UnixFileMode.UserRead | UnixFileMode.UserWrite,
                File.GetUnixFileMode(Path.Combine(keys, "mfa-pending-proof-private.pem")));
        }
    }

    [Fact]
    public void Key_generation_never_overwrites_an_existing_file()
    {
        var keys = Path.Combine(_root, "keys");
        MfaPendingProofKeyFiles.GenerateDevelopmentKeyPair(keys);
        var before = File.ReadAllText(Path.Combine(keys, "mfa-pending-proof-private.pem"));

        Assert.Throws<InvalidOperationException>(() => MfaPendingProofKeyFiles.GenerateDevelopmentKeyPair(keys));
        Assert.Equal(before, File.ReadAllText(Path.Combine(keys, "mfa-pending-proof-private.pem")));
    }

    [Fact]
    public void Worker_seeds_are_found_from_a_content_root_that_is_not_the_project_folder()
    {
        File.WriteAllText(Path.Combine(_root, IdentityKeyDirectory.SolutionFileName), string.Empty);
        var worker = Directory.CreateDirectory(Path.Combine(
            _root, "infrastructure", "cloudflare", "zero-trust-environment", "human-identity", "worker")).FullName;
        File.WriteAllText(Path.Combine(worker, ".dev.vars"), "WORKER_NAME=identity-worker\nWORKER_SECRET_KEY=abc123\n");
        var elsewhere = Directory.CreateDirectory(Path.Combine(_root, "some", "other", "cwd")).FullName;

        var seeds = DevelopmentWorkerEnvironment.LoadWorkers(elsewhere);

        var seed = Assert.Single(seeds);
        Assert.Equal("identity-worker", seed.Name);
        Assert.Equal("abc123", seed.Secret);
    }

    private static IHostEnvironment Environment(string name) => new StubEnvironment(name);

    private sealed class StubEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
