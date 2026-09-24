using System.Security.Cryptography;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.MachineClients.AuthenticateMachineClient;
using A.Square.InternalSystem.Identity.Application.MachineClients.AuthorizeMachineClientScope;
using A.Square.InternalSystem.Identity.Application.MachineClients.RevokeCredential;
using A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Organization.Infrastructure;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class IdentityMachineClientTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string Pepper = "integration-test-machine-client-secret-pepper";

    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Authenticate_machine_client_succeeds_and_returns_no_scopes()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        const string clientId = "partner-service-a";
        const string secret = "correct-machine-secret";

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IMachineClientSecretHasher>();
            var now = DateTimeOffset.UtcNow;
            var machineClientId = Guid.NewGuid();
            database.Set<MachineClient>().Add(new MachineClient
            {
                Id = machineClientId,
                ClientId = clientId,
                Name = "Partner Service A",
                Status = MachineClientStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
            });
            database.Set<MachineClientCredential>().Add(new MachineClientCredential
            {
                Id = Guid.NewGuid(),
                MachineClientId = machineClientId,
                SecretHash = hasher.Hash(secret),
                CreatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateMachineClient>();

            var success = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(clientId, secret),
                cancellationToken);
            Assert.True(success.Succeeded);
            Assert.Equal(clientId, success.Value!.ClientId);
            Assert.Equal("Partner Service A", success.Value.Name);

            var wrongSecret = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(clientId, "wrong-secret"),
                cancellationToken);
            Assert.False(wrongSecret.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidCredentials, wrongSecret.Error!.Code);

            var unknownClient = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand("unknown-client", secret),
                cancellationToken);
            Assert.False(unknownClient.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidCredentials, unknownClient.Error!.Code);

            var missingHeaders = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(string.Empty, string.Empty),
                cancellationToken);
            Assert.False(missingHeaders.Succeeded);
            Assert.Equal(IdentityErrorCodes.Unauthorized, missingHeaders.Error!.Code);
        }
    }

    [Fact]
    public async Task Authenticate_machine_client_fails_when_disabled_or_all_credentials_revoked()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        const string disabledClientId = "disabled-client";
        const string revokedClientId = "revoked-client";
        const string secret = "some-machine-secret";

        Guid revokedClientCredentialClientId;
        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IMachineClientSecretHasher>();
            var now = DateTimeOffset.UtcNow;

            var disabledId = Guid.NewGuid();
            database.Set<MachineClient>().Add(new MachineClient
            {
                Id = disabledId,
                ClientId = disabledClientId,
                Name = "Disabled Client",
                Status = MachineClientStatus.Disabled,
                CreatedAt = now,
                UpdatedAt = now,
                DisabledAt = now,
            });
            database.Set<MachineClientCredential>().Add(new MachineClientCredential
            {
                Id = Guid.NewGuid(),
                MachineClientId = disabledId,
                SecretHash = hasher.Hash(secret),
                CreatedAt = now,
            });

            revokedClientCredentialClientId = Guid.NewGuid();
            database.Set<MachineClient>().Add(new MachineClient
            {
                Id = revokedClientCredentialClientId,
                ClientId = revokedClientId,
                Name = "Revoked Credential Client",
                Status = MachineClientStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
            });
            database.Set<MachineClientCredential>().Add(new MachineClientCredential
            {
                Id = Guid.NewGuid(),
                MachineClientId = revokedClientCredentialClientId,
                SecretHash = hasher.Hash(secret),
                CreatedAt = now,
                RevokedAt = now,
            });

            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateMachineClient>();

            var disabled = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(disabledClientId, secret),
                cancellationToken);
            Assert.False(disabled.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidCredentials, disabled.Error!.Code);

            var revoked = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(revokedClientId, secret),
                cancellationToken);
            Assert.False(revoked.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidCredentials, revoked.Error!.Code);
        }
    }

    [Fact]
    public async Task Rotate_machine_client_credential_revokes_previous_and_issues_new_secret()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        const string clientId = "rotate-client";
        const string originalSecret = "rotate-original-secret";

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IMachineClientSecretHasher>();
            var now = DateTimeOffset.UtcNow;
            database.Set<MachineClient>().Add(new MachineClient
            {
                Id = Guid.NewGuid(),
                ClientId = clientId,
                Name = "Rotate Client",
                Status = MachineClientStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);

            var machineClient = await database.Set<MachineClient>()
                .SingleAsync(candidate => candidate.ClientId == clientId, cancellationToken);
            database.Set<MachineClientCredential>().Add(new MachineClientCredential
            {
                Id = Guid.NewGuid(),
                MachineClientId = machineClient.Id,
                SecretHash = hasher.Hash(originalSecret),
                CreatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        string rotatedSecret;
        await using (var scope = provider.CreateAsyncScope())
        {
            var rotate = scope.ServiceProvider.GetRequiredService<IRotateMachineClientCredential>();
            var result = await rotate.ExecuteAsync(new RotateMachineClientCredentialCommand(clientId), cancellationToken);
            Assert.True(result.Succeeded);
            rotatedSecret = result.Value!.Secret;
            Assert.NotEqual(originalSecret, rotatedSecret);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var client = await database.Set<MachineClient>().SingleAsync(candidate => candidate.ClientId == clientId, cancellationToken);
            var audit = await database.SharedAuditEvents.SingleAsync(cancellationToken);
            Assert.Equal(IdentityAuditCodes.MachineClientCredentialRotated, audit.ActionCode);
            Assert.Equal(SharedAuditActorKinds.MachineClient, audit.ActorKind);
            Assert.Null(audit.ActorEmployeeId);
            Assert.Equal(client.Id, audit.ActorSubjectId);
            Assert.Equal(IdentityAuditCodes.MachineClientCredentialResourceType, audit.ResourceType);
            Assert.DoesNotContain(rotatedSecret, audit.AfterSnapshot ?? string.Empty, StringComparison.Ordinal);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateMachineClient>();

            var withOriginal = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(clientId, originalSecret),
                cancellationToken);
            Assert.False(withOriginal.Succeeded);

            var withRotated = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(clientId, rotatedSecret),
                cancellationToken);
            Assert.True(withRotated.Succeeded);
        }
    }

    [Fact]
    public async Task Revoke_machine_client_credential_prevents_further_authentication()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        const string clientId = "revoke-client";
        const string secret = "revoke-client-secret";
        Guid credentialId;

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IMachineClientSecretHasher>();
            var now = DateTimeOffset.UtcNow;
            var machineClientId = Guid.NewGuid();
            database.Set<MachineClient>().Add(new MachineClient
            {
                Id = machineClientId,
                ClientId = clientId,
                Name = "Revoke Client",
                Status = MachineClientStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
            });
            credentialId = Guid.NewGuid();
            database.Set<MachineClientCredential>().Add(new MachineClientCredential
            {
                Id = credentialId,
                MachineClientId = machineClientId,
                SecretHash = hasher.Hash(secret),
                CreatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateMachineClient>();
            Assert.True((await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(clientId, secret),
                cancellationToken)).Succeeded);

            var revoke = scope.ServiceProvider.GetRequiredService<IRevokeMachineClientCredential>();
            var revoked = await revoke.ExecuteAsync(new RevokeMachineClientCredentialCommand(credentialId), cancellationToken);
            Assert.True(revoked.Succeeded);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateMachineClient>();
            var afterRevoke = await authenticate.ExecuteAsync(
                new AuthenticateMachineClientCommand(clientId, secret),
                cancellationToken);
            Assert.False(afterRevoke.Succeeded);
        }
    }

    [Fact]
    public async Task Authorize_machine_client_scope_checks_granted_scopes_only_for_that_client()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var grantedClientId = Guid.NewGuid();
        var otherClientId = Guid.NewGuid();

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var now = DateTimeOffset.UtcNow;

            database.Set<MachineClient>().Add(new MachineClient
            {
                Id = grantedClientId,
                ClientId = "scoped-client",
                Name = "Scoped Client",
                Status = MachineClientStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
            });
            database.Set<MachineClient>().Add(new MachineClient
            {
                Id = otherClientId,
                ClientId = "other-client",
                Name = "Other Client",
                Status = MachineClientStatus.Active,
                CreatedAt = now,
                UpdatedAt = now,
            });
            database.Set<MachineClientScope>().Add(new MachineClientScope
            {
                Id = Guid.NewGuid(),
                MachineClientId = grantedClientId,
                Scope = "departments:read",
                GrantedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authorize = scope.ServiceProvider.GetRequiredService<IAuthorizeMachineClientScope>();

            Assert.True(await authorize.ExecuteAsync(grantedClientId, "departments:read", cancellationToken));
            Assert.False(await authorize.ExecuteAsync(grantedClientId, "careers:read", cancellationToken));
            Assert.False(await authorize.ExecuteAsync(otherClientId, "departments:read", cancellationToken));
        }
    }

    private ServiceCollection CreateIdentityServices()
    {
        var services = new ServiceCollection();
        foreach (var contributor in InternalModelConfigurationCatalog.CreateApprovedContributors())
        {
            services.AddSingleton<IInternalModelConfigurationContributor>(contributor);
        }

        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [MfaPendingProof.PrivateKeyConfigurationKey] = CreatePrivateKeyPem(),
                [MachineClientSecretPepper.ConfigurationKey] = Pepper,
            })
            .Build());
        services.AddDbContext<InternalSystemDbContext>(options =>
            options.UseNpgsql(_testDatabase.ConnectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            }));
        services.AddScoped<IInternalSystemDbSession>(serviceProvider =>
            serviceProvider.GetRequiredService<InternalSystemDbContext>());
        services.AddOrganizationInfrastructure();
        services.AddScoped<ISharedAuditEventWriter, SharedAuditEventWriter>();
        services.AddScoped<IIdentityAuditWriter, DatabaseIdentityAuditWriter>();
        services.AddIdentityInfrastructure();
        return services;
    }

    private static string CreatePrivateKeyPem()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }
}
