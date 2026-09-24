using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Activation.ActivateEmployee;
using A.Square.InternalSystem.Identity.Application.Activation.CompleteActivation;
using A.Square.InternalSystem.Identity.Application.Activation.CreateActivation;
using A.Square.InternalSystem.Identity.Application.Activation.ValidateActivation;
using A.Square.InternalSystem.Identity.Application.Authentication.Login;
using A.Square.InternalSystem.Identity.Application.Authentication.Logout;
using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Authorization.AssignRole;
using A.Square.InternalSystem.Identity.Application.Authorization.GetPermissions;
using A.Square.InternalSystem.Identity.Application.Authorization.RemoveRole;
using A.Square.InternalSystem.Identity.Application.Employees.CreateEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.GetEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.ListEmployees;
using A.Square.InternalSystem.Identity.Application.Employees.OffboardEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.ReactivateEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.SuspendEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.UpdateEmployee;
using A.Square.InternalSystem.Identity.Application.MachineClients.AuthenticateMachineClient;
using A.Square.InternalSystem.Identity.Application.MachineClients.AuthorizeMachineClientScope;
using A.Square.InternalSystem.Identity.Application.MachineClients.RevokeCredential;
using A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;
using A.Square.InternalSystem.Identity.Application.Mfa.BeginEnrollment;
using A.Square.InternalSystem.Identity.Application.Mfa.Challenge;
using A.Square.InternalSystem.Identity.Application.Mfa.ConfirmEnrollment;
using A.Square.InternalSystem.Identity.Application.Mfa.DisableMfa;
using A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;
using A.Square.InternalSystem.Identity.Application.Mfa.RegenerateRecoveryCodes;
using A.Square.InternalSystem.Identity.Application.Passwords.ChangePassword;
using A.Square.InternalSystem.Identity.Application.Passwords.RequestPasswordReset;
using A.Square.InternalSystem.Identity.Application.Passwords.ResetPassword;
using A.Square.InternalSystem.Identity.Application.Passwords.SetInitialPassword;
using A.Square.InternalSystem.Identity.Application.Passwords.ValidatePasswordReset;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Sessions.CreateSession;
using A.Square.InternalSystem.Identity.Application.Sessions.EndBrowserSession;
using A.Square.InternalSystem.Identity.Application.Sessions.EstablishBrowserSession;
using A.Square.InternalSystem.Identity.Application.Sessions.RefreshSession;
using A.Square.InternalSystem.Identity.Application.Sessions.RevokeAllSessions;
using A.Square.InternalSystem.Identity.Application.Sessions.RevokeSession;
using A.Square.InternalSystem.Identity.Application.Workers.AuthenticateWorker;
using A.Square.InternalSystem.Identity.Application.Workers.RotateWorkerSecret;
using A.Square.InternalSystem.Identity.Infrastructure.Mfa;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Queries;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Identity.Infrastructure;

