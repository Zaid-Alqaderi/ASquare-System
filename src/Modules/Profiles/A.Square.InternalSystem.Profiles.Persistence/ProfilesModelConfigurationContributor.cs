using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Profiles.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Profiles.Persistence;

public sealed class ProfilesModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureEmployeeProfiles(modelBuilder.Entity<EmployeeProfile>());
    }

    private static void ConfigureEmployeeProfiles(EntityTypeBuilder<EmployeeProfile> entity)
    {
        entity.ToTable("employee_profiles", table =>
        {
            table.HasCheckConstraint(
                "ck_employee_profiles_biography_canonical",
                "professional_biography IS NULL OR (professional_biography = btrim(professional_biography, E' \\t\\n\\r') AND char_length(professional_biography) BETWEEN 1 AND 2000)");
            table.HasCheckConstraint(
                "ck_employee_profiles_work_phone",
                """
                work_phone IS NULL
                OR (
                  work_phone = btrim(work_phone, E' \t\n\r')
                  AND char_length(work_phone) BETWEEN 1 AND 32
                  AND work_phone ~ '^\+?[0-9 ()-]+$'
                  AND (position('+' in work_phone) = 0 OR position('+' in work_phone) = 1)
                  AND position('+' in substr(work_phone, 2)) = 0
                  AND char_length(regexp_replace(work_phone, '[^0-9]', '', 'g')) BETWEEN 7 AND 15
                )
                """);
        });

        entity.HasKey(x => x.EmployeeId).HasName("pk_employee_profiles");
        entity.Property(x => x.ProfessionalBiography).HasMaxLength(2000);
        entity.Property(x => x.WorkPhone).HasMaxLength(32);
        entity.Property(x => x.CreatedAt).IsRequired();
        entity.Property(x => x.UpdatedAt).IsRequired();
        entity.Property(x => x.RowVersion).IsConcurrencyToken().IsRequired();
    }
}
