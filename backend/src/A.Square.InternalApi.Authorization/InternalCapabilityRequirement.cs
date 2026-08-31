using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalApi.Authorization;

public sealed record InternalCapabilityRequirement(string Capability) : IAuthorizationRequirement;
