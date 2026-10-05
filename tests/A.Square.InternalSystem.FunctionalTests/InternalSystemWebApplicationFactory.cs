using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Careers.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Email;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement.Seeding;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class InternalSystemWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string WorkerName = "identity-worker";
    public const string WorkerSecret = "functional-test-worker-secret-key";
    public const string MfaWorkerName = "mfa-worker";
    public const string MfaWorkerSecret = "functional-test-mfa-worker-secret-key";
    public const string MachineIdentityWorkerName = "machine-identity-worker";
    public const string MachineIdentityWorkerSecret = "functional-test-machine-identity-worker-secret-key";
    public const string MachineClientSecretPepperValue = "functional-test-machine-client-secret-pepper";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("a_square_internal_functional_tests")
        .WithUsername("postgres")
        .WithPassword("testcontainers-only")
        .Build();

    private readonly SemaphoreSlim _seedGate = new(1, 1);
    private bool _identitySeeded;
    private bool _schemaMigrated;
    private bool _websiteContentSeeded;

    // The "Testing" environment is not Development, so Program.cs's PostConfigureOptions<KeyManagementOptions>
    // requires a Data Protection certificate (D-038) the same way it does in Production. This is a throwaway
    // cert generated per factory instance, never committed, matching how SignedProofTests.CreatePrivateKeyPem
    // already generates throwaway key material for MfaPendingProof.PrivateKeyConfigurationKey.
    internal const string DataProtectionCertificatePassword = "functional-test-cert-password";
    private readonly string _dataProtectionCertificatePath = CreateDataProtectionTestCertificateFile();

    /// <summary>Every e-mail the host would send is captured here instead of reaching Resend.</summary>
    public RecordingEmailSender Emails { get; } = new();

    /// <summary>
    /// Process-local object store used instead of Backblaze B2 so uploads round-trip without real credentials.
    /// </summary>
    public InMemoryFileObjectStore ObjectStore { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync(TestContext.Current.CancellationToken);
        await MigrateStandaloneAsync(TestContext.Current.CancellationToken);
        _schemaMigrated = true;
    }

    public async Task EnsureSchemaMigratedAsync(CancellationToken cancellationToken)
    {
        await _seedGate.WaitAsync(cancellationToken);
        try
        {
            if (_schemaMigrated)
            {
                return;
            }

            await MigrateStandaloneAsync(cancellationToken);
            _schemaMigrated = true;
        }
        finally
        {
            _seedGate.Release();
        }
    }

    private async Task MigrateStandaloneAsync(CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql(_container.GetConnectionString(), npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            })
            .Options;

        await using var context = new InternalSystemDbContext(
            options,
            InternalModelConfigurationCatalog.CreateApprovedContributors());
        await context.Database.MigrateAsync(cancellationToken);
    }

    public async Task EnsureIdentitySeedAsync(CancellationToken cancellationToken)
    {
        await EnsureSchemaMigratedAsync(cancellationToken);
        await _seedGate.WaitAsync(cancellationToken);
        try
        {
            if (_identitySeeded)
            {
                return;
            }

            await using var scope = Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IdentityWorkerSeeder>()
                .SeedAsync(
                    [
                        new IdentityWorkerSeed(WorkerName, WorkerSecret),
                        new IdentityWorkerSeed(MfaWorkerName, MfaWorkerSecret),
                        new IdentityWorkerSeed(MachineIdentityWorkerName, MachineIdentityWorkerSecret),
                    ],
                    cancellationToken);
            await scope.ServiceProvider.GetRequiredService<IdentityEmployeeSeeder>()
                .SeedAsync(cancellationToken);
            _identitySeeded = true;
        }
        finally
        {
            _seedGate.Release();
        }
    }

    public async Task EnsureWebsiteContentSeedAsync(CancellationToken cancellationToken)
    {
        await EnsureSchemaMigratedAsync(cancellationToken);
        await _seedGate.WaitAsync(cancellationToken);
        try
        {
            if (_websiteContentSeeded)
            {
                return;
            }

            await using var scope = Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<WebsitePublishedContentDevelopmentSeeder>()
                .SeedAsync(cancellationToken);
            await scope.ServiceProvider.GetRequiredService<ServicesDevelopmentSeeder>()
                .SeedAsync(cancellationToken);
            await scope.ServiceProvider.GetRequiredService<CareersDevelopmentSeeder>()
                .SeedAsync(cancellationToken);
            _websiteContentSeeded = true;
        }
        finally
        {
            _seedGate.Release();
        }
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeContainerAndFactoryAsync());

    public WebApplicationFactory<Program> WithVerifiedIdentity(string provider, string? tenantId, string subjectId)
    {
        var employeeSubject = ToEmployeeSubject(provider, tenantId, subjectId);
        return WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IExternalRequestIdentityAccessor>();
                services.AddSingleton<IExternalRequestIdentityAccessor>(
                    new VerifiedExternalRequestIdentityAccessor(provider, tenantId, employeeSubject));
            }));
    }

    /// <summary>
    /// The request identity's subject is <c>employees.id</c> (D-035), and the resolver reads it directly. Tests written
    /// before that seeded an <c>employee_identity_links</c> row with an arbitrary subject and authenticated with it. This
    /// maps such a legacy subject to the employee it was linked to, once, when the client is built (never on the request
    /// path). A subject with no link is passed through unchanged, so an employee id works as it is and anything else
    /// resolves to nobody. New tests should pass the employee id (or use a real token) and need no link at all.
    /// </summary>
    private string ToEmployeeSubject(string provider, string? tenantId, string subjectId)
    {
        using var scope = Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var employeeId = database.EmployeeIdentityLinks
            .AsNoTracking()
            .Where(link =>
                link.UnlinkedAt == null &&
                link.IdentityProvider == provider &&
                link.TenantId == tenantId &&
                link.SubjectId == subjectId)
            .Select(link => (Guid?)link.EmployeeId)
            .SingleOrDefault();
        return employeeId?.ToString("D") ?? subjectId;
    }

    /// <summary>
    /// Same verified-identity override as <see cref="WithVerifiedIdentity"/>, plus a recording decorator around
    /// <see cref="IProfileUpdateService"/>. Target-loading mutators (<c>UpdateSelfAsync</c>/<c>UpdateAsCeoAsync</c>)
    /// increment <see cref="ProfileUpdateCallRecorder.TargetMutatingCalls"/>; Denied-only recording increments
    /// <see cref="ProfileUpdateCallRecorder.DeniedCalls"/>. Proves auth-before-load without production test hooks.
    /// </summary>
    public (WebApplicationFactory<Program> Factory, ProfileUpdateCallRecorder Recorder) WithVerifiedIdentityAndUpdateRecorder(
        string provider,
        string? tenantId,
        string subjectId)
    {
        var recorder = new ProfileUpdateCallRecorder();
        var employeeSubject = ToEmployeeSubject(provider, tenantId, subjectId);
        var factory = WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IExternalRequestIdentityAccessor>();
                services.AddSingleton<IExternalRequestIdentityAccessor>(
                    new VerifiedExternalRequestIdentityAccessor(provider, tenantId, employeeSubject));
                services.AddSingleton(recorder);
                services.RemoveAll<IProfileUpdateService>();
                services.AddScoped<DatabaseProfileUpdateService>();
                services.AddScoped<IProfileUpdateService>(sp =>
                    new RecordingProfileUpdateService(
                        sp.GetRequiredService<DatabaseProfileUpdateService>(),
                        sp.GetRequiredService<ProfileUpdateCallRecorder>()));
            }));
        return (factory, recorder);
    }

    /// <summary>
    /// Every test client behaves like the frontend API client: it sends the CSRF header (D-037).
    /// Tests that exercise the CSRF check remove it explicitly.
    /// </summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Add("X-Requested-With", "fetch");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            // Runtime intake gate: tests open channels per host through TestIntake:* (see IntakeTestSupport).
            services.RemoveAll<IWebsiteIntakeGate>();
            services.AddScoped<IWebsiteIntakeGate, ConfigurationIntakeGate>();
            // Replace Backblaze B2 with an in-process store so avatar/file/chat/submission tests do not need
            // real B2 credentials. Production composition still validates B2 keys at Host startup.
            services.RemoveAll<IFileObjectStore>();
            services.AddSingleton<IFileObjectStore>(ObjectStore);
        });
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:InternalDatabase"] = _container.GetConnectionString(),
                [IdentityWorkerSeeder.NameConfigurationKey] = WorkerName,
                [IdentityWorkerSeeder.SecretConfigurationKey] = WorkerSecret,
                [MfaPendingProof.PrivateKeyConfigurationKey] = SignedProofTests.CreatePrivateKeyPem(),
                [MachineClientSecretPepper.ConfigurationKey] = MachineClientSecretPepperValue,
                [DataProtectionCertificate.PathConfigurationKey] = _dataProtectionCertificatePath,
                [DataProtectionCertificate.PasswordConfigurationKey] = DataProtectionCertificatePassword,
                ["Resend:ApiKey"] = "functional-test-resend-api-key",
                ["Resend:FromEmail"] = "noreply@a-square.org",
                ["Resend:FromName"] = "A Square Tests",
                ["TestIntake:Careers"] = "false",
                ["TestIntake:ServiceRequests"] = "false",
                ["TestIntake:MeetingBookings"] = "false",
                ["Submissions:Workers:Enabled"] = "false",
                // Tests post several submissions per host from one (unknown) address: keep the public limit out of the way.
                ["Submissions:RateLimiting:PermitLimit"] = "1000",
                ["FileStorage:ContainerName"] = "internal-files",
                // Placeholders satisfy ValidateOnStart; the in-memory IFileObjectStore above is what tests use.
                ["FileStorage:BackblazeB2:KeyId"] = "functional-test-key-id",
                ["FileStorage:BackblazeB2:ApplicationKey"] = "functional-test-application-key",
                ["FileStorage:BackblazeB2:BucketName"] = "functional-test-bucket",
                ["FileStorage:BackblazeB2:Endpoint"] = "s3.us-west-002.backblazeb2.com",
                ["FileStorage:BackblazeB2:Region"] = "us-west-002",
            }));
    }

    private async Task DisposeContainerAndFactoryAsync()
    {
        await _container.DisposeAsync();
        await base.DisposeAsync();
        try
        {
            File.Delete(_dataProtectionCertificatePath);
        }
        catch (IOException)
        {
            // Best-effort: a leaked temp file here does not affect test correctness.
        }
    }

    /// <summary>
    /// Also used directly by <see cref="HostFoundationTests"/>, which builds its own minimal
    /// <c>WebApplicationFactory</c> (a different Testing-environment host, not this shared factory) and so needs
    /// its own copy of this certificate to satisfy the same Program.cs requirement.
    /// </summary>
    internal static string CreateDataProtectionTestCertificateFile()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=asquare-functional-tests-data-protection",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddDays(1));

        var path = Path.Combine(Path.GetTempPath(), $"asquare-functional-tests-dp-{Guid.NewGuid():N}.pfx");
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, DataProtectionCertificatePassword));
        return path;
    }
}