public static class IdentityInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddIdentityInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddDataProtection()
            .PersistKeysToFileSystem(ResolveDataProtectionKeysDirectory());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<Pbkdf2PasswordHasher>();
        services.AddSingleton<IPasswordHasher>(provider => provider.GetRequiredService<Pbkdf2PasswordHasher>());
        services.AddSingleton<IMachineClientSecretHasher>(CreateMachineClientSecretHasher);
        services.AddSingleton<SecureTokenGenerator>();
        services.AddSingleton<ISecureTokenGenerator>(provider => provider.GetRequiredService<SecureTokenGenerator>());
        services.AddSingleton<ISessionTokenProvider>(provider => provider.GetRequiredService<SecureTokenGenerator>());
        services.AddSingleton<ITotpProvider, Rfc6238TotpProvider>();
        services.AddSingleton<IMfaSecretProtector, DataProtectionMfaSecretProtector>();
        services.AddSingleton<IWorkerSecretHasher, Sha256WorkerSecretHasher>();
        services.AddSingleton(provider => CreateMfaPendingProofService(provider));
        services.AddSingleton<IMfaPendingProofIssuer>(provider => provider.GetRequiredService<RsaMfaPendingProofService>());
        services.AddSingleton<IMfaPendingProofValidator>(provider => provider.GetRequiredService<RsaMfaPendingProofService>());
        services.AddSingleton<IHumanAccessTokenIssuer>(provider => provider.GetRequiredService<RsaMfaPendingProofService>());
        services.AddSingleton<IHumanAccessTokenValidator>(provider => provider.GetRequiredService<RsaMfaPendingProofService>());
        services.AddSingleton<ISignedProofIssuer>(provider => provider.GetRequiredService<RsaMfaPendingProofService>());
        services.AddSingleton<ISignedProofValidator>(provider => provider.GetRequiredService<RsaMfaPendingProofService>());
        services.AddSingleton<IActivationUrlBuilder, ActivationUrlBuilder>();
        services.AddScoped<IActivationEmailSender, ActivationEmailSender>();
        services.AddSingleton<IPasswordResetUrlBuilder, PasswordResetUrlBuilder>();
        services.AddScoped<IPasswordResetEmailSender, PasswordResetEmailSender>();
        services.AddScoped<IIdentityTransaction, IdentityTransaction>();

        services.AddScoped<IdentityEmployeeSeeder>();
        services.AddScoped<IdentityDevelopmentAdminSeeder>();
        services.AddScoped<IdentityWorkerSeeder>();
        services.AddScoped<IdentityWebsiteBffMachineClientSeeder>();
        services.AddScoped<IEmployeeStore, EmployeeStore>();
        services.AddScoped<IWorkerStore, WorkerStore>();
        services.AddScoped<IEmployeeQueries, EmployeeQueries>();
        services.AddScoped<IEmployeeCredentialStore, EmployeeCredentialStore>();
        services.AddScoped<IEmployeeSessionStore, EmployeeSessionStore>();
        services.AddScoped<IEmployeeActivationStore, EmployeeActivationStore>();
        services.AddScoped<IMfaEnrollmentTokenStore, MfaEnrollmentTokenStore>();
        services.AddScoped<IPasswordResetTokenStore, PasswordResetTokenStore>();
        services.AddScoped<IMfaStore, MfaStore>();
        services.AddScoped<IAuthorizationStore, AuthorizationStore>();
        services.AddScoped<IMachineClientStore, MachineClientStore>();

        services.AddScoped<ICreateEmployee, CreateEmployeeHandler>();
        services.AddScoped<IListEmployees, ListEmployeesHandler>();
        services.AddScoped<IGetEmployee, GetEmployeeHandler>();
        services.AddScoped<IUpdateEmployee, UpdateEmployeeHandler>();
        services.AddScoped<ISuspendEmployee, SuspendEmployeeHandler>();
        services.AddScoped<IReactivateEmployee, ReactivateEmployeeHandler>();
        services.AddScoped<IOffboardEmployee, OffboardEmployeeHandler>();
        services.AddScoped<IVerifyCredentials, VerifyCredentialsHandler>();
        services.AddScoped<ILogin, LoginHandler>();
        services.AddScoped<ILogout, LogoutHandler>();
        services.AddScoped<ICreateActivation, CreateActivationHandler>();
        services.AddScoped<IValidateActivation, ValidateActivationHandler>();
        services.AddScoped<ICompleteActivation, CompleteActivationHandler>();
        services.AddScoped<IActivateEmployee, ActivateEmployeeHandler>();
        services.AddScoped<ISetInitialPassword, SetInitialPasswordHandler>();
        services.AddScoped<IChangePassword, ChangePasswordHandler>();
        services.AddScoped<IRequestPasswordReset, RequestPasswordResetHandler>();
        services.AddScoped<IValidatePasswordReset, ValidatePasswordResetHandler>();
        services.AddScoped<IResetPassword, ResetPasswordHandler>();
        services.AddScoped<IBeginMfaEnrollment, BeginMfaEnrollmentHandler>();
        services.AddScoped<IConfirmMfaEnrollment, ConfirmMfaEnrollmentHandler>();
        services.AddScoped<IValidateMfaEnrollmentToken, ValidateMfaEnrollmentTokenHandler>();
        services.AddScoped<ISetupMfaEnrollment, SetupMfaEnrollmentHandler>();
        services.AddScoped<ICompleteMfaEnrollment, CompleteMfaEnrollmentHandler>();
        services.AddScoped<ICompleteMfaChallenge, CompleteMfaChallengeHandler>();
        services.AddScoped<IEstablishBrowserSession, EstablishBrowserSessionHandler>();
        services.AddScoped<IEndBrowserSession, EndBrowserSessionHandler>();
        services.AddScoped<IDisableMfa, DisableMfaHandler>();
        services.AddScoped<IRegenerateRecoveryCodes, RegenerateRecoveryCodesHandler>();
        services.AddScoped<ICreateSession, CreateSessionHandler>();
        services.AddScoped<IRefreshSession, RefreshSessionHandler>();
        services.AddScoped<IRevokeSession, RevokeSessionHandler>();
        services.AddScoped<IRevokeAllSessions, RevokeAllSessionsHandler>();
        services.AddScoped<IAssignRole, AssignRoleHandler>();
        services.AddScoped<IRemoveRole, RemoveRoleHandler>();
        services.AddScoped<IGetPermissions, GetPermissionsHandler>();
        services.AddScoped<IAuthenticateMachineClient, AuthenticateMachineClientHandler>();
        services.AddScoped<IRotateMachineClientCredential, RotateMachineClientCredentialHandler>();
        services.AddScoped<IRevokeMachineClientCredential, RevokeMachineClientCredentialHandler>();
        services.AddScoped<IAuthorizeMachineClientScope, AuthorizeMachineClientScopeHandler>();
        services.AddScoped<IAuthenticateWorker, AuthenticateWorkerHandler>();
        services.AddScoped<IRotateWorkerSecret, RotateWorkerSecretHandler>();

        return services;
    }

    private static RsaMfaPendingProofService CreateMfaPendingProofService(IServiceProvider services)
    {
        var configuration = services.GetService<IConfiguration>();
        var configuredPrivate = configuration?[MfaPendingProof.PrivateKeyConfigurationKey]
            ?? Environment.GetEnvironmentVariable(MfaPendingProof.PrivateKeyConfigurationKey);
        if (!string.IsNullOrWhiteSpace(configuredPrivate))
        {
            return new RsaMfaPendingProofService(configuredPrivate);
        }

        var (privatePem, publicPem) = MfaPendingProofKeyFiles.TryRead();
        if (string.IsNullOrWhiteSpace(privatePem) || string.IsNullOrWhiteSpace(publicPem))
        {
            throw new InvalidOperationException(
                $"MFA pending proof keys are required at {MfaPendingProof.PrivateKeyRelativePath} and {MfaPendingProof.PublicKeyRelativePath}.");
        }

        return new RsaMfaPendingProofService(privatePem, publicPem);
    }

    private static HmacSha256MachineClientSecretHasher CreateMachineClientSecretHasher(IServiceProvider services)
    {
        var configuration = services.GetService<IConfiguration>();
        var pepper = configuration?[MachineClientSecretPepper.ConfigurationKey]
            ?? Environment.GetEnvironmentVariable(MachineClientSecretPepper.ConfigurationKey);
        if (string.IsNullOrWhiteSpace(pepper))
        {
            var environment = services.GetService<IHostEnvironment>();
            if (environment?.IsDevelopment() == true)
            {
                pepper = MachineClientSecretPepper.DevelopmentDefault;
            }
        }

        if (string.IsNullOrWhiteSpace(pepper))
        {
            throw new InvalidOperationException(
                $"{MachineClientSecretPepper.ConfigurationKey} is required to hash machine client secrets and is not configured.");
        }

        return new HmacSha256MachineClientSecretHasher(pepper);
    }

    private static DirectoryInfo ResolveDataProtectionKeysDirectory()
    {
        // Prefer repo-root keys/ when Host is launched from the repository (win-dev / scripts).
        var candidates = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), "keys", "data-protection"),
            Path.Combine(AppContext.BaseDirectory, "keys", "data-protection"),
        };

        foreach (var candidate in candidates)
        {
            try
            {
                var directory = new DirectoryInfo(candidate);
                directory.Create();
                return directory;
            }
            catch
            {
                // try next
            }
        }

        var fallback = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "a-square-data-protection-keys"));
        fallback.Create();
        return fallback;
    }
}
