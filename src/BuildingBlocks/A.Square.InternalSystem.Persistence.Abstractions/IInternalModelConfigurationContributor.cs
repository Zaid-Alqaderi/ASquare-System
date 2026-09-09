using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence.Abstractions;

public interface IInternalModelConfigurationContributor
{
    void Configure(ModelBuilder modelBuilder);
}
