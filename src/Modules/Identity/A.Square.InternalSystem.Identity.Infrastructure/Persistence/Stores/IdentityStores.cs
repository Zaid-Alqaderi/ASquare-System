using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Activation;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Identity.Domain.PasswordReset;
using A.Square.InternalSystem.Identity.Domain.Sessions;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Stores;

internal sealed class EmployeeCredentialStore(IInternalSystemDbSession dbContext) : IEmployeeCredentialStore
{
    public Task AddAsync(EmployeeCredential credential, CancellationToken cancellationToken)
    {
        dbContext.Set<EmployeeCredential>().Add(credential);
        return Task.CompletedTask;
    }

    public Task<EmployeeCredential?> GetActiveByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeCredential>().SingleOrDefaultAsync(
            credential => credential.EmployeeId == employeeId && credential.RevokedAt == null,
            cancellationToken);

    public Task<EmployeeCredential?> GetActiveByEmployeeIdForUpdateAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeCredential>()
            .FromSql($"SELECT * FROM internal.identity_employee_credentials WHERE employee_id = {employeeId} AND revoked_at IS NULL FOR UPDATE")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
}

internal sealed class EmployeeSessionStore(IInternalSystemDbSession dbContext) : IEmployeeSessionStore
{
    public Task AddAsync(EmployeeSession session, CancellationToken cancellationToken)
    {
        dbContext.Set<EmployeeSession>().Add(session);
        return Task.CompletedTask;
    }

    public Task<EmployeeSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeSession>().SingleOrDefaultAsync(session => session.Id == sessionId, cancellationToken);

    public Task<EmployeeSession?> GetByRefreshHashAsync(string refreshHash, CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeSession>().SingleOrDefaultAsync(
            session => session.RefreshHash == refreshHash,
            cancellationToken);

    public Task<EmployeeSession?> GetActiveByRefreshHashAsync(string refreshHash, CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeSession>().SingleOrDefaultAsync(
            session => session.RefreshHash == refreshHash && session.RevokedAt == null,
            cancellationToken);

    public async Task<IReadOnlyList<EmployeeSession>> ListActiveByEmployeeIdAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        await dbContext.Set<EmployeeSession>()
            .Where(session => session.EmployeeId == employeeId && session.RevokedAt == null)
            .ToListAsync(cancellationToken);
}

internal sealed class EmployeeActivationStore(IInternalSystemDbSession dbContext) : IEmployeeActivationStore
{
    public Task AddAsync(EmployeeActivation activation, CancellationToken cancellationToken)
    {
        dbContext.Set<EmployeeActivation>().Add(activation);
        return Task.CompletedTask;
    }

    public Task<EmployeeActivation?> GetByIdAsync(Guid activationId, CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeActivation>().SingleOrDefaultAsync(
            activation => activation.Id == activationId,
            cancellationToken);

    public Task<EmployeeActivation?> GetActiveByTokenHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeActivation>().SingleOrDefaultAsync(
            activation => activation.TokenHash == tokenHash
                && activation.ConsumedAt == null
                && activation.ExpiresAt > now,
            cancellationToken);

    public async Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var outstanding = await dbContext.Set<EmployeeActivation>()
            .Where(activation => activation.EmployeeId == employeeId && activation.ConsumedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var activation in outstanding)
        {
            activation.ConsumedAt = now;
        }
    }

    public Task<DateTimeOffset?> GetLatestCreatedAtAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeActivation>()
            .Where(activation => activation.EmployeeId == employeeId)
            .Select(activation => (DateTimeOffset?)activation.CreatedAt)
            .MaxAsync(cancellationToken);

    public Task<int> ConsumeIfActiveAsync(Guid activationId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.Set<EmployeeActivation>()
            .Where(activation =>
                activation.Id == activationId
                && activation.ConsumedAt == null
                && activation.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(activation => activation.ConsumedAt, now),
                cancellationToken);
}

internal sealed class MfaEnrollmentTokenStore(IInternalSystemDbSession dbContext) : IMfaEnrollmentTokenStore
{
    public Task AddAsync(MfaEnrollmentToken token, CancellationToken cancellationToken)
    {
        dbContext.Set<MfaEnrollmentToken>().Add(token);
        return Task.CompletedTask;
    }

    public Task<MfaEnrollmentToken?> GetActiveByTokenHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.Set<MfaEnrollmentToken>().SingleOrDefaultAsync(
            token => token.TokenHash == tokenHash && token.ConsumedAt == null && token.ExpiresAt > now,
            cancellationToken);

    public async Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var outstanding = await dbContext.Set<MfaEnrollmentToken>()
            .Where(token => token.EmployeeId == employeeId && token.ConsumedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in outstanding)
        {
            token.ConsumedAt = now;
        }
    }

    public Task<int> ConsumeOutstandingIfActiveAsync(
        Guid employeeId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.Set<MfaEnrollmentToken>()
            .Where(token =>
                token.EmployeeId == employeeId
                && token.ConsumedAt == null
                && token.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.ConsumedAt, now),
                cancellationToken);
}

internal sealed class PasswordResetTokenStore(IInternalSystemDbSession dbContext) : IPasswordResetTokenStore
{
    public Task AddAsync(PasswordResetToken token, CancellationToken cancellationToken)
    {
        dbContext.Set<PasswordResetToken>().Add(token);
        return Task.CompletedTask;
    }

    public Task<PasswordResetToken?> GetByIdAsync(Guid passwordResetId, CancellationToken cancellationToken) =>
        dbContext.Set<PasswordResetToken>().SingleOrDefaultAsync(
            token => token.Id == passwordResetId,
            cancellationToken);

    public Task<PasswordResetToken?> GetActiveByTokenHashAsync(
        string tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.Set<PasswordResetToken>().SingleOrDefaultAsync(
            token => token.TokenHash == tokenHash && token.ConsumedAt == null && token.ExpiresAt > now,
            cancellationToken);

    public async Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var outstanding = await dbContext.Set<PasswordResetToken>()
            .Where(token => token.EmployeeId == employeeId && token.ConsumedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in outstanding)
        {
            token.ConsumedAt = now;
        }
    }

    public Task<int> ConsumeIfActiveAsync(
        Guid passwordResetId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.Set<PasswordResetToken>()
            .Where(token =>
                token.Id == passwordResetId
                && token.ConsumedAt == null
                && token.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.ConsumedAt, now),
                cancellationToken);
}

internal sealed class MfaPendingProofTokenStore(IInternalSystemDbSession dbContext) : IMfaPendingProofTokenStore
{
    public Task AddAsync(MfaPendingProofToken token, CancellationToken cancellationToken)
    {
        dbContext.Set<MfaPendingProofToken>().Add(token);
        return Task.CompletedTask;
    }

    public Task<MfaPendingProofToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        dbContext.Set<MfaPendingProofToken>().SingleOrDefaultAsync(
            token => token.TokenHash == tokenHash,
            cancellationToken);

    public async Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var outstanding = await dbContext.Set<MfaPendingProofToken>()
            .Where(token => token.EmployeeId == employeeId && token.ConsumedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in outstanding)
        {
            token.ConsumedAt = now;
        }
    }

    public Task<int> ConsumeIfActiveAsync(Guid proofId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.Set<MfaPendingProofToken>()
            .Where(token => token.Id == proofId && token.ConsumedAt == null && token.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.ConsumedAt, now),
                cancellationToken);
}

internal sealed class MfaStore(IInternalSystemDbSession dbContext) : IMfaStore
{
    public Task AddEnrollmentAsync(MfaEnrollment enrollment, CancellationToken cancellationToken)
    {
        dbContext.Set<MfaEnrollment>().Add(enrollment);
        return Task.CompletedTask;
    }

