using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Authorization;

public sealed record InternalCapabilityRequirement(string Capability) : IAuthorizationRequirement;


