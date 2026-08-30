using A.Square.PublicApi.Modules.Careers.Domain;

namespace A.Square.PublicApi.Modules.Careers.Application;

public static class EngagementTypeAllowlist
{
    public static bool IsAllowed(string value) => EngagementTypes.IsAllowed(value);
}
