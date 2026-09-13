using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Employment.Application;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseDevelopmentSampleDataService(
    InternalSystemDbContext database,
    ICalendarCommandService calendarCommands,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider,
    IHostEnvironment hostEnvironment)
    : IDevelopmentSampleDataService
{
    public const string SampleDepartmentMeetingTitle = "[DEV-SAMPLE] Department standup";
    public const string SampleClientMeetingTitle = "[DEV-SAMPLE] Client review";
    public const string SampleOnSiteMeetingTitle = "[DEV-SAMPLE] On-site visit";
    public const string SampleEventTitle = "[DEV-SAMPLE] Company event";
    public const string SampleProjectTitle = "[DEV-SAMPLE] Company-wide project";

    public async Task<CompanyBootstrapResult> SeedAsync(CancellationToken cancellationToken = default)
    {
        if (BootstrapEnvironmentGuard.RefuseUnlessDevelopment(hostEnvironment, "Development sample seed") is { } refused)
        {
            return refused;
        }

        var ceo = await database.EmployeeRoleAssignments.AsNoTracking()
            .Where(assignment =>
                assignment.EndedAt == null &&
                assignment.RoleId == FoundationReferenceData.Roles.CeoId)
            .Select(assignment => assignment.EmployeeId)
            .SingleOrDefaultAsync(cancellationToken);
        if (ceo == Guid.Empty)
        {
            return CompanyBootstrapResult.Validation(
                [new("actors", "Company bootstrap must supply an active CEO before sample seeding.")]);
        }

        var caller = await CalendarAuthorizationContextLoader.LoadActiveAsync(database, ceo, cancellationToken);
        if (caller is null)
        {
            return CompanyBootstrapResult.Validation(
                [new("actors", "Bootstrap CEO must be an active employee with loadable authorization context.")]);
        }

        var created = 0;
        var matched = 0;

        matched += await EnsureCalendarSampleAsync(
            ceo,
            SampleDepartmentMeetingTitle,
            () => new CalendarCreateDocument
            {
                EntryType = CalendarEntryTypes.DepartmentMeeting,
                Title = SampleDepartmentMeetingTitle,
                IsAllDay = false,
                StartsAt = DateTimeOffset.Parse("2026-10-01T09:00:00Z"),
                EndsAt = DateTimeOffset.Parse("2026-10-01T10:00:00Z"),
                TimeZoneId = "Etc/UTC",
                LocationType = CalendarLocationTypes.Physical,
                LocationText = "HQ",
                DepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
            },
            onCreated: count => created += count,
            cancellationToken);

        matched += await EnsureCalendarSampleAsync(
            ceo,
            SampleClientMeetingTitle,
            () => new CalendarCreateDocument
            {
                EntryType = CalendarEntryTypes.ClientMeeting,
                Title = SampleClientMeetingTitle,
                IsAllDay = false,
                StartsAt = DateTimeOffset.Parse("2026-10-02T13:00:00Z"),
                EndsAt = DateTimeOffset.Parse("2026-10-02T14:00:00Z"),
                TimeZoneId = "Etc/UTC",
                LocationType = CalendarLocationTypes.Online,
                OnlineMeetingUrl = "https://example.invalid/meet/dev-sample",
                ClientNameSnapshot = "Example Client",
            },
            onCreated: count => created += count,
            cancellationToken);

        matched += await EnsureCalendarSampleAsync(
            ceo,
            SampleOnSiteMeetingTitle,
            () => new CalendarCreateDocument
            {
                EntryType = CalendarEntryTypes.OnSiteMeeting,
                Title = SampleOnSiteMeetingTitle,
                IsAllDay = false,
                StartsAt = DateTimeOffset.Parse("2026-10-03T11:00:00Z"),
                EndsAt = DateTimeOffset.Parse("2026-10-03T12:00:00Z"),
                TimeZoneId = "Etc/UTC",
                LocationType = CalendarLocationTypes.Physical,
                LocationText = "Client campus",
                ClientNameSnapshot = "Example Client",
            },
            onCreated: count => created += count,
            cancellationToken);

        matched += await EnsureCalendarSampleAsync(
            ceo,
            SampleEventTitle,
            () => new CalendarCreateDocument
            {
                EntryType = CalendarEntryTypes.EventDate,
                Title = SampleEventTitle,
                IsAllDay = true,
                StartDate = new DateOnly(2026, 10, 10),
                EndDate = new DateOnly(2026, 10, 10),
                LocationType = CalendarLocationTypes.Physical,
                LocationText = "Auditorium",
                DepartmentId = FoundationReferenceData.Departments.EventsId,
            },
            onCreated: count => created += count,
            cancellationToken);

        matched += await EnsureCalendarSampleAsync(
            ceo,
            SampleProjectTitle,
            () => new CalendarCreateDocument
            {
                EntryType = CalendarEntryTypes.Project,
                Title = SampleProjectTitle,
                IsAllDay = true,
                StartDate = new DateOnly(2026, 10, 1),
                EndDate = new DateOnly(2026, 12, 31),
                LocationType = CalendarLocationTypes.Unspecified,
                ProjectScope = "CompanyWide",
            },
            onCreated: count => created += count,
            cancellationToken);

        var departmentMeetingId = await database.CalendarEntries.AsNoTracking()
            .Where(entry => entry.Title == SampleDepartmentMeetingTitle)
            .Select(entry => entry.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (departmentMeetingId != Guid.Empty)
        {
            var detailsExist = await database.MeetingDetails.AsNoTracking()
                .AnyAsync(details => details.CalendarEntryId == departmentMeetingId, cancellationToken);
            if (detailsExist)
            {
                matched++;
            }
            else
            {
                var meetingDetails = new DatabaseMeetingDetailsCommandService(
                    database,
                    new FixedEmployeeResolver(caller),
                    new FixedIdentityAccessor(ceo),
                    new DatabaseCalendarMeetingDetailsParentAccess(database),
                    auditWriter,
                    timeProvider);
                var gate = await meetingDetails.BeginMutationAsync(ceo, departmentMeetingId, cancellationToken);
                if (gate is MeetingDetailsMutationGateResult.Proceed proceed)
                {
                    var create = await meetingDetails.CreateAfterGateAsync(
                        ceo,
                        proceed.Parent,
                        new MeetingDetailsCreateDocument(
                            "Sample summary",
                            null,
                            [new MeetingDetailsDiscussionPointInput("Kickoff notes")],
                            [new MeetingDetailsDecisionInput("Ship sample marker seeding")],
                            [new MeetingDetailsActionItemInput("Follow up", ceo, new DateOnly(2026, 10, 15))]),
                        cancellationToken);
                    if (create is MeetingDetailsCreateResult.Success)
                    {
                        created++;
                    }
                    else
                    {
                        await meetingDetails.AbortMutationAsync(cancellationToken);
                        return CompanyBootstrapResult.Unexpected($"Meeting Details sample create failed: {create.GetType().Name}");
                    }
                }
                else
                {
                    return CompanyBootstrapResult.Unexpected($"Meeting Details sample gate failed: {gate.GetType().Name}");
                }
            }
        }

        return CompanyBootstrapResult.Success("Development sample seed completed.", created, matched);
    }

    private async Task<int> EnsureCalendarSampleAsync(
        Guid callerEmployeeId,
        string title,
        Func<CalendarCreateDocument> documentFactory,
        Action<int> onCreated,
        CancellationToken cancellationToken)
    {
        var exists = await database.CalendarEntries.AsNoTracking()
            .AnyAsync(entry => entry.Title == title, cancellationToken);
        if (exists)
        {
            return 1;
        }

        var result = await calendarCommands.CreateAsync(callerEmployeeId, documentFactory(), cancellationToken);
        if (result is CalendarCreateResult.Success)
        {
            onCreated(1);
            return 0;
        }

        throw new InvalidOperationException(
            $"Failed to create sample calendar entry '{title}': {DescribeCreateResult(result)}");
    }

    private static string DescribeCreateResult(CalendarCreateResult result) =>
        result switch
        {
            CalendarCreateResult.ValidationFailed failed => $"ValidationFailed: {failed.Detail}",
            CalendarCreateResult.Denied => "Denied",
            _ => result.GetType().Name,
        };

    private sealed class FixedIdentityAccessor(Guid employeeId) : IExternalRequestIdentityAccessor
    {
        public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new ExternalRequestIdentity(
                true,
                "development-sample",
                null,
                employeeId.ToString("N")));
    }

    private sealed class FixedEmployeeResolver(CurrentEmployeeAuthorizationContext context)
        : ICurrentEmployeeContextResolver
    {
        public Task<CurrentEmployeeAuthorizationContext?> ResolveAsync(
            ExternalRequestIdentity identity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<CurrentEmployeeAuthorizationContext?>(context);
    }
}
