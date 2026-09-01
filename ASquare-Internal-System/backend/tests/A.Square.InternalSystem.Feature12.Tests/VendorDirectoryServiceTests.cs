using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Vendors.Application;
using A.Square.InternalSystem.Modules.Vendors.Domain;

namespace A.Square.InternalSystem.Feature12.Tests;

public sealed class VendorDirectoryServiceTests
{
    private static readonly Guid EmployeeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid VendorId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Now = new(2026, 8, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Administration_committee_member_can_view_but_cannot_mutate()
    {
        var authorization = new TestVendorAuthorization(new VendorAuthorizationSnapshot(
            EmployeeId,
            IsActive: true,
            IsCeo: false,
            IsEventsHead: false,
            IsEventsEmployee: false,
            IsAdministrationCommitteeMember: true));
        var repository = new TestVendorRepository(VendorSnapshot());
        var service = CreateService(repository, authorization);

        var visible = await service.ListAsync(EmployeeId, includeArchived: false, CancellationToken.None);

        Assert.Single(visible);
        Assert.True(repository.ListCalled);
        await Assert.ThrowsAsync<VendorAccessDeniedException>(() => service.CreateAsync(
            new CreateVendorCommand(
                EmployeeId,
                "New vendor",
                "Consulting",
                null,
                null,
                null,
                VendorStatus.Active,
                [],
                [],
                [],
                Guid.NewGuid()),
            CancellationToken.None));
        Assert.Equal(0, repository.CreateCalls);
    }

    [Fact]
    public async Task Non_events_employee_cannot_view_the_directory()
    {
        var authorization = new TestVendorAuthorization(new VendorAuthorizationSnapshot(
            EmployeeId,
            IsActive: true,
            IsCeo: false,
            IsEventsHead: false,
            IsEventsEmployee: false,
            IsAdministrationCommitteeMember: false));
        var repository = new TestVendorRepository(VendorSnapshot());
        var service = CreateService(repository, authorization);

        await Assert.ThrowsAsync<VendorAccessDeniedException>(() => service.ListAsync(EmployeeId, false, CancellationToken.None));
        Assert.False(repository.ListCalled);
    }

    [Fact]
    public async Task Archive_hides_vendor_from_default_list_and_restore_reactivates_it()
    {
        var authorization = new TestVendorAuthorization(new VendorAuthorizationSnapshot(
            EmployeeId,
            IsActive: true,
            IsCeo: true,
            IsEventsHead: false,
            IsEventsEmployee: false,
            IsAdministrationCommitteeMember: false));
        var repository = new TestVendorRepository(VendorSnapshot());
        var service = CreateService(repository, authorization);

        var archived = await service.ArchiveAsync(
            new VendorMutationCommand(EmployeeId, VendorId, 1, Guid.NewGuid()),
            CancellationToken.None);
        Assert.Equal(VendorStatus.Archived, archived.Status);
        Assert.Empty(await service.ListAsync(EmployeeId, includeArchived: false, CancellationToken.None));

        var restored = await service.RestoreAsync(
            new VendorMutationCommand(EmployeeId, VendorId, archived.RowVersion, Guid.NewGuid()),
            CancellationToken.None);
        Assert.Equal(VendorStatus.Active, restored.Status);
        Assert.Single(await service.ListAsync(EmployeeId, includeArchived: false, CancellationToken.None));
    }

    private static VendorDirectoryService CreateService(
        TestVendorRepository repository,
        TestVendorAuthorization authorization) =>
        new(
            repository,
            authorization,
            new VendorValidator(new VendorPolicy()),
            new FixedTimeProvider(Now));

    private static VendorSnapshot VendorSnapshot(VendorStatus status = VendorStatus.Active, long rowVersion = 1) =>
        new(
            VendorId,
            "Example vendor",
            "Consulting",
            "Internal description",
            "Amman",
            "Internal notes",
            status,
            EmployeeId,
            Now,
            Now,
            status == VendorStatus.Archived ? Now : null,
            status == VendorStatus.Archived ? EmployeeId : null,
            rowVersion,
            [],
            [],
            []);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class TestVendorAuthorization(VendorAuthorizationSnapshot snapshot) : IVendorAuthorization
    {
        public Task<VendorAuthorizationSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
            Task.FromResult<VendorAuthorizationSnapshot?>(employeeId == snapshot.EmployeeId ? snapshot : null);
    }

    private sealed class TestVendorRepository(VendorSnapshot initial) : IVendorRepository
    {
        private VendorSnapshot _vendor = initial;

        public bool ListCalled { get; private set; }

        public int CreateCalls { get; private set; }

        public Task<IReadOnlyList<VendorSnapshot>> ListAsync(bool includeArchived, CancellationToken cancellationToken)
        {
            ListCalled = true;
            var vendors = includeArchived || _vendor.Status != VendorStatus.Archived
                ? new[] { _vendor }
                : Array.Empty<VendorSnapshot>();
            return Task.FromResult<IReadOnlyList<VendorSnapshot>>(vendors);
        }

        public Task<VendorSnapshot?> GetAsync(Guid vendorId, CancellationToken cancellationToken) =>
            Task.FromResult<VendorSnapshot?>(vendorId == _vendor.Id ? _vendor : null);

        public Task CreateAsync(Vendor vendor, IReadOnlyCollection<VendorContact> contacts, IReadOnlyCollection<VendorServiceOffering> serviceOfferings, IReadOnlyCollection<VendorLink> links, AuditEvent auditEvent, CancellationToken cancellationToken)
        {
            CreateCalls++;
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Guid vendorId, long expectedRowVersion, Vendor vendorValues, IReadOnlyCollection<VendorContact> contacts, IReadOnlyCollection<VendorServiceOffering> serviceOfferings, IReadOnlyCollection<VendorLink> links, DateTimeOffset updatedAt, AuditEvent auditEvent, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task ArchiveAsync(Guid vendorId, long expectedRowVersion, Guid archivedByEmployeeId, DateTimeOffset archivedAt, AuditEvent auditEvent, CancellationToken cancellationToken)
        {
            _vendor = _vendor with
            {
                Status = VendorStatus.Archived,
                ArchivedAt = archivedAt,
                ArchivedByEmployeeId = archivedByEmployeeId,
                UpdatedAt = archivedAt,
                RowVersion = _vendor.RowVersion + 1,
            };
            return Task.CompletedTask;
        }

        public Task RestoreAsync(Guid vendorId, long expectedRowVersion, DateTimeOffset restoredAt, AuditEvent auditEvent, CancellationToken cancellationToken)
        {
            _vendor = _vendor with
            {
                Status = VendorStatus.Active,
                ArchivedAt = null,
                ArchivedByEmployeeId = null,
                UpdatedAt = restoredAt,
                RowVersion = _vendor.RowVersion + 1,
            };
            return Task.CompletedTask;
        }
    }
}
