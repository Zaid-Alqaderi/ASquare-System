using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Application;
using A.Square.InternalSystem.Modules.Employment.Domain;

namespace A.Square.InternalSystem.Feature11.Tests;

public sealed class EmploymentPortalServiceTests
{
    private static readonly Guid CeoId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid EmployeeId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Now = new(2026, 8, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Employment_portal_rejects_non_ceo_before_loading_employees()
    {
        var authorization = new TestEmploymentAuthorization();
        authorization.Add(EmployeeId, isActive: true, isCeo: false);
        var repository = new TestEmploymentRepository(EmployeeSnapshot(EmployeeId));
        var service = CreateService(repository, authorization);

        await Assert.ThrowsAsync<EmploymentAccessDeniedException>(() => service.ListAsync(EmployeeId, CancellationToken.None));
        Assert.False(repository.ListCalled);
    }

    [Fact]
    public async Task Activation_requires_identity_link_and_records_status_history()
    {
        var authorization = new TestEmploymentAuthorization();
        authorization.Add(CeoId, isActive: true, isCeo: true);
        var repository = new TestEmploymentRepository(EmployeeSnapshot(EmployeeId));
        var service = CreateService(repository, authorization);
        var operationId = Guid.NewGuid();
        var command = new EmployeeMutationCommand(
            CeoId,
            EmployeeId,
            1,
            "Authentication setup completed",
            operationId,
            Guid.NewGuid());

        await Assert.ThrowsAsync<EmploymentPrerequisiteException>(() => service.ActivateAsync(command, CancellationToken.None));

        repository.ActiveIdentityLink = true;
        var activated = await service.ActivateAsync(command, CancellationToken.None);

        Assert.Equal(EmploymentStatus.Active, activated.EmploymentStatus);
        Assert.Equal(2, activated.RowVersion);
        var history = Assert.Single(activated.StatusHistory);
        Assert.Equal(EmploymentStatus.PendingOnboarding, history.PreviousStatus);
        Assert.Equal(EmploymentStatus.Active, history.NewStatus);
        Assert.Equal(operationId, history.OperationId);
        Assert.Equal(1, repository.ActivateCalls);
    }

    [Fact]
    public async Task Employee_domain_deactivation_does_not_delete_identity_or_employment_history()
    {
        var employee = new Employee(
            EmployeeId,
            "E-001",
            "Employee",
            "employee@example.com",
            EmploymentStatus.Active,
            Now.AddDays(-10),
            CeoId,
            Now.AddDays(-10));

        employee.Deactivate(Now);

        Assert.Equal(EmploymentStatus.Deactivated, employee.EmploymentStatus);
        Assert.Equal(Now, employee.DeactivatedAt);
        Assert.Equal(2, employee.RowVersion);
    }

    [Fact]
    public void Pending_employee_can_be_deactivated_without_being_hard_deleted()
    {
        var employee = new Employee(
            EmployeeId,
            "E-001",
            "Pending employee",
            "pending@example.com",
            EmploymentStatus.PendingOnboarding,
            Now,
            CeoId,
            Now);

        employee.Deactivate(Now.AddMinutes(1));

        Assert.Equal(EmploymentStatus.Deactivated, employee.EmploymentStatus);
        Assert.Equal(Now.AddMinutes(1), employee.DeactivatedAt);
    }

    private static EmploymentPortalService CreateService(
        TestEmploymentRepository repository,
        TestEmploymentAuthorization authorization) =>
        new(
            repository,
            authorization,
            new EmploymentValidator(new EmploymentPolicy()),
            new FixedTimeProvider(Now));

    private static EmploymentEmployeeSnapshot EmployeeSnapshot(Guid employeeId) =>
        new(
            employeeId,
            "E-001",
            "Employee",
            "employee@example.com",
            EmploymentStatus.PendingOnboarding,
            Now.AddDays(-1),
            null,
            null,
            CeoId,
            Now.AddDays(-1),
            Now.AddDays(-1),
            1,
            null,
            null,
            [],
            [],
            [],
            [],
            [],
            []);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class TestEmploymentAuthorization : IEmploymentAuthorization
    {
        private readonly Dictionary<Guid, EmploymentAuthorizationSnapshot> _actors = [];

        public void Add(Guid employeeId, bool isActive, bool isCeo) =>
            _actors[employeeId] = new EmploymentAuthorizationSnapshot(employeeId, isActive, isCeo);

        public Task<EmploymentAuthorizationSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
            Task.FromResult<EmploymentAuthorizationSnapshot?>(
                _actors.TryGetValue(employeeId, out var actor) ? actor : null);
    }

    private sealed class TestEmploymentRepository(EmploymentEmployeeSnapshot initial) : IEmploymentRepository
    {
        private EmploymentEmployeeSnapshot _employee = initial;

        public bool ActiveIdentityLink { get; set; }

        public bool ListCalled { get; private set; }

        public int ActivateCalls { get; private set; }

        public Task<IReadOnlyList<EmploymentEmployeeSnapshot>> ListAsync(CancellationToken cancellationToken)
        {
            ListCalled = true;
            return Task.FromResult<IReadOnlyList<EmploymentEmployeeSnapshot>>([_employee]);
        }

        public Task<EmploymentEmployeeSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
            Task.FromResult<EmploymentEmployeeSnapshot?>(employeeId == _employee.Id ? _employee : null);

        public Task<bool> HasActiveIdentityLinkAsync(Guid employeeId, CancellationToken cancellationToken) =>
            Task.FromResult(ActiveIdentityLink);

        public Task<bool> HasStatusOperationAsync(Guid employeeId, Guid operationId, CancellationToken cancellationToken) =>
            Task.FromResult(_employee.StatusHistory.Any(history => history.OperationId == operationId));

        public Task<IReadOnlyDictionary<string, Role>> GetRolesByCodeAsync(IReadOnlyCollection<string> roleCodes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, Role>>(new Dictionary<string, Role>(StringComparer.OrdinalIgnoreCase));

        public Task<bool> IsActiveDepartmentAsync(Guid departmentId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> IsActiveOrganizationalGroupAsync(Guid organizationalGroupId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> HasActiveCommitteeMembershipAsync(Guid employeeId, Guid organizationalGroupId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> HasActiveCeoAsync(Guid excludingEmployeeId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> HasActiveHeadForDepartmentAsync(Guid departmentId, Guid excludingEmployeeId, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<int> CountActiveRoleAsync(string roleCode, CancellationToken cancellationToken) => Task.FromResult(0);

        public Task CreateAsync(Employee employee, EmployeeJobAssignment jobAssignment, EmployeeDepartmentMembership? departmentMembership, IReadOnlyCollection<EmployeeRoleAssignment> roleAssignments, EmploymentChangeSet changeSet, EmployeeStatusHistory statusHistory, AuditEvent auditEvent, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task ActivateAsync(Guid employeeId, long expectedRowVersion, EmployeeStatusHistory statusHistory, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken)
        {
            ActivateCalls++;
            _employee = _employee with
            {
                EmploymentStatus = statusHistory.NewStatus,
                ActivatedAt = _employee.ActivatedAt ?? statusHistory.ChangedAt,
                UpdatedAt = statusHistory.ChangedAt,
                RowVersion = _employee.RowVersion + 1,
                StatusHistory = [.. _employee.StatusHistory, new EmployeeStatusHistorySnapshot(
                    statusHistory.Id,
                    statusHistory.PreviousStatus,
                    statusHistory.NewStatus,
                    statusHistory.Reason,
                    statusHistory.ChangedByEmployeeId,
                    statusHistory.ChangedAt,
                    statusHistory.OperationId)],
            };
            return Task.CompletedTask;
        }

        public Task DeactivateAsync(Guid employeeId, long expectedRowVersion, DateTimeOffset changedAt, EmployeeStatusHistory statusHistory, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task PromoteAsync(Guid employeeId, long expectedRowVersion, EmployeeJobAssignment newJobAssignment, DateTimeOffset changedAt, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task TransferAsync(Guid employeeId, long expectedRowVersion, EmployeeDepartmentMembership newMembership, DateTimeOffset changedAt, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task RevokeDepartmentAsync(Guid employeeId, long expectedRowVersion, DateTimeOffset changedAt, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task AssignRoleAsync(Guid employeeId, long expectedRowVersion, EmployeeRoleAssignment roleAssignment, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task RevokeRoleAsync(Guid employeeId, long expectedRowVersion, Guid roleId, DateTimeOffset changedAt, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task AssignCommitteeMembershipAsync(Guid employeeId, long expectedRowVersion, OrganizationalGroupMembership membership, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task RevokeCommitteeMembershipAsync(Guid employeeId, long expectedRowVersion, Guid organizationalGroupId, DateTimeOffset changedAt, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task HandoverCeoAsync(Guid outgoingEmployeeId, long outgoingExpectedRowVersion, Guid incomingEmployeeId, long incomingExpectedRowVersion, Guid ceoRoleId, DateTimeOffset changedAt, EmploymentChangeSet changeSet, AuditEvent auditEvent, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
