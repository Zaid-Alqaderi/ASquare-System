using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Identity.Infrastructure.Security;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class MfaPendingProofTests
{
    private static readonly Guid EmployeeId = Guid.Parse("40000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");

    [Fact]
    public async Task Issued_proof_validates_and_is_an_opaque_value_not_a_jwt()
    {
        var (service, store) = Create();

        var token = await service.IssueAsync(EmployeeId, Now, Ct);
        var result = await service.ValidateAsync(token, Now, Ct);

        Assert.True(result.Succeeded);
        Assert.Equal(EmployeeId, result.Value!.EmployeeId);
        Assert.Equal(Now.Add(IdentityDurations.MfaChallenge), result.Value.ExpiresAt);
        Assert.DoesNotContain('.', token);
        var stored = Assert.Single(store.Tokens);
        Assert.NotEqual(token, stored.TokenHash);
        Assert.Equal(new SecureTokenGenerator().Hash(token), stored.TokenHash);
    }

    [Fact]
    public async Task Expired_proof_is_rejected_as_expired()
    {
        var (service, _) = Create();
        var token = await service.IssueAsync(EmployeeId, Now, Ct);
        var expiresAt = Now.Add(IdentityDurations.MfaChallenge);

        Assert.True((await service.ValidateAsync(token, expiresAt.AddSeconds(-1), Ct)).Succeeded);
        var expired = await service.ValidateAsync(token, expiresAt, Ct);
        Assert.False(expired.Succeeded);
        Assert.Equal(IdentityErrorCodes.Expired, expired.Error!.Code);
    }

    [Fact]
    public async Task Tampered_unknown_and_empty_proofs_are_rejected()
    {
        var (service, _) = Create();
        var token = await service.IssueAsync(EmployeeId, Now, Ct);

        foreach (var bad in new[] { token[..^1] + (token[^1] == 'A' ? 'B' : 'A'), token + "x", "not-a-proof", "", "   " })
        {
            var result = await service.ValidateAsync(bad, Now, Ct);
            Assert.False(result.Succeeded);
            Assert.Equal(IdentityErrorCodes.Unauthorized, result.Error!.Code);
        }
    }

    [Fact]
    public async Task Proof_is_single_use_and_a_consumed_proof_no_longer_validates()
    {
        var (service, _) = Create();
        var token = await service.IssueAsync(EmployeeId, Now, Ct);
        var proofId = (await service.ValidateAsync(token, Now, Ct)).Value!.ProofId;

        Assert.True(await service.ConsumeAsync(proofId, Now, Ct));
        Assert.False(await service.ConsumeAsync(proofId, Now, Ct));

        var replay = await service.ValidateAsync(token, Now, Ct);
        Assert.False(replay.Succeeded);
        Assert.Equal(IdentityErrorCodes.Unauthorized, replay.Error!.Code);
    }

    [Fact]
    public async Task Expired_proof_cannot_be_consumed()
    {
        var (service, _) = Create();
        var token = await service.IssueAsync(EmployeeId, Now, Ct);
        var proofId = (await service.ValidateAsync(token, Now, Ct)).Value!.ProofId;

        Assert.False(await service.ConsumeAsync(proofId, Now.Add(IdentityDurations.MfaChallenge), Ct));
    }

    [Fact]
    public async Task Issuing_a_new_proof_retires_the_employees_previous_one_only()
    {
        var (service, _) = Create();
        var otherEmployee = Guid.NewGuid();
        var first = await service.IssueAsync(EmployeeId, Now, Ct);
        var other = await service.IssueAsync(otherEmployee, Now, Ct);
        var second = await service.IssueAsync(EmployeeId, Now, Ct);

        Assert.False((await service.ValidateAsync(first, Now, Ct)).Succeeded);
        Assert.True((await service.ValidateAsync(second, Now, Ct)).Succeeded);
        Assert.True((await service.ValidateAsync(other, Now, Ct)).Succeeded);
    }

    [Fact]
    public async Task Signed_proofs_are_not_accepted_as_pending_proofs()
    {
        var (service, _) = Create();
        using var signer = new RsaSignedProofService(SignedProofTests.CreatePrivateKeyPem());
        var accessToken = ((IHumanAccessTokenIssuer)signer).Issue(EmployeeId, Now);
        var enrollmentProof = signer.IssueMfaEnrollment(EmployeeId, Now);

        Assert.False((await service.ValidateAsync(accessToken, Now, Ct)).Succeeded);
        Assert.False((await service.ValidateAsync(enrollmentProof, Now, Ct)).Succeeded);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (MfaPendingProofService Service, InMemoryProofStore Store) Create()
    {
        var store = new InMemoryProofStore();
        return (new MfaPendingProofService(store, new SecureTokenGenerator()), store);
    }

    private sealed class InMemoryProofStore : IMfaPendingProofTokenStore
    {
        public List<MfaPendingProofToken> Tokens { get; } = [];

        public Task AddAsync(MfaPendingProofToken token, CancellationToken cancellationToken)
        {
            Tokens.Add(token);
            return Task.CompletedTask;
        }

        public Task<MfaPendingProofToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
            Task.FromResult(Tokens.SingleOrDefault(token => token.TokenHash == tokenHash));

        public Task InvalidateOutstandingAsync(Guid employeeId, DateTimeOffset now, CancellationToken cancellationToken)
        {
            foreach (var token in Tokens.Where(token => token.EmployeeId == employeeId && token.ConsumedAt is null))
            {
                token.ConsumedAt = now;
            }

            return Task.CompletedTask;
        }

        public Task<int> ConsumeIfActiveAsync(Guid proofId, DateTimeOffset now, CancellationToken cancellationToken)
        {
            var token = Tokens.SingleOrDefault(candidate =>
                candidate.Id == proofId && candidate.ConsumedAt is null && candidate.ExpiresAt > now);
            if (token is null)
            {
                return Task.FromResult(0);
            }

            token.ConsumedAt = now;
            return Task.FromResult(1);
        }
    }
}
