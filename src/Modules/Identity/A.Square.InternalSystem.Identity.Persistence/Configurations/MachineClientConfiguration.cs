using A.Square.InternalSystem.Identity.Domain.MachineClients;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Identity.Persistence.Configurations;

internal sealed class MachineClientConfiguration : IEntityTypeConfiguration<MachineClient>
{
    public void Configure(EntityTypeBuilder<MachineClient> builder)
    {
        builder.ToTable("identity_machine_clients", table =>
        {
            table.HasCheckConstraint("ck_identity_machine_clients_status", "status IN ('Active', 'Disabled')");
            table.HasCheckConstraint(
                "ck_identity_machine_clients_category",
                "category IN ('ApiKey', 'InternalWorker', 'Website')");
        });
        builder.HasKey(client => client.Id).HasName("pk_identity_machine_clients");
        builder.Property(client => client.Id).HasColumnName("id");
        builder.Property(client => client.ClientId).HasColumnName("client_id").HasMaxLength(100).IsRequired();
        builder.Property(client => client.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        builder.Property(client => client.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(client => client.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(client => client.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(client => client.DisabledAt).HasColumnName("disabled_at").HasColumnType("timestamp with time zone");
        builder.Property(client => client.Category).HasColumnName("category").HasConversion<string>().HasMaxLength(32)
            .IsRequired().HasDefaultValue(MachineClientCategory.ApiKey);
        builder.Property(client => client.Description).HasColumnName("description").HasMaxLength(1000);
        builder.Property(client => client.Consumer).HasColumnName("consumer").HasMaxLength(200);
        builder.Property(client => client.Notes).HasColumnName("notes").HasMaxLength(4000);
        builder.Property(client => client.ExpiresAt).HasColumnName("expires_at").HasColumnType("timestamp with time zone");
        builder.Property(client => client.CreatedByEmployeeId).HasColumnName("created_by_employee_id");
        builder.Property(client => client.LastRotatedAt).HasColumnName("last_rotated_at").HasColumnType("timestamp with time zone");
        builder.Property(client => client.LastRotatedByEmployeeId).HasColumnName("last_rotated_by_employee_id");
        builder.Property(client => client.RowVersion).HasColumnName("row_version").IsConcurrencyToken();
        builder.HasIndex(client => client.ClientId).IsUnique().HasDatabaseName("ux_identity_machine_clients_client_id");
        builder.HasIndex(client => client.Category).HasDatabaseName("ix_identity_machine_clients_category");
    }
}

internal sealed class MachineClientCredentialConfiguration : IEntityTypeConfiguration<MachineClientCredential>
{
    public void Configure(EntityTypeBuilder<MachineClientCredential> builder)
    {
        builder.ToTable("identity_machine_client_credentials");
        builder.HasKey(credential => credential.Id).HasName("pk_identity_machine_client_credentials");
        builder.Property(credential => credential.Id).HasColumnName("id");
        builder.Property(credential => credential.MachineClientId).HasColumnName("machine_client_id").IsRequired();
        builder.Property(credential => credential.SecretHash).HasColumnName("secret_hash").HasMaxLength(500).IsRequired();
        builder.Property(credential => credential.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.Property(credential => credential.RevokedAt).HasColumnName("revoked_at").HasColumnType("timestamp with time zone");
        builder.Property(credential => credential.VersionNumber).HasColumnName("version_number").IsRequired().HasDefaultValue(1);
        builder.Property(credential => credential.SecretPrefix).HasColumnName("secret_prefix").HasMaxLength(16).IsRequired()
            .HasDefaultValue(string.Empty);
        builder.HasIndex(credential => credential.MachineClientId).HasDatabaseName("ix_identity_machine_client_credentials_machine_client_id");
        builder.HasOne<MachineClient>().WithMany().HasForeignKey(credential => credential.MachineClientId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_machine_client_credentials_client");
    }
}

internal sealed class MachineClientScopeConfiguration : IEntityTypeConfiguration<MachineClientScope>
{
    public void Configure(EntityTypeBuilder<MachineClientScope> builder)
    {
        builder.ToTable("identity_machine_client_scopes", table =>
            table.HasCheckConstraint("ck_identity_machine_client_scopes_scope", "btrim(scope) <> ''"));
        builder.HasKey(scope => scope.Id).HasName("pk_identity_machine_client_scopes");
        builder.Property(scope => scope.Id).HasColumnName("id");
        builder.Property(scope => scope.MachineClientId).HasColumnName("machine_client_id").IsRequired();
        builder.Property(scope => scope.Scope).HasColumnName("scope").HasMaxLength(200).IsRequired();
        builder.Property(scope => scope.GrantedAt).HasColumnName("granted_at").HasColumnType("timestamp with time zone").IsRequired();
        builder.HasIndex(scope => new { scope.MachineClientId, scope.Scope })
            .IsUnique()
            .HasDatabaseName("ux_identity_machine_client_scopes_client_scope");
        builder.HasOne<MachineClient>().WithMany().HasForeignKey(scope => scope.MachineClientId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_identity_machine_client_scopes_client");
    }
}
