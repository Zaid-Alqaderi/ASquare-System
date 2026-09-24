using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Profiles.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.TaskManagement.Domain;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Persistence;

public sealed class InternalSystemDbContext(
    DbContextOptions<InternalSystemDbContext> options,
    IEnumerable<IInternalModelConfigurationContributor> configurationContributors)
    : DbContext(options), IInternalSystemDbSession
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeIdentityLink> EmployeeIdentityLinks => Set<EmployeeIdentityLink>();
    public DbSet<EmployeeJobAssignment> EmployeeJobAssignments => Set<EmployeeJobAssignment>();
    public DbSet<EmployeeDepartmentMembership> EmployeeDepartmentMemberships => Set<EmployeeDepartmentMembership>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<EmployeeRoleAssignment> EmployeeRoleAssignments => Set<EmployeeRoleAssignment>();
    public DbSet<OrganizationalGroup> OrganizationalGroups => Set<OrganizationalGroup>();
    public DbSet<OrganizationalGroupMembership> OrganizationalGroupMemberships => Set<OrganizationalGroupMembership>();
    public DbSet<EmployeeStatusHistory> EmployeeStatusHistory => Set<EmployeeStatusHistory>();
    public DbSet<EmploymentChangeSet> EmploymentChangeSets => Set<EmploymentChangeSet>();
    public DbSet<SharedAuditEvent> SharedAuditEvents => Set<SharedAuditEvent>();
    public DbSet<EmployeeProfile> EmployeeProfiles => Set<EmployeeProfile>();
    public DbSet<CalendarEntry> CalendarEntries => Set<CalendarEntry>();
    public DbSet<CalendarEntryParticipant> CalendarEntryParticipants => Set<CalendarEntryParticipant>();
    public DbSet<CalendarExternalParticipant> CalendarExternalParticipants => Set<CalendarExternalParticipant>();
    public DbSet<MeetingDetailsAggregate> MeetingDetails => Set<MeetingDetailsAggregate>();
    public DbSet<MeetingDiscussionPoint> MeetingDiscussionPoints => Set<MeetingDiscussionPoint>();
    public DbSet<MeetingDecision> MeetingDecisions => Set<MeetingDecision>();
    public DbSet<MeetingActionItem> MeetingActionItems => Set<MeetingActionItem>();
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<VendorContact> VendorContacts => Set<VendorContact>();
    public DbSet<VendorServiceOffering> VendorServiceOfferings => Set<VendorServiceOffering>();
    public DbSet<VendorLink> VendorLinks => Set<VendorLink>();
    public DbSet<TaskItem> TaskItems => Set<TaskItem>();
    public DbSet<TaskAssignment> TaskAssignments => Set<TaskAssignment>();
    public DbSet<TaskAssignmentStatusHistory> TaskAssignmentStatusHistories => Set<TaskAssignmentStatusHistory>();
    public DbSet<StoredFileObject> StoredFileObjects => Set<StoredFileObject>();
    public DbSet<RepositoryFile> RepositoryFiles => Set<RepositoryFile>();
    public DbSet<RepositoryFileVersion> RepositoryFileVersions => Set<RepositoryFileVersion>();
    public DbSet<RepositoryFileAccessAuditEvent> RepositoryFileAccessAuditEvents => Set<RepositoryFileAccessAuditEvent>();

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
