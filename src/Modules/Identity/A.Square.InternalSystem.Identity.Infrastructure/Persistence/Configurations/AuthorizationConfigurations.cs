using A.Square.InternalSystem.Identity.Domain.Authorization;
using A.Square.InternalSystem.Identity.Domain.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Configurations;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("identity_roles", table =>
            table.HasCheckConstraint("ck_identity_roles_name_normalized", "btrim(name) <> '' AND normalized_name = upper(btrim(name))"));
        builder.HasKey(role => role.Id).HasName("pk_identity_roles");
        builder.Property(role => role.Id).HasColumnName("id");
        builder.Property(role => role.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
        builder.Property(role => role.NormalizedName).HasColumnName("normalized_name").HasMaxLength(100).IsRequired();
        builder.Property(role => role.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(role => role.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(role => role.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(role => role.NormalizedName).IsUnique().HasDatabaseName("ux_identity_roles_normalized_name");
    }
}

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("identity_permissions", table =>
            table.HasCheckConstraint("ck_identity_permissions_name_normalized", "btrim(name) <> '' AND normalized_name = upper(btrim(name))"));
        builder.HasKey(permission => permission.Id).HasName("pk_identity_permissions");
        builder.Property(permission => permission.Id).HasColumnName("id");
        builder.Property(permission => permission.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
        builder.Property(permission => permission.NormalizedName).HasColumnName("normalized_name").HasMaxLength(150).IsRequired();
        builder.Property(permission => permission.Description).HasColumnName("description").HasMaxLength(500);
        builder.Property(permission => permission.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(permission => permission.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(permission => permission.NormalizedName).IsUnique().HasDatabaseName("ux_identity_permissions_normalized_name");
    }
}

internal sealed class EmployeeRoleConfiguration : IEntityTypeConfiguration<EmployeeRole>
{
    public void Configure(EntityTypeBuilder<EmployeeRole> builder)
    {
        builder.ToTable("identity_employee_roles");
        builder.HasKey(assignment => assignment.Id).HasName("pk_identity_employee_roles");
        builder.Property(assignment => assignment.Id).HasColumnName("id");
        builder.Property(assignment => assignment.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(assignment => assignment.RoleId).HasColumnName("role_id").IsRequired();
        builder.Property(assignment => assignment.AssignedByEmployeeId).HasColumnName("assigned_by_employee_id");
        builder.Property(assignment => assignment.AssignedAt).HasColumnName("assigned_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(assignment => assignment.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.HasIndex(assignment => new { assignment.EmployeeId, assignment.RoleId }).IsUnique().HasFilter("revoked_at IS NULL")
            .HasDatabaseName("ux_identity_employee_roles_active_employee_role");
        builder.HasOne<Employee>().WithMany().HasForeignKey(assignment => assignment.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_employee_roles_employee");
        builder.HasOne<Role>().WithMany().HasForeignKey(assignment => assignment.RoleId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_employee_roles_role");
        builder.HasOne<Employee>().WithMany().HasForeignKey(assignment => assignment.AssignedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_employee_roles_assigned_by_employee");
    }
}

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("identity_role_permissions");
        builder.HasKey(grant => grant.Id).HasName("pk_identity_role_permissions");
        builder.Property(grant => grant.Id).HasColumnName("id");
        builder.Property(grant => grant.RoleId).HasColumnName("role_id").IsRequired();
        builder.Property(grant => grant.PermissionId).HasColumnName("permission_id").IsRequired();
        builder.Property(grant => grant.GrantedAt).HasColumnName("granted_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(grant => new { grant.RoleId, grant.PermissionId }).IsUnique()
            .HasDatabaseName("ux_identity_role_permissions_role_permission");
        builder.HasOne<Role>().WithMany().HasForeignKey(grant => grant.RoleId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_role_permissions_role");
        builder.HasOne<Permission>().WithMany().HasForeignKey(grant => grant.PermissionId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_role_permissions_permission");
    }
}
