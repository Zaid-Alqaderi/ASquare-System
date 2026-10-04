using A.Square.InternalSystem.Profiles.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalSystem.Profiles.Infrastructure;

public static class ProfilesInfrastructureExtensions
{
    public static IServiceCollection AddProfilesInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton<IProfileAvatarStore, ObjectStoreProfileAvatarStore>();
        return services;
    }
}
