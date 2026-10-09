using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Leave.Domain;
using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.Notes.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Profiles.Domain;
using A.Square.InternalSystem.Projects.Domain;
using A.Square.InternalSystem.Reports.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.TaskManagement.Domain;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Persistence;

public sealed class InternalSystemDbContext(
    DbContextOptions<InternalSystemDbContext> options,
    IEnumerable<IInternalModelConfigurationContributor> configurationContributors)
    : DbContext(options), IInternalSystemDbSession, IDataProtectionKeyContext
{
    // D-038: the ASP.NET Core Data Protection key ring, outside Development (see
    // IdentityInfrastructureServiceCollectionExtensions.ConfigureKeyManagement). Table name/column naming for
    // DataProtectionKey is set in Identity.Persistence's DataProtectionKeyConfiguration, same as every other
    // module-owned entity.
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeIdentityLink> EmployeeIdentityLinks => Set<EmployeeIdentityLink>();
    public DbSet<EmployeeJobAssignment> EmployeeJobAssignments => Set<EmployeeJobAssignment>();
    public DbSet<EmployeeDepartmentMembership> EmployeeDepartmentMemberships => Set<EmployeeDepartmentMembership>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<EmployeeRoleAssignment> EmployeeRoleAssignments => Set<EmployeeRoleAssignment>();
    public DbSet<OrganizationalGroup> OrganizationalGroups => Set<OrganizationalGroup>();
    public DbSet<OrganizationalGroupMembership> OrganizationalGroupMemberships => Set<OrganizationalGroupMembership>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<OrganizationalGroupPermissionGrant> OrganizationalGroupPermissionGrants => Set<OrganizationalGroupPermissionGrant>();
    public DbSet<OrganizationalGroupMembershipPermissionGrant> OrganizationalGroupMembershipPermissionGrants =>
        Set<OrganizationalGroupMembershipPermissionGrant>();
    public DbSet<EmployeeStatusHistory> EmployeeStatusHistory => Set<EmployeeStatusHistory>();
    public DbSet<EmploymentChangeSet> EmploymentChangeSets => Set<EmploymentChangeSet>();
    public DbSet<EmployeeStrike> EmployeeStrikes => Set<EmployeeStrike>();
    public DbSet<SharedAuditEvent> SharedAuditEvents => Set<SharedAuditEvent>();
    public DbSet<EmployeeProfile> EmployeeProfiles => Set<EmployeeProfile>();
    public DbSet<CalendarEntry> CalendarEntries => Set<CalendarEntry>();
    public DbSet<CalendarEntryParticipant> CalendarEntryParticipants => Set<CalendarEntryParticipant>();
    public DbSet<CalendarExternalParticipant> CalendarExternalParticipants => Set<CalendarExternalParticipant>();
    public DbSet<MeetingDetailsAggregate> MeetingDetails => Set<MeetingDetailsAggregate>();
    public DbSet<MeetingNote> MeetingNotes => Set<MeetingNote>();
    public DbSet<MeetingDiscussionPoint> MeetingDiscussionPoints => Set<MeetingDiscussionPoint>();
    public DbSet<MeetingDecision> MeetingDecisions => Set<MeetingDecision>();
    public DbSet<MeetingActionItem> MeetingActionItems => Set<MeetingActionItem>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<VendorContact> VendorContacts => Set<VendorContact>();
    public DbSet<VendorServiceOffering> VendorServiceOfferings => Set<VendorServiceOffering>();
    public DbSet<VendorLink> VendorLinks => Set<VendorLink>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<LeaveApprovalStep> LeaveApprovalSteps => Set<LeaveApprovalStep>();
    public DbSet<TaskItem> TaskItems => Set<TaskItem>();
    public DbSet<TaskAssignment> TaskAssignments => Set<TaskAssignment>();
    public DbSet<TaskAssignmentStatusHistory> TaskAssignmentStatusHistories => Set<TaskAssignmentStatusHistory>();
    public DbSet<StoredFileObject> StoredFileObjects => Set<StoredFileObject>();
    public DbSet<RepositoryFile> RepositoryFiles => Set<RepositoryFile>();
    public DbSet<RepositoryFileVersion> RepositoryFileVersions => Set<RepositoryFileVersion>();
    public DbSet<RepositoryFileAccessAuditEvent> RepositoryFileAccessAuditEvents => Set<RepositoryFileAccessAuditEvent>();
    public DbSet<RepositoryExternalLink> RepositoryExternalLinks => Set<RepositoryExternalLink>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<ProjectBoard> ProjectBoards => Set<ProjectBoard>();
    public DbSet<ProjectBoardColumn> ProjectBoardColumns => Set<ProjectBoardColumn>();
    public DbSet<ProjectDoc> ProjectDocs => Set<ProjectDoc>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportRecipient> ReportRecipients => Set<ReportRecipient>();
    public DbSet<ReportAttachment> ReportAttachments => Set<ReportAttachment>();
    public DbSet<PersonalNote> PersonalNotes => Set<PersonalNote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("internal");

        InternalModelConfigurationCatalog.Apply(modelBuilder, configurationContributors);
        CrossModuleRelationshipConfiguration.Apply(modelBuilder);

        ApplySnakeCaseIdentifiers(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Conventions.Replace<ForeignKeyIndexConvention>(
            serviceProvider => new SuppressUnratifiedForeignKeyIndexConvention(
                serviceProvider.GetRequiredService<ProviderConventionSetBuilderDependencies>()));
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        PrepareChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void PrepareChanges()
    {
        var rewrittenAuditRecord = ChangeTracker.Entries()
            .FirstOrDefault(entry =>
                entry.State == EntityState.Modified &&
                (entry.Entity is EmployeeStatusHistory ||
                 entry.Entity is EmploymentChangeSet ||
                 entry.Entity is SharedAuditEvent ||
                 entry.Entity is TaskAssignmentStatusHistory ||
                 entry.Entity is RepositoryFileVersion ||
                 entry.Entity is RepositoryFileAccessAuditEvent));
        if (rewrittenAuditRecord is not null)
        {
            throw new InvalidOperationException(
                $"{rewrittenAuditRecord.Metadata.GetTableName()} is append-only and cannot be updated.");
        }

        if (ChangeTracker.Entries<RepositoryFileVersion>().Any(entry => entry.State == EntityState.Deleted) ||
            ChangeTracker.Entries<RepositoryFileAccessAuditEvent>().Any(entry => entry.State == EntityState.Deleted))
        {
            throw new InvalidOperationException("Repository file versions and access-audit events are append-only.");
        }

        if (ChangeTracker.Entries().Any(entry => entry.State == EntityState.Deleted))
        {
            throw new InvalidOperationException("Hard deletion of internal business and history records is prohibited.");
        }

        foreach (var entry in ChangeTracker.Entries<Employee>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.NormalizedWorkEmail = Normalize(entry.Entity.WorkEmail);
        }

        foreach (var entry in ChangeTracker.Entries<Department>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.NormalizedCode = Normalize(entry.Entity.Code);
        }

        foreach (var entry in ChangeTracker.Entries<Role>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.NormalizedCode = Normalize(entry.Entity.Code);
        }

        foreach (var entry in ChangeTracker.Entries<OrganizationalGroup>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Entity.NormalizedCode = Normalize(entry.Entity.Code);
        }

        foreach (var entry in ChangeTracker.Entries<IOptimisticallyConcurrent>()
                     .Where(entry => entry.State is EntityState.Added or EntityState.Modified))
        {
            entry.Property(nameof(IOptimisticallyConcurrent.RowVersion)).CurrentValue = Guid.NewGuid();
        }

        foreach (var historyEntry in ChangeTracker.Entries<TaskAssignmentStatusHistory>()
                     .Where(entry => entry.State == EntityState.Added))
        {
            var assignment = ChangeTracker.Entries<TaskAssignment>()
                .Select(entry => entry.Entity)
                .FirstOrDefault(entity => entity.Id == historyEntry.Entity.TaskAssignmentId);
            if (assignment is not null)
            {
                historyEntry.Entity.VersionAfter = assignment.RowVersion;
            }
        }
    }

    private static string Normalize(string value) => value.Trim().ToUpperInvariant();

    private static void ApplySnakeCaseIdentifiers(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                // Respect explicit HasColumnName / ColumnAttribute mappings from module configurations.
                if (!string.Equals(property.GetColumnName(), property.Name, StringComparison.Ordinal))
                {
                    continue;
                }

                property.SetColumnName(ToSnakeCase(property.Name));
            }

            var tableName = entity.GetTableName();
            if (tableName is not null)
            {
                NameKeysAndForeignKeys(entity, tableName);
            }

            foreach (var index in entity.GetIndexes())
            {
                var databaseName = index.GetDatabaseName();
                if (databaseName is null || databaseName.StartsWith("IX_", StringComparison.Ordinal))
                {
                    var columns = string.Join('_', index.Properties.Select(property => ToSnakeCase(property.Name)));
                    index.SetDatabaseName($"ix_{entity.GetTableName()}_{columns}");
                }
            }
        }
    }

    /// <summary>
    /// D-033: every primary key, alternate key and foreign key carries a deterministic snake_case name instead of
    /// EF's default PK_/AK_/FK_ names. Explicit HasName / HasConstraintName mappings are left alone.
    /// </summary>
    private static void NameKeysAndForeignKeys(Microsoft.EntityFrameworkCore.Metadata.IMutableEntityType entity, string tableName)
    {
        foreach (var key in entity.GetDeclaredKeys())
        {
            var name = key.GetName();
            var prefix = key.IsPrimaryKey() ? "PK_" : "AK_";
            if (name is null || !name.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var columns = key.IsPrimaryKey()
                ? string.Empty
                : "_" + string.Join('_', key.Properties.Select(property => property.GetColumnName()));
            key.SetName(ConstraintName($"{prefix.ToLowerInvariant()}{tableName}{columns}"));
        }

        foreach (var foreignKey in entity.GetDeclaredForeignKeys())
        {
            var name = foreignKey.GetConstraintName();
            if (name is null || !name.StartsWith("FK_", StringComparison.Ordinal))
            {
                continue;
            }

            var principalTable = foreignKey.PrincipalEntityType.GetTableName();
            var columns = string.Join('_', foreignKey.Properties.Select(property => property.GetColumnName()));
            foreignKey.SetConstraintName(ConstraintName($"fk_{tableName}_{principalTable}_{columns}"));
        }
    }

    // PostgreSQL truncates identifiers at 63 bytes; keep a stable hash so truncated names stay unique.
    private static string ConstraintName(string name)
    {
        const int maxLength = 63;
        if (name.Length <= maxLength)
        {
            return name;
        }

        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name)))[..8]
            .ToLowerInvariant();
        return $"{name[..(maxLength - 9)]}_{hash}";
    }

    private static string ToSnakeCase(string value)
    {
        var characters = new List<char>(value.Length + 8);
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (char.IsUpper(character) && index > 0)
            {
                characters.Add('_');
            }

            characters.Add(char.ToLowerInvariant(character));
        }

        return new string(characters.ToArray());
    }
}
