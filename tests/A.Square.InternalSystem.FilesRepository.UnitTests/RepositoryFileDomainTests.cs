using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.FilesRepository.Domain;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

public sealed class RepositoryFileDomainTests
{
    [Fact]
    public void Archive_restore_are_idempotent_no_ops_and_block_mutations_while_archived()
    {
        var ownerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var file = new RepositoryFile(
            Guid.NewGuid(),
            "Doc",
            "Desc",
            ownerId,
            Guid.NewGuid(),
            now,
            Guid.NewGuid());

        Assert.True(file.TryArchive(ownerId, now.AddMinutes(1)));
        Assert.True(file.IsArchived);
        Assert.Equal(ownerId, file.ArchivedByEmployeeId);
        Assert.False(file.TryArchive(ownerId, now.AddMinutes(2)));
        Assert.Equal(now.AddMinutes(1), file.ArchivedAt);

        Assert.Throws<FilesRepositoryDomainException>(() =>
            file.Rename("Nope", null, now.AddMinutes(3)));
        Assert.Throws<FilesRepositoryDomainException>(() =>
            file.ReplaceCurrentVersion(Guid.NewGuid(), now.AddMinutes(3)));

        Assert.True(file.TryRestore(now.AddMinutes(4)));
        Assert.False(file.IsArchived);
        Assert.Null(file.ArchivedAt);
        Assert.Null(file.ArchivedByEmployeeId);
        Assert.False(file.TryRestore(now.AddMinutes(5)));

        file.Rename("Renamed", "Updated", now.AddMinutes(6));
        Assert.Equal("Renamed", file.DisplayName);
        Assert.Equal("Updated", file.Description);
    }

    [Fact]
    public void Repository_file_exposes_uuid_concurrency_token_without_domain_rotation()
    {
        var token = Guid.NewGuid();
        var file = new RepositoryFile(
            Guid.NewGuid(),
            "Doc",
            null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            token);

        Assert.IsAssignableFrom<IOptimisticallyConcurrent>(file);
        file.Rename("Still Same Token", null, DateTimeOffset.UtcNow);
        Assert.Equal(token, file.RowVersion);
        // Rotation is owned by InternalSystemDbContext.PrepareChanges on Added/Modified saves.
    }

    [Fact]
    public void Version_number_must_be_positive_and_ids_required()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RepositoryFileVersion(
                Guid.NewGuid(),
                Guid.NewGuid(),
                0,
                Guid.NewGuid(),
                "a.pdf",
                Guid.NewGuid(),
                DateTimeOffset.UtcNow));

        Assert.Throws<ArgumentException>(() =>
            new RepositoryFileVersion(
                Guid.Empty,
                Guid.NewGuid(),
                1,
                Guid.NewGuid(),
                "a.pdf",
                Guid.NewGuid(),
                DateTimeOffset.UtcNow));
    }
}
