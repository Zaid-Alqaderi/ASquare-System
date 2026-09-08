using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Host;

public sealed class UnauthenticatedExternalRequestIdentityAccessor : IExternalRequestIdentityAccessor
{
    private static readonly ExternalRequestIdentity Anonymous = new(false, null, null, null);

    public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Anonymous);
}