public sealed class RecordingEmailSender : IEmailSender
{
    private readonly List<EmailMessage> _sent = [];
    private readonly HashSet<string> _failing = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<EmailMessage> SentTo(string toEmail)
    {
        lock (_sent)
        {
            return _sent.Where(message => string.Equals(message.ToEmail, toEmail, StringComparison.OrdinalIgnoreCase)).ToArray();
        }
    }

    public void FailFor(string toEmail)
    {
        lock (_sent)
        {
            _failing.Add(toEmail);
        }
    }

    public void StopFailing(string toEmail)
    {
        lock (_sent)
        {
            _failing.Remove(toEmail);
        }
    }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        lock (_sent)
        {
            if (_failing.Contains(message.ToEmail))
            {
                throw new InvalidOperationException("Simulated e-mail provider outage.");
            }

            _sent.Add(message);
        }

        return Task.CompletedTask;
    }
}

internal sealed class VerifiedExternalRequestIdentityAccessor(
    string provider,
    string? tenantId,
    string subjectId) : IExternalRequestIdentityAccessor
{
    public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(new ExternalRequestIdentity(true, provider, tenantId, subjectId));
}

/// <summary>
/// Counts profile update-service entry points. Target-mutating methods load the profile; Denied does not.
/// </summary>
public sealed class ProfileUpdateCallRecorder
{
    private int _targetMutatingCalls;
    private int _deniedCalls;

