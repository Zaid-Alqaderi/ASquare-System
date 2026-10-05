using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Persistence.Configurations;

/// <summary>
/// D-038: the ASP.NET Core Data Protection key ring lives in Postgres outside Development (see
/// IdentityInfrastructureServiceCollectionExtensions), not the container filesystem. This only gives the
/// <see cref="DataProtectionKey"/> table a stable name; column/key naming follows InternalSystemDbContext's
/// usual snake_case conventions automatically.
/// </summary>
internal sealed class DataProtectionKeyConfiguration : IEntityTypeConfiguration<DataProtectionKey>
{
    public void Configure(EntityTypeBuilder<DataProtectionKey> builder)
    {
        builder.ToTable("identity_data_protection_keys");
    }
}
