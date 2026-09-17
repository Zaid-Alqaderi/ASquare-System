using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

public sealed class StaffDirectoryModelContributor : IInternalModelContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        var builder = modelBuilder.Entity<StaffDirectoryEntryEntity>();
        builder.ToTable(
            "staff_directory_entries",
            table => table.HasCheckConstraint(
                "ck_staff_directory_entries_business_role",
                "\"business_role\" IN ('Employee', 'Head', 'GlobalAdministrator', 'CEO')"));
        builder.HasKey(entity => new { entity.TenantId, entity.ObjectId });
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id");
        builder.Property(entity => entity.ObjectId).HasColumnName("object_id");
        builder.Property(entity => entity.DisplayName)
            .HasColumnName("display_name")
            .HasMaxLength(256)
            .IsRequired();
        builder.Property(entity => entity.BusinessRole)
            .HasColumnName("business_role")
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(entity => entity.DepartmentIds)
            .HasColumnName("department_ids")
            .HasColumnType("uuid[]")
            .IsRequired();
        builder.Property(entity => entity.IsAdministrationCommitteeMember)
            .HasColumnName("is_administration_committee_member")
            .HasDefaultValue(false)
            .IsRequired();
        builder.Property(entity => entity.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnName("updated_at").IsRequired();
        builder.HasIndex(entity => new { entity.IsActive, entity.DisplayName })
            .HasDatabaseName("ix_staff_directory_entries_active_name");
    }
}
