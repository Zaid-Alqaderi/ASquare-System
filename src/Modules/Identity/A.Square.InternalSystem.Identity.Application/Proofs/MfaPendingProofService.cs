using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Mfa;

namespace A.Square.InternalSystem.Identity.Application;

/// <summary>
/// Opaque, server-remembered MFA-login proof. The browser holds a random value; Identity stores its hash with the
/// employee and expiry, and every check is a lookup here. Nothing is signed, so nothing outside Identity can vouch
/// for a proof, and a used proof cannot be replayed.
/// </summary>
public sealed class MfaPendingProofService(
    IMfaPendingProofTokenStore proofs,
    ISecureTokenGenerator tokens) : IMfaPendingProofIssuer, IMfaPendingProofValidator
{
    public async Task<string> IssueAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("Employee id is required.", nameof(employeeId));
        }

        await proofs.InvalidateOutstandingAsync(employeeId, now, cancellationToken);
        var raw = tokens.Generate();
        await proofs.AddAsync(
            new MfaPendingProofToken
            {
                Id = Guid.NewGuid(),
                EmployeeId = employeeId,
                TokenHash = tokens.Hash(raw),
                CreatedAt = now,
                ExpiresAt = now.Add(IdentityDurations.MfaChallenge),
            },
            cancellationToken);
        return raw;
    }

    public async Task<IdentityResult<MfaPendingProofPayload>> ValidateAsync(
        string token,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return Invalid();
        }

        var record = await proofs.GetByTokenHashAsync(tokens.Hash(token), cancellationToken);
        if (record is null || record.ConsumedAt is not null)
        {
            return Invalid();
        }

        if (record.ExpiresAt <= now)
        {
            return IdentityResult<MfaPendingProofPayload>.Failure(
                IdentityErrorCodes.Expired,
                "The MFA pending proof has expired.");
        }

        return IdentityResult<MfaPendingProofPayload>.Success(
            new MfaPendingProofPayload(record.EmployeeId, record.Id, record.ExpiresAt));
    }

    public async Task<bool> ConsumeAsync(Guid proofId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await proofs.ConsumeIfActiveAsync(proofId, now, cancellationToken) == 1;

    private static IdentityResult<MfaPendingProofPayload> Invalid() =>
        IdentityResult<MfaPendingProofPayload>.Failure(
            IdentityErrorCodes.Unauthorized,
            "The MFA pending proof is invalid.");
}
