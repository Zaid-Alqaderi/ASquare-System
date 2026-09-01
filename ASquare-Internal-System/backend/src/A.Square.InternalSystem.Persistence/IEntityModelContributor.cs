using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public interface IEntityModelContributor
{
    void ApplyConfigurations(ModelBuilder modelBuilder);
}
