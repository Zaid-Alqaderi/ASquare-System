using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Persistence;

/// <summary>
/// EF-specific contract allowing feature modules to contribute entity configurations
/// without Persistence referencing feature assemblies.
/// </summary>
public interface IEntityModelContributor
{
    void ApplyConfigurations(ModelBuilder modelBuilder);
}