    public Task<MfaEnrollment?> GetEnrollmentByIdAsync(Guid enrollmentId, CancellationToken cancellationToken) =>
        dbContext.Set<MfaEnrollment>().SingleOrDefaultAsync(enrollment => enrollment.Id == enrollmentId, cancellationToken);

    public Task AddMethodAsync(MfaMethod method, CancellationToken cancellationToken)
    {
        dbContext.Set<MfaMethod>().Add(method);
        return Task.CompletedTask;
    }

    public Task<MfaMethod?> GetVerifiedMethodAsync(Guid employeeId, CancellationToken cancellationToken) =>
        dbContext.Set<MfaMethod>().SingleOrDefaultAsync(
            method => method.EmployeeId == employeeId && method.IsVerified && method.DisabledAt == null,
            cancellationToken);

    public Task AddChallengeAsync(MfaChallenge challenge, CancellationToken cancellationToken)
    {
        dbContext.Set<MfaChallenge>().Add(challenge);
        return Task.CompletedTask;
    }

    public Task<MfaChallenge?> GetChallengeByIdAsync(Guid challengeId, CancellationToken cancellationToken) =>
        dbContext.Set<MfaChallenge>().SingleOrDefaultAsync(challenge => challenge.Id == challengeId, cancellationToken);

    public Task<MfaChallenge?> GetActiveEnrollmentChallengeByEmployeeIdAsync(
        Guid employeeId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.Set<MfaChallenge>()
            .Where(challenge =>
                challenge.EmployeeId == employeeId
                && challenge.Purpose == MfaChallengePurpose.Enrollment
                && challenge.CompletedAt == null
                && challenge.ExpiresAt > now
                && challenge.EnrollmentId != null)
            .OrderByDescending(challenge => challenge.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> CompleteOtherOutstandingEnrollmentChallengesAsync(
        Guid employeeId,
        Guid keepChallengeId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        dbContext.Set<MfaChallenge>()
            .Where(challenge =>
                challenge.EmployeeId == employeeId
                && challenge.Id != keepChallengeId
                && challenge.Purpose == MfaChallengePurpose.Enrollment
                && challenge.CompletedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(challenge => challenge.CompletedAt, now),
                cancellationToken);

    public Task AddRecoveryCodesAsync(IReadOnlyList<RecoveryCode> codes, CancellationToken cancellationToken)
    {
        dbContext.Set<RecoveryCode>().AddRange(codes);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<RecoveryCode>> ListUnusedRecoveryCodesAsync(
        Guid employeeId,
        CancellationToken cancellationToken) =>
        await dbContext.Set<RecoveryCode>()
            .Where(code => code.EmployeeId == employeeId && code.UsedAt == null)
            .ToListAsync(cancellationToken);

    public async Task DisableMethodsAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var methods = await dbContext.Set<MfaMethod>()
            .Where(method => method.EmployeeId == employeeId && method.DisabledAt == null)
            .ToListAsync(cancellationToken);
        foreach (var method in methods)
        {
            method.DisabledAt = now;
            method.IsVerified = false;
        }
    }

    public async Task InvalidateUnusedRecoveryCodesAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var codes = await dbContext.Set<RecoveryCode>()
            .Where(code => code.EmployeeId == employeeId && code.UsedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var code in codes)
        {
            code.UsedAt = now;
        }
    }
}