    public int TargetMutatingCalls => Volatile.Read(ref _targetMutatingCalls);

    public int DeniedCalls => Volatile.Read(ref _deniedCalls);

    public void MarkTargetMutating() => Interlocked.Increment(ref _targetMutatingCalls);

    public void MarkDenied() => Interlocked.Increment(ref _deniedCalls);
}

internal sealed class RecordingProfileUpdateService(
    IProfileUpdateService inner,
    ProfileUpdateCallRecorder recorder) : IProfileUpdateService
{
    public Task<ProfileUpdateResult> UpdateSelfAsync(
        Guid callerEmployeeId,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken = default)
    {
        recorder.MarkTargetMutating();
        return inner.UpdateSelfAsync(callerEmployeeId, patch, cancellationToken);
    }

    public Task<ProfileUpdateResult> UpdateAsCeoAsync(
        Guid callerEmployeeId,
        Guid targetEmployeeId,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken = default)
    {
        recorder.MarkTargetMutating();
        return inner.UpdateAsCeoAsync(callerEmployeeId, targetEmployeeId, patch, cancellationToken);
    }

    public Task<ProfileUpdateResult> RecordUnauthorizedCrossEditAsync(
        Guid actorEmployeeId,
        Guid opaqueResourceId,
        CancellationToken cancellationToken = default)
    {
        recorder.MarkDenied();
        return inner.RecordUnauthorizedCrossEditAsync(actorEmployeeId, opaqueResourceId, cancellationToken);
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HostCollection : ICollectionFixture<InternalSystemWebApplicationFactory>
{
    public const string Name = "Host foundation";
}
