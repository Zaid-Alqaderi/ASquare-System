using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Domain;
using A.Square.InternalSystem.Modules.Files.Domain;
using A.Square.InternalSystem.Modules.Tasks.Domain;
using A.Square.InternalSystem.Modules.Vendors.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class InternalSystemDbContext : DbContext
{
    private readonly IEnumerable<IEntityModelContributor> _modelContributors;

    public InternalSystemDbContext(
        DbContextOptions<InternalSystemDbContext> options,
        IEnumerable<IEntityModelContributor> modelContributors)
        : base(options)
    {
        ArgumentNullException.ThrowIfNull(modelContributors);
        _modelContributors = modelContributors;
    }

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<EmployeeRoleAssignment> EmployeeRoleAssignments => Set<EmployeeRoleAssignment>();

    public DbSet<Department> Departments => Set<Department>();

    public DbSet<EmployeeDepartmentMembership> EmployeeDepartmentMemberships => Set<EmployeeDepartmentMembership>();

    public DbSet<EmployeeIdentityLink> EmployeeIdentityLinks => Set<EmployeeIdentityLink>();

    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    public DbSet<StoredFileObject> StoredFileObjects => Set<StoredFileObject>();

    public DbSet<RepositoryFile> RepositoryFiles => Set<RepositoryFile>();

    public DbSet<RepositoryFileVersion> RepositoryFileVersions => Set<RepositoryFileVersion>();

    public DbSet<RepositoryFileAccessAuditEvent> RepositoryFileAccessAuditEvents => Set<RepositoryFileAccessAuditEvent>();

    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    public DbSet<TaskAssignment> TaskAssignments => Set<TaskAssignment>();

    public DbSet<TaskAssignmentStatusHistory> TaskAssignmentStatusHistories => Set<TaskAssignmentStatusHistory>();

    public DbSet<EmployeeJobAssignment> EmployeeJobAssignments => Set<EmployeeJobAssignment>();

    public DbSet<EmployeeStatusHistory> EmployeeStatusHistories => Set<EmployeeStatusHistory>();

    public DbSet<EmploymentChangeSet> EmploymentChangeSets => Set<EmploymentChangeSet>();

    public DbSet<OrganizationalGroup> OrganizationalGroups => Set<OrganizationalGroup>();

    public DbSet<OrganizationalGroupMembership> OrganizationalGroupMemberships => Set<OrganizationalGroupMembership>();

    public DbSet<Vendor> Vendors => Set<Vendor>();

    public DbSet<VendorContact> VendorContacts => Set<VendorContact>();

    public DbSet<VendorServiceOffering> VendorServiceOfferings => Set<VendorServiceOffering>();

    public DbSet<VendorLink> VendorLinks => Set<VendorLink>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        foreach (var contributor in _modelContributors)
        {
            contributor.ApplyConfigurations(modelBuilder);
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureHistoricalRowsAreImmutable();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureHistoricalRowsAreImmutable();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnsureHistoricalRowsAreImmutable()
    {
        if (ChangeTracker.Entries<RepositoryFileVersion>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<AuditEvent>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<RepositoryFileAccessAuditEvent>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<TaskAssignmentStatusHistory>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<EmployeeStatusHistory>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted)
            || ChangeTracker.Entries<EmploymentChangeSet>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException(
                "Historical employment records, versions, task status history and audit records are append-only and cannot be changed.");
        }
    }
}
