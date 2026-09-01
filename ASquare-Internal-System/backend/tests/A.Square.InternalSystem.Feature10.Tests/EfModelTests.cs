using A.Square.InternalSystem.Modules.Files.Domain;
using A.Square.InternalSystem.Modules.Files.Infrastructure;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Foundation.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Feature10.Tests;

public sealed class EfModelTests
{
    [Fact]
    public void Feature_10_model_uses_expected_tables_and_constraints_without_a_migration()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused")
            .Options;
        using var dbContext = new InternalSystemDbContext(
            options,
            [new FoundationEntityModelContributor(), new FilesEntityModelContributor()]);

        Assert.Equal("stored_file_objects", dbContext.Model.FindEntityType(typeof(StoredFileObject))?.GetTableName());
        Assert.Equal("repository_files", dbContext.Model.FindEntityType(typeof(RepositoryFile))?.GetTableName());
        Assert.Equal("repository_file_versions", dbContext.Model.FindEntityType(typeof(RepositoryFileVersion))?.GetTableName());
        Assert.Equal("repository_file_access_audit_events", dbContext.Model.FindEntityType(typeof(RepositoryFileAccessAuditEvent))?.GetTableName());
        Assert.Equal("employee_identity_links", dbContext.Model.FindEntityType(typeof(EmployeeIdentityLink))?.GetTableName());

        var identityEntity = dbContext.Model.FindEntityType(typeof(EmployeeIdentityLink));
        Assert.Contains(identityEntity!.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([
                nameof(EmployeeIdentityLink.IdentityProvider),
                nameof(EmployeeIdentityLink.SubjectId)]));

        var versionEntity = dbContext.Model.FindEntityType(typeof(RepositoryFileVersion));
        Assert.Contains(versionEntity!.GetIndexes(), index =>
            index.IsUnique
             && index.Properties.Select(property => property.Name).SequenceEqual([nameof(RepositoryFileVersion.RepositoryFileId), nameof(RepositoryFileVersion.VersionNumber)]));

        var repositoryEntity = dbContext.Model.FindEntityType(typeof(RepositoryFile));
        Assert.Equal("visibility_scope", repositoryEntity!.FindProperty(nameof(RepositoryFile.VisibilityScope))?.GetColumnName());
        Assert.Equal("visibility_department_id", repositoryEntity.FindProperty(nameof(RepositoryFile.VisibilityDepartmentId))?.GetColumnName());
        Assert.Contains(repositoryEntity.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(Department)
            && foreignKey.Properties.Select(property => property.Name).SequenceEqual([
                nameof(RepositoryFile.VisibilityDepartmentId)]));
        Assert.Contains(repositoryEntity.GetIndexes(), index =>
            index.Properties.Select(property => property.Name).SequenceEqual([
                nameof(RepositoryFile.VisibilityDepartmentId),
                nameof(RepositoryFile.ArchivedAt)]));
        Assert.Contains(repositoryEntity!.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == typeof(RepositoryFileVersion)
            && foreignKey.Properties.Select(property => property.Name).SequenceEqual([
                nameof(RepositoryFile.Id),
                nameof(RepositoryFile.CurrentVersionId)]));
    }

    [Fact]
    public void DbContext_rejects_modification_of_historical_versions()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused")
            .Options;
        using var dbContext = new InternalSystemDbContext(
            options,
            [new FoundationEntityModelContributor(), new FilesEntityModelContributor()]);
        var version = new RepositoryFileVersion(
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            Guid.NewGuid(),
            "document.pdf",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow);

        dbContext.RepositoryFileVersions.Attach(version);
        dbContext.Entry(version).State = EntityState.Modified;

        Assert.Throws<InvalidOperationException>(() => dbContext.SaveChanges());
    }
}
