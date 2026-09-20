using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

public sealed class FilesRepositoryAuthorizationTests
{
    [Fact]
    public void Active_employee_can_view_company_wide_and_manage_own_files_only()
    {
        var ownerId = Guid.NewGuid();
        var caller = ActiveEmployee(ownerId, ceo: false);
        var file = NewFile(ownerId);

        Assert.True(FilesRepositoryAuthorization.CanViewCompanyWide(caller));
        Assert.True(FilesRepositoryAuthorization.CanManage(caller, ownerId));
        Assert.False(FilesRepositoryAuthorization.CanManage(caller, Guid.NewGuid()));
        Assert.True(FilesRepositoryAuthorization.CanViewFileMetadata(caller, file, includeArchivedContext: false));
        Assert.True(FilesRepositoryAuthorization.IsVisibleForMutationPreCheck(caller, file));
        Assert.True(FilesRepositoryAuthorization.MatchesListArchiveRule(caller, file, includeArchived: false));
    }

    [Fact]
    public void Ceo_can_manage_any_file_and_view_archived_metadata()
    {
        var ownerId = Guid.NewGuid();
        var ceo = ActiveEmployee(Guid.NewGuid(), ceo: true);
        var archived = ArchivedFile(ownerId);

        Assert.True(FilesRepositoryAuthorization.CanManage(ceo, ownerId));
        Assert.True(FilesRepositoryAuthorization.CanViewFileMetadata(ceo, archived, includeArchivedContext: true));
        Assert.True(FilesRepositoryAuthorization.IsVisibleForMutationPreCheck(ceo, archived));
        Assert.True(FilesRepositoryAuthorization.MatchesListArchiveRule(ceo, archived, includeArchived: true));
    }

    [Fact]
    public void Non_owner_cannot_view_archived_metadata_or_mutate()
    {
        var archived = ArchivedFile(Guid.NewGuid());
        var other = ActiveEmployee(Guid.NewGuid(), ceo: false);

        Assert.False(FilesRepositoryAuthorization.CanViewFileMetadata(other, archived, includeArchivedContext: true));
        Assert.False(FilesRepositoryAuthorization.IsVisibleForMutationPreCheck(other, archived));
        Assert.False(FilesRepositoryAuthorization.MatchesListArchiveRule(other, archived, includeArchived: true));
    }

    [Fact]
    public void Owner_sees_own_archived_in_includeArchived_list_but_default_list_hides_it()
    {
        var ownerId = Guid.NewGuid();
        var owner = ActiveEmployee(ownerId, ceo: false);
        var archived = ArchivedFile(ownerId);

        Assert.False(FilesRepositoryAuthorization.MatchesListArchiveRule(owner, archived, includeArchived: false));
        Assert.True(FilesRepositoryAuthorization.MatchesListArchiveRule(owner, archived, includeArchived: true));
        Assert.True(FilesRepositoryAuthorization.CanViewFileMetadata(owner, archived, includeArchivedContext: true));
    }

    [Fact]
    public void Administration_role_grants_no_manage_authority()
    {
        var ownerId = Guid.NewGuid();
        var administration = new CurrentEmployeeAuthorizationContext(
            Guid.NewGuid(),
            "Active",
            null,
            ImmutableArray.Create(new ActiveRoleGrant("Administration", null)),
            ImmutableArray<ActiveOrganizationalGroup>.Empty);
        var archived = ArchivedFile(ownerId);

        Assert.False(FilesRepositoryAuthorization.CanManage(administration, ownerId));
        Assert.False(FilesRepositoryAuthorization.CanViewFileMetadata(administration, archived, includeArchivedContext: true));
        Assert.False(FilesRepositoryAuthorization.MatchesListArchiveRule(administration, archived, includeArchived: true));
    }

    [Fact]
    public void Inactive_caller_is_fail_closed_for_all_predicates()
    {
        var ownerId = Guid.NewGuid();
        var inactive = new CurrentEmployeeAuthorizationContext(
            ownerId,
            "Deactivated",
            null,
            ImmutableArray.Create(new ActiveRoleGrant("CEO", null)),
            ImmutableArray<ActiveOrganizationalGroup>.Empty);
        var file = NewFile(ownerId);

        Assert.False(FilesRepositoryAuthorization.CanViewCompanyWide(inactive));
        Assert.False(FilesRepositoryAuthorization.CanManage(inactive, ownerId));
        Assert.False(FilesRepositoryAuthorization.CanViewFileMetadata(inactive, file, includeArchivedContext: true));
        Assert.False(FilesRepositoryAuthorization.IsVisibleForMutationPreCheck(inactive, file));
    }

    private static RepositoryFile NewFile(Guid ownerId) =>
        new(
            Guid.NewGuid(),
            "Policy",
            null,
            ownerId,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid());

    private static RepositoryFile ArchivedFile(Guid ownerId)
    {
        var file = NewFile(ownerId);
        Assert.True(file.TryArchive(ownerId, DateTimeOffset.UtcNow));
        return file;
    }

    private static CurrentEmployeeAuthorizationContext ActiveEmployee(Guid employeeId, bool ceo) =>
        new(
            employeeId,
            "Active",
            null,
            ceo
                ? ImmutableArray.Create(new ActiveRoleGrant("CEO", null))
                : ImmutableArray<ActiveRoleGrant>.Empty,
            ImmutableArray<ActiveOrganizationalGroup>.Empty);
}
