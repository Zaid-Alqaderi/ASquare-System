using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// Direct SharedAuditEventWriter boundary tests for version-1 action contracts and value schemas.
/// </summary>
public sealed class SharedAuditEventWriterValueSchemaTests
{
    private static readonly Guid ActorId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ResourceId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid DetailsId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid ParticipantId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid ParticipantId2 = Guid.Parse("dddddddd-dddd-dddd-dddd-ddddddddddde");
    private static readonly Guid CreatorId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid MarketingDepartmentId = WellKnownDepartmentIds.Marketing;
    private static readonly Guid EventsDepartmentId = WellKnownDepartmentIds.Events;

    private static Task Append(SharedAuditEventWriter writer, SharedAuditEventAppendRequest request) =>
        writer.AppendAsync(request, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Legitimate_profiles_calendar_and_meeting_details_builders_pass_writer()
    {
        await using var database = CreateTrackingContext();
        var writer = new SharedAuditEventWriter(database);
        var now = DateTimeOffset.UtcNow;

        using var profileBefore = JsonDocument.Parse(
            """{"professional_biography":null,"work_phone":null}""");
        using var profileAfter = JsonDocument.Parse(
            """{"professional_biography":"Updated bio","work_phone":"+1-555-0100"}""");
        await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, profileBefore, profileAfter, now));
        await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileCeoUpdated, profileBefore, profileAfter, now));
        await Append(writer, ProfilesDenied(now));

        using var profileClearBefore = JsonDocument.Parse(
            """{"professional_biography":"Keep","work_phone":"+1-555-0100"}""");
        using var profileClearAfter = JsonDocument.Parse(
            """{"professional_biography":"Keep","work_phone":null}""");
        await Append(
            writer,
            ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, profileClearBefore, profileClearAfter, now));

        foreach (var entryType in new[]
                 {
                     CalendarEntryTypes.DepartmentMeeting,
                     CalendarEntryTypes.EventDate,
                     CalendarEntryTypes.ClientMeeting,
                     CalendarEntryTypes.OnSiteMeeting,
                     CalendarEntryTypes.Project,
                 })
        {
            var entry = NewCalendarEntry(entryType);
            IReadOnlyList<CalendarAuditParticipantItem>? participants =
                entryType == CalendarEntryTypes.Project
                    ? Array.Empty<CalendarAuditParticipantItem>()
                    :
                    [
                        CalendarAuditSnapshots.InternalItem(
                            ParticipantId,
                            CalendarParticipantRoles.Organizer,
                            CreatorId),
                    ];
            using var createdAfter = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry, participants);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, createdAfter, now));
        }

        var updateEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
        using var updateBefore = CalendarAuditSnapshots.BuildSafeEntrySnapshot(updateEntry);
        updateEntry.Title = "Renamed";
        using var updateAfter = CalendarAuditSnapshots.BuildSafeEntrySnapshot(updateEntry, changedFields: ["title"]);
        await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryUpdated, updateBefore, updateAfter, now));

        var lifeEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
        using var lifeBefore = CalendarAuditSnapshots.BuildLifecycleSnapshot(lifeEntry);
        lifeEntry.Status = CalendarEntryStatuses.Cancelled;
        lifeEntry.CancelledByEmployeeId = CreatorId;
        lifeEntry.CancelledAt = now;
        using var lifeAfter = CalendarAuditSnapshots.BuildLifecycleSnapshot(lifeEntry);
        await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCancelled, lifeBefore, lifeAfter, now));

        var archiveEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
        archiveEntry.Status = CalendarEntryStatuses.Cancelled;
        archiveEntry.CancelledByEmployeeId = CreatorId;
        archiveEntry.CancelledAt = now;
        using var archiveBefore = CalendarAuditSnapshots.BuildLifecycleSnapshot(archiveEntry);
        archiveEntry.Status = CalendarEntryStatuses.Archived;
        archiveEntry.ArchivedByEmployeeId = CreatorId;
        archiveEntry.ArchivedAt = now.AddMinutes(1);
        using var archiveAfter = CalendarAuditSnapshots.BuildLifecycleSnapshot(archiveEntry);
        await Append(
            writer,
            CalendarSuccess(CalendarAuditCodes.CalendarEntryArchived, archiveBefore, archiveAfter, now));

        var restoreEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
        restoreEntry.Status = CalendarEntryStatuses.Archived;
        restoreEntry.ArchivedByEmployeeId = CreatorId;
        restoreEntry.ArchivedAt = now;
        using var restoreBefore = CalendarAuditSnapshots.BuildLifecycleSnapshot(restoreEntry);
        restoreEntry.Status = CalendarEntryStatuses.Scheduled;
        restoreEntry.ArchivedByEmployeeId = null;
        restoreEntry.ArchivedAt = null;
        using var restoreAfter = CalendarAuditSnapshots.BuildLifecycleSnapshot(restoreEntry);
        await Append(
            writer,
            CalendarSuccess(CalendarAuditCodes.CalendarEntryRestored, restoreBefore, restoreAfter, now));

        var beforeParticipants = new[]
        {
            CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId),
        };
        var afterParticipants = new[]
        {
            CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId),
            CalendarAuditSnapshots.InternalItem(ParticipantId2, CalendarParticipantRoles.Attendee, ActorId),
        };
        using var participantsBefore = CalendarAuditSnapshots.BuildParticipantsSnapshot(beforeParticipants);
        using var participantsAfter = CalendarAuditSnapshots.BuildParticipantsSnapshot(afterParticipants);
        await Append(
            writer,
            CalendarSuccess(CalendarAuditCodes.CalendarParticipantsChanged, participantsBefore, participantsAfter, now));

        await Append(
            writer,
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                ActorId,
                CalendarAuditCodes.ModuleCode,
                CalendarAuditCodes.CalendarEntryCreateDenied,
                CalendarAuditCodes.ResourceType,
                ResourceId: null,
                SharedAuditOutcomes.Denied,
                null,
                null,
                null,
                now));
        await Append(
            writer,
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                ActorId,
                CalendarAuditCodes.ModuleCode,
                CalendarAuditCodes.CalendarEntryManageDenied,
                CalendarAuditCodes.ResourceType,
                ResourceId,
                SharedAuditOutcomes.Denied,
                null,
                null,
                null,
                now));

        foreach (var entryType in new[] { "DepartmentMeeting", "ClientMeeting", "OnSiteMeeting" })
        {
            using var mdAfter = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                entryType,
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            await Append(writer, MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsCreated, null, mdAfter, now));
        }

        using var mdBefore = MeetingDetailsAuditSnapshots.BuildStateMetadata(
            ResourceId,
            DetailsId,
            "DepartmentMeeting",
            true,
            false,
            1,
            0,
            0,
            CreatorId);
        using var mdUpdated = MeetingDetailsAuditSnapshots.BuildStateMetadata(
            ResourceId,
            DetailsId,
            "DepartmentMeeting",
            true,
            true,
            1,
            0,
            0,
            CreatorId,
            ["additional_notes"]);
        await Append(
            writer,
            MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsUpdated, mdBefore, mdUpdated, now));
        await Append(
            writer,
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                ActorId,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsManageDenied,
                MeetingDetailsAuditCodes.ResourceType,
                ResourceId,
                SharedAuditOutcomes.Denied,
                null,
                null,
                null,
                now));

        Assert.Equal(21, database.ChangeTracker.Entries<SharedAuditEvent>().Count());
    }

    [Theory]
    [InlineData("""{"professional_biography":123,"work_phone":null}""")]
    [InlineData("""{"professional_biography":null,"work_phone":true}""")]
    [InlineData("""{"professional_biography":["x"],"work_phone":null}""")]
    public async Task Profiles_rejects_wrong_json_types(string afterJson)
    {
        await AssertRejectedAsync(async writer =>
        {
            using var before = JsonDocument.Parse("""{"professional_biography":null,"work_phone":null}""");
            using var after = JsonDocument.Parse(afterJson);
            await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, before, after, DateTimeOffset.UtcNow));
        });
    }

    [Theory]
    [InlineData("""{"professional_biography":" padded","work_phone":null}""")]
    [InlineData("""{"professional_biography":"padded ","work_phone":null}""")]
    [InlineData("""{"professional_biography":"","work_phone":null}""")]
    [InlineData("""{"professional_biography":null,"work_phone":" 555-0100"}""")]
    [InlineData("""{"professional_biography":null,"work_phone":""}""")]
    [InlineData("""{"professional_biography":null,"work_phone":"abc"}""")]
    [InlineData("""{"professional_biography":null,"work_phone":"123456"}""")]
    [InlineData("""{"professional_biography":null,"work_phone":"1234567890123456"}""")]
    [InlineData("""{"professional_biography":null,"work_phone":"١٢٣٤٥٦٧"}""")]
    [InlineData("""{"professional_biography":null,"work_phone":"+()- "}""")]
    public async Task Profiles_rejects_noncanonical_or_invalid_field_values(string afterJson)
    {
        await AssertRejectedAsync(async writer =>
        {
            using var before = JsonDocument.Parse("""{"professional_biography":null,"work_phone":null}""");
            using var after = JsonDocument.Parse(afterJson);
            await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, before, after, DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Profiles_rejects_oversized_biography_and_identical_before_after()
    {
        var oversized = new string('a', 2001);
        await AssertRejectedAsync(async writer =>
        {
            using var before = JsonDocument.Parse("""{"professional_biography":null,"work_phone":null}""");
            using var after = JsonDocument.Parse(
                "{\"professional_biography\":\"" + oversized + "\",\"work_phone\":null}");
            await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var before = JsonDocument.Parse("""{"professional_biography":"Same","work_phone":null}""");
            using var after = JsonDocument.Parse("""{"professional_biography":"Same","work_phone":null}""");
            await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, before, after, DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Profiles_accepts_one_field_change_and_clearing_to_null()
    {
        await using var database = CreateTrackingContext();
        var writer = new SharedAuditEventWriter(database);
        using var before = JsonDocument.Parse("""{"professional_biography":"A","work_phone":"+15550100"}""");
        using var afterBio = JsonDocument.Parse("""{"professional_biography":"B","work_phone":"+15550100"}""");
        using var afterClear = JsonDocument.Parse("""{"professional_biography":null,"work_phone":"+15550100"}""");
        await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, before, afterBio, DateTimeOffset.UtcNow));
        await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileCeoUpdated, before, afterClear, DateTimeOffset.UtcNow));
        Assert.Equal(2, database.ChangeTracker.Entries<SharedAuditEvent>().Count());
    }

    [Fact]
    public async Task Writer_rejects_unknown_module_before_tracking()
    {
        await AssertRejectedAsync(writer => Append(
            writer,
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                ActorId,
                "UnknownModule",
                "UnknownAction",
                "UnknownResource",
                ResourceId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                DateTimeOffset.UtcNow)));
    }

    [Fact]
    public async Task Successful_create_and_self_actions_reject_actor_misattribution()
    {
        await AssertRejectedAsync(async writer =>
        {
            using var before = JsonDocument.Parse("""{"professional_biography":null,"work_phone":null}""");
            using var after = JsonDocument.Parse("""{"professional_biography":"Changed","work_phone":null}""");
            await Append(
                writer,
                ProfilesSuccess(
                    ProfilesAuditCodes.ProfileSelfUpdated,
                    before,
                    after,
                    DateTimeOffset.UtcNow,
                    actorId: ActorId));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
                entry,
                [CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId)]);
            await Append(
                writer,
                CalendarSuccess(
                    CalendarAuditCodes.CalendarEntryCreated,
                    null,
                    after,
                    DateTimeOffset.UtcNow,
                    actorId: ActorId));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            using var before = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);
            entry.Status = CalendarEntryStatuses.Cancelled;
            entry.CancelledByEmployeeId = CreatorId;
            entry.CancelledAt = DateTimeOffset.UtcNow;
            using var after = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);
            await Append(
                writer,
                CalendarSuccess(
                    CalendarAuditCodes.CalendarEntryCancelled,
                    before,
                    after,
                    DateTimeOffset.UtcNow,
                    actorId: ActorId));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            using var before = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);
            entry.Status = CalendarEntryStatuses.Archived;
            entry.ArchivedByEmployeeId = CreatorId;
            entry.ArchivedAt = DateTimeOffset.UtcNow;
            using var after = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);
            await Append(
                writer,
                CalendarSuccess(
                    CalendarAuditCodes.CalendarEntryArchived,
                    before,
                    after,
                    DateTimeOffset.UtcNow,
                    actorId: ActorId));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            await Append(
                writer,
                MeetingDetailsSuccess(
                    MeetingDetailsAuditCodes.MeetingDetailsCreated,
                    null,
                    after,
                    DateTimeOffset.UtcNow,
                    actorId: ActorId));
        });
    }

    [Fact]
    public async Task Calendar_rejects_project_and_timing_shape_violations()
    {
        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.Project);
            entry.IsAllDay = false;
            entry.StartDate = null;
            entry.EndDate = null;
            entry.StartsAt = new DateTimeOffset(2026, 9, 10, 9, 0, 0, TimeSpan.Zero);
            entry.EndsAt = new DateTimeOffset(2026, 9, 10, 10, 0, 0, TimeSpan.Zero);
            entry.TimeZoneId = "Etc/UTC";
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry, Array.Empty<CalendarAuditParticipantItem>());
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(MutateSafeEntryJson(
                "project_scope",
                "null",
                includeParticipants: false,
                includeChangedFieldsKey: false,
                entryTypeOverride: CalendarEntryTypes.Project));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            using var document = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
                entry,
                [CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId)]);
            using var after = JsonDocument.Parse(
                MutateParsed(document, "project_scope", "\"Department\""));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            entry.IsAllDay = true;
            entry.StartDate = new DateOnly(2026, 9, 10);
            entry.EndDate = new DateOnly(2026, 9, 10);
            entry.StartsAt = new DateTimeOffset(2026, 9, 10, 9, 0, 0, TimeSpan.Zero);
            entry.EndsAt = null;
            entry.TimeZoneId = "Etc/UTC";
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
                entry,
                [CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId)]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            entry.StartsAt = null;
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
                entry,
                [CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId)]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(MutateSafeEntryJson("start_date", "\"2026-02-30\"", includeParticipants: true));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            entry.EndsAt = entry.StartsAt;
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
                entry,
                [CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId)]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Calendar_rejects_location_participant_and_lifecycle_contract_violations()
    {
        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            entry.LocationType = CalendarLocationTypes.Physical;
            // has_location_text false because LocationText null — mismatches Physical.
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
                entry,
                [CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId)]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(SafeEntryWithParticipants(
                "[{\"participant_id\":\"" + ParticipantId2.ToString("D") +
                "\",\"kind\":\"External\"},{\"participant_id\":\"" + ParticipantId.ToString("D") +
                "\",\"kind\":\"Internal\",\"participant_role\":\"Organizer\"}]"));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(SafeEntryWithParticipants(
                "[{\"participant_id\":\"" + ParticipantId.ToString("D") +
                "\",\"kind\":\"Internal\",\"participant_role\":\"Organizer\"},{\"participant_id\":\"" +
                ParticipantId2.ToString("D") + "\",\"kind\":\"External\"}]"));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(SafeEntryWithParticipants(
                "[{\"participant_id\":\"" + ParticipantId.ToString("D") +
                "\",\"kind\":\"Internal\",\"participant_role\":\"Attendee\"},{\"participant_id\":\"" +
                ParticipantId2.ToString("D") +
                "\",\"kind\":\"Internal\",\"participant_role\":\"Organizer\"}]"));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(SafeEntryWithParticipants(
                "[{\"participant_id\":\"" + ParticipantId.ToString("D") +
                "\",\"kind\":\"Internal\",\"participant_role\":\"Organizer\"},{\"participant_id\":\"" +
                ParticipantId.ToString("D") +
                "\",\"kind\":\"External\"}]"));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            entry.Status = CalendarEntryStatuses.Cancelled;
            entry.CancelledByEmployeeId = CreatorId;
            entry.CancelledAt = DateTimeOffset.UtcNow;
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
                entry,
                [CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId)]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var beforeEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            beforeEntry.Status = CalendarEntryStatuses.Cancelled;
            beforeEntry.CancelledByEmployeeId = CreatorId;
            beforeEntry.CancelledAt = DateTimeOffset.UtcNow;
            using var before = CalendarAuditSnapshots.BuildLifecycleSnapshot(beforeEntry);
            beforeEntry.Status = CalendarEntryStatuses.Scheduled;
            beforeEntry.CancelledByEmployeeId = null;
            beforeEntry.CancelledAt = null;
            using var after = CalendarAuditSnapshots.BuildLifecycleSnapshot(beforeEntry);
            await Append(
                writer,
                CalendarSuccess(CalendarAuditCodes.CalendarEntryRestored, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            entry.Status = CalendarEntryStatuses.Cancelled;
            entry.CancelledByEmployeeId = CreatorId;
            entry.CancelledAt = new DateTimeOffset(2026, 9, 10, 12, 0, 0, TimeSpan.Zero);
            using var before = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);
            entry.Status = CalendarEntryStatuses.Archived;
            entry.ArchivedByEmployeeId = CreatorId;
            entry.ArchivedAt = new DateTimeOffset(2026, 9, 10, 11, 0, 0, TimeSpan.Zero);
            using var after = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);
            await Append(
                writer,
                CalendarSuccess(CalendarAuditCodes.CalendarEntryArchived, before, after, DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Calendar_rejects_update_noop_identity_drift_and_bad_changed_fields()
    {
        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            using var before = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry);
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry, changedFields: ["title"]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var beforeEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            var afterEntry = NewCalendarEntry(CalendarEntryTypes.OnSiteMeeting);
            afterEntry.Title = "Renamed";
            using var before = CalendarAuditSnapshots.BuildSafeEntrySnapshot(beforeEntry);
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(afterEntry, changedFields: ["title"]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var beforeEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            var afterEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            afterEntry.Title = "Renamed";
            using var before = CalendarAuditSnapshots.BuildSafeEntrySnapshot(beforeEntry);
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
                afterEntry,
                changedFields: ["description", "title"]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var participants = new[]
            {
                CalendarAuditSnapshots.InternalItem(ParticipantId, CalendarParticipantRoles.Organizer, CreatorId),
            };
            using var before = CalendarAuditSnapshots.BuildParticipantsSnapshot(participants);
            using var after = CalendarAuditSnapshots.BuildParticipantsSnapshot(participants);
            await Append(
                writer,
                CalendarSuccess(CalendarAuditCodes.CalendarParticipantsChanged, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var entry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
            entry.Status = CalendarEntryStatuses.Cancelled;
            entry.CancelledByEmployeeId = CreatorId;
            entry.CancelledAt = DateTimeOffset.UtcNow;
            using var before = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry);
            entry.Title = "Renamed while cancelled";
            using var after = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry, changedFields: ["title"]);
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryUpdated, before, after, DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Calendar_rejects_unicode_whitespace_only_required_text()
    {
        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(MutateSafeEntryJson("title", "\"\\u00a0\"", includeParticipants: true));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(MutateSafeEntryJson(
                "client_name_snapshot",
                "\"\\u00a0\"",
                includeParticipants: true,
                includeChangedFieldsKey: false,
                entryTypeOverride: CalendarEntryTypes.ClientMeeting));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Meeting_details_rejects_resource_aggregate_identity_and_changed_fields_violations()
    {
        await AssertRejectedAsync(async writer =>
        {
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            await Append(
                writer,
                MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                false,
                false,
                0,
                0,
                0,
                CreatorId);
            await Append(
                writer,
                MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var before = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
                "DepartmentMeeting",
                true,
                true,
                0,
                0,
                0,
                CreatorId,
                ["additional_notes"]);
            await Append(
                writer,
                MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var before = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "ClientMeeting",
                true,
                true,
                0,
                0,
                0,
                CreatorId,
                ["additional_notes"]);
            await Append(
                writer,
                MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var before = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId,
                ["decisions"]);
            await Append(
                writer,
                MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsUpdated, before, after, DateTimeOffset.UtcNow));
        });

        // Claiming additional_notes when neither snapshot has notes is not a redacted-only
        // text rewrite (MD-16); has_additional_notes stays false on both sides.
        await AssertRejectedAsync(async writer =>
        {
            using var before = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                1,
                0,
                0,
                CreatorId,
                ["additional_notes", "discussion_points"]);
            await Append(
                writer,
                MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var before = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                1,
                0,
                0,
                CreatorId);
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff"),
                DetailsId,
                "DepartmentMeeting",
                true,
                true,
                1,
                0,
                0,
                CreatorId,
                ["additional_notes"]);
            await Append(
                writer,
                MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsUpdated, before, after, DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Vendor_directory_accepts_redacted_builder_and_rejects_unsafe_snapshots()
    {
        await using (var database = CreateTrackingContext())
        {
            var writer = new SharedAuditEventWriter(database);
            var vendor = NewVendor();
            using var created = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(vendor);
            await Append(
                writer,
                VendorSuccess(VendorDirectoryAuditCodes.VendorCreated, null, created, DateTimeOffset.UtcNow));
            Assert.Single(database.ChangeTracker.Entries<SharedAuditEvent>());
        }

        foreach (var unsafeProperty in new[]
                 {
                     "\"display_name\":\"Secret Vendor\"",
                     "\"full_name\":\"Secret Contact\"",
                     "\"email\":\"secret@example.test\"",
                     "\"internal_notes\":\"Secret notes\"",
                 })
        {
            await AssertRejectedAsync(async writer =>
            {
                var vendor = NewVendor();
                using var safe = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(vendor);
                var json = safe.RootElement.GetRawText();
                using var unsafeSnapshot = JsonDocument.Parse(
                    json.Insert(json.Length - 1, $",{unsafeProperty}"));
                await Append(
                    writer,
                    VendorSuccess(
                        VendorDirectoryAuditCodes.VendorCreated,
                        null,
                        unsafeSnapshot,
                        DateTimeOffset.UtcNow));
            });
        }

        await AssertRejectedAsync(async writer =>
        {
            var vendor = NewVendor();
            using var before = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(vendor);
            using var after = VendorDirectoryAuditSnapshots.BuildSafeVendorSnapshot(
                vendor,
                changedFields: []);
            await Append(
                writer,
                VendorSuccess(
                    VendorDirectoryAuditCodes.VendorUpdated,
                    before,
                    after,
                    DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Retained_adversarial_schema_categories_reject_before_tracking()
    {
        await AssertRejectedAsync(async writer =>
        {
            using var before = JsonDocument.Parse("""{"professional_biography":null}""");
            using var after = JsonDocument.Parse("""{"professional_biography":"Changed","work_phone":null}""");
            await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var before = JsonDocument.Parse(
                """{"professional_biography":null,"work_phone":null,"display_name":"Leak"}""");
            using var after = JsonDocument.Parse("""{"professional_biography":"Changed","work_phone":null}""");
            await Append(writer, ProfilesSuccess(ProfilesAuditCodes.ProfileSelfUpdated, before, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(SafeEntryWithParticipants(
                "[{\"participant_id\":\"" + ParticipantId.ToString("D") +
                "\",\"kind\":\"Internal\",\"participant_role\":\"Organizer\",\"display_name\":\"Leak\"}]"));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(MutateSafeEntryJson(
                "active_participants",
                "[{\"participant_id\":\"" + ParticipantId.ToString("D") +
                "\",\"kind\":\"Internal\",\"participant_role\":\"Organizer\"},{\"participant_id\":\"" +
                ParticipantId2.ToString("D") +
                "\",\"kind\":\"External\",\"email\":\"secret@example.test\"}]",
                includeParticipants: true,
                includeChangedFieldsKey: false,
                entryTypeOverride: CalendarEntryTypes.ClientMeeting));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });

        foreach (var changedFieldsJson in new[]
                 {
                     "[]",
                     "[\"title\",\"title\"]",
                     "[\"title\",\"description\"]",
                     "[\"row_version\"]",
                 })
        {
            await AssertRejectedAsync(async writer =>
            {
                var beforeEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
                var afterEntry = NewCalendarEntry(CalendarEntryTypes.DepartmentMeeting);
                afterEntry.Title = "Renamed";
                using var before = CalendarAuditSnapshots.BuildSafeEntrySnapshot(beforeEntry);
                using var validAfter = CalendarAuditSnapshots.BuildSafeEntrySnapshot(afterEntry, changedFields: ["title"]);
                using var after = JsonDocument.Parse(MutateParsed(validAfter, "changed_fields", changedFieldsJson));
                await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryUpdated, before, after, DateTimeOffset.UtcNow));
            });
        }

        await AssertRejectedAsync(async writer =>
        {
            using var validAfter = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            using var after = JsonDocument.Parse(MutateParsed(validAfter, "has_summary", "\"raw summary text\""));
            await Append(writer, MeetingDetailsSuccess(MeetingDetailsAuditCodes.MeetingDetailsCreated, null, after, DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            var participants = new List<object>
            {
                new Dictionary<string, object?>
                {
                    ["participant_id"] = ParticipantId.ToString("D"),
                    ["kind"] = "Internal",
                    ["participant_role"] = "Organizer",
                },
            };
            participants.AddRange(Enumerable.Range(1, 200).Select(i => (object)new Dictionary<string, object?>
            {
                ["participant_id"] = $"00000000-0000-0000-0000-{i:D12}",
                ["kind"] = "Internal",
                ["participant_role"] = "Attendee",
            }));
            using var after = JsonDocument.Parse(SafeEntryWithParticipants(JsonSerializer.Serialize(participants)));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });
    }

    [Theory]
    [InlineData("has_description", "\"secret notes\"")]
    [InlineData("entry_type", "\"Task\"")]
    [InlineData("created_by_employee_id", "\"00000000-0000-0000-0000-000000000000\"")]
    public async Task Calendar_retains_token_kind_and_enum_uuid_guards(string field, string jsonValue)
    {
        await AssertRejectedAsync(async writer =>
        {
            using var after = JsonDocument.Parse(MutateSafeEntryJson(field, jsonValue, includeParticipants: true));
            await Append(writer, CalendarSuccess(CalendarAuditCodes.CalendarEntryCreated, null, after, DateTimeOffset.UtcNow));
        });
    }

    [Fact]
    public async Task Denial_and_outcome_schema_guards_still_reject()
    {
        await AssertRejectedAsync(async writer =>
        {
            using var before = JsonDocument.Parse("""{"professional_biography":null,"work_phone":null}""");
            using var after = JsonDocument.Parse("""{"professional_biography":"x","work_phone":null}""");
            await Append(
                writer,
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    ActorId,
                    ProfilesAuditCodes.ModuleCode,
                    ProfilesAuditCodes.ProfileSelfUpdated,
                    ProfilesAuditCodes.ResourceType,
                    ResourceId,
                    SharedAuditOutcomes.Denied,
                    before,
                    after,
                    ProfilesAuditCodes.SnapshotSchemaVersion,
                    DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            await Append(
                writer,
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    ActorId,
                    CalendarAuditCodes.ModuleCode,
                    CalendarAuditCodes.CalendarEntryManageDenied,
                    CalendarAuditCodes.ResourceType,
                    ResourceId,
                    SharedAuditOutcomes.Succeeded,
                    null,
                    null,
                    null,
                    DateTimeOffset.UtcNow));
        });

        await AssertRejectedAsync(async writer =>
        {
            using var after = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                ResourceId,
                DetailsId,
                "DepartmentMeeting",
                true,
                false,
                0,
                0,
                0,
                CreatorId);
            await Append(
                writer,
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    ActorId,
                    MeetingDetailsAuditCodes.ModuleCode,
                    MeetingDetailsAuditCodes.MeetingDetailsCreated,
                    MeetingDetailsAuditCodes.ResourceType,
                    ResourceId,
                    SharedAuditOutcomes.Succeeded,
                    null,
                    after,
                    SnapshotSchemaVersion: 99,
                    DateTimeOffset.UtcNow));
        });
    }

    private static async Task AssertRejectedAsync(Func<SharedAuditEventWriter, Task> act)
    {
        await using var database = CreateTrackingContext();
        var writer = new SharedAuditEventWriter(database);
        await Assert.ThrowsAsync<ArgumentException>(() => act(writer));
        Assert.Empty(database.ChangeTracker.Entries<SharedAuditEvent>());
    }

    private static InternalSystemDbContext CreateTrackingContext()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=shared_audit_value_schema_unused;Username=unused;Password=unused")
            .Options;
        return new InternalSystemDbContext(options, InternalModelConfigurationCatalog.CreateApprovedContributors());
    }

    private static SharedAuditEventAppendRequest ProfilesSuccess(
        string action,
        JsonDocument before,
        JsonDocument after,
        DateTimeOffset now,
        Guid? actorId = null) =>
        new(
            Guid.NewGuid(),
            actorId ?? (action == ProfilesAuditCodes.ProfileSelfUpdated ? ResourceId : ActorId),
            ProfilesAuditCodes.ModuleCode,
            action,
            ProfilesAuditCodes.ResourceType,
            ResourceId,
            SharedAuditOutcomes.Succeeded,
            before,
            after,
            ProfilesAuditCodes.SnapshotSchemaVersion,
            now);

    private static SharedAuditEventAppendRequest ProfilesDenied(DateTimeOffset now) =>
        new(
            Guid.NewGuid(),
            ActorId,
            ProfilesAuditCodes.ModuleCode,
            ProfilesAuditCodes.ProfileUpdateDenied,
            ProfilesAuditCodes.ResourceType,
            ResourceId,
            SharedAuditOutcomes.Denied,
            null,
            null,
            null,
            now);

    private static SharedAuditEventAppendRequest CalendarSuccess(
        string action,
        JsonDocument? before,
        JsonDocument after,
        DateTimeOffset now,
        Guid? actorId = null) =>
        new(
            Guid.NewGuid(),
            actorId ?? (action is CalendarAuditCodes.CalendarEntryCreated or
                CalendarAuditCodes.CalendarEntryCancelled or
                CalendarAuditCodes.CalendarEntryArchived
                    ? CreatorId
                    : ActorId),
            CalendarAuditCodes.ModuleCode,
            action,
            CalendarAuditCodes.ResourceType,
            ResourceId,
            SharedAuditOutcomes.Succeeded,
            before,
            after,
            CalendarAuditCodes.SnapshotSchemaVersion,
            now);

    private static SharedAuditEventAppendRequest MeetingDetailsSuccess(
        string action,
        JsonDocument? before,
        JsonDocument after,
        DateTimeOffset now,
        Guid? actorId = null) =>
        new(
            Guid.NewGuid(),
            actorId ?? (action == MeetingDetailsAuditCodes.MeetingDetailsCreated ? CreatorId : ActorId),
            MeetingDetailsAuditCodes.ModuleCode,
            action,
            MeetingDetailsAuditCodes.ResourceType,
            ResourceId,
            SharedAuditOutcomes.Succeeded,
            before,
            after,
            MeetingDetailsAuditCodes.SnapshotSchemaVersion,
            now);

    private static SharedAuditEventAppendRequest VendorSuccess(
        string action,
        JsonDocument? before,
        JsonDocument after,
        DateTimeOffset now) =>
        new(
            Guid.NewGuid(),
            CreatorId,
            VendorDirectoryAuditCodes.ModuleCode,
            action,
            VendorDirectoryAuditCodes.ResourceType,
            ResourceId,
            SharedAuditOutcomes.Succeeded,
            before,
            after,
            VendorDirectoryAuditCodes.SnapshotSchemaVersion,
            now);

    private static Vendor NewVendor() =>
        new(
            ResourceId,
            "Secret Vendor",
            "Catering",
            "Secret description",
            "Secret address",
            "Secret notes",
            VendorStatuses.Active,
            CreatorId,
            DateTimeOffset.UtcNow,
            Guid.NewGuid());

    private static CalendarEntry NewCalendarEntry(string entryType)
    {
        var isProject = entryType == CalendarEntryTypes.Project;
        var isEvent = entryType == CalendarEntryTypes.EventDate;
        var isClient = entryType == CalendarEntryTypes.ClientMeeting;
        var isOnSite = entryType == CalendarEntryTypes.OnSiteMeeting;
        var isDepartment = entryType == CalendarEntryTypes.DepartmentMeeting;

        return new(
            id: ResourceId,
            entryType: entryType,
            title: "Kickoff",
            description: null,
            projectScope: isProject ? CalendarProjectScopes.Department : null,
            departmentId: isProject || isDepartment
                ? MarketingDepartmentId
                : isEvent
                    ? EventsDepartmentId
                    : null,
            clientNameSnapshot: isClient ? "Acme" : null,
            isAllDay: isProject,
            startDate: isProject ? new DateOnly(2026, 9, 10) : null,
            endDate: isProject ? new DateOnly(2026, 9, 12) : null,
            startsAt: isProject ? null : new DateTimeOffset(2026, 9, 10, 9, 0, 0, TimeSpan.Zero),
            endsAt: isProject ? null : new DateTimeOffset(2026, 9, 10, 10, 0, 0, TimeSpan.Zero),
            timeZoneId: isProject ? null : "Etc/UTC",
            locationType: CalendarLocationTypes.Unspecified,
            locationText: null,
            onlineMeetingUrl: null,
            status: CalendarEntryStatuses.Scheduled,
            createdByEmployeeId: CreatorId,
            cancelledByEmployeeId: null,
            cancelledAt: null,
            archivedByEmployeeId: null,
            archivedAt: null,
            createdAt: new DateTimeOffset(2026, 9, 9, 0, 0, 0, TimeSpan.Zero),
            updatedAt: new DateTimeOffset(2026, 9, 9, 0, 0, 0, TimeSpan.Zero),
            rowVersion: Guid.Parse("11111111-1111-1111-1111-111111111111"));
    }

    private static string MutateSafeEntryJson(
        string field,
        string jsonValue,
        bool includeParticipants,
        bool includeChangedFieldsKey = false,
        string? entryTypeOverride = null)
    {
        using var document = JsonDocument.Parse(
            BuildSafeEntryJson(includeParticipants, includeChangedFieldsKey, entryTypeOverride));
        return MutateParsed(document, field, jsonValue);
    }

    private static string MutateParsed(JsonDocument document, string field, string jsonValue)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var property in document.RootElement.EnumerateObject())
            {
                writer.WritePropertyName(property.Name);
                if (property.Name == field)
                {
                    writer.WriteRawValue(jsonValue);
                }
                else
                {
                    property.Value.WriteTo(writer);
                }
            }

            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string SafeEntryWithParticipants(string participantsJson) =>
        MutateSafeEntryJson("active_participants", participantsJson, includeParticipants: true);

    private static string BuildSafeEntryJson(
        bool includeParticipants,
        bool includeChangedFieldsKey,
        string? entryTypeOverride = null)
    {
        var entryType = entryTypeOverride ?? CalendarEntryTypes.DepartmentMeeting;
        var isProject = entryType == CalendarEntryTypes.Project;
        var payload = new Dictionary<string, object?>
        {
            ["entry_type"] = entryType,
            ["title"] = "Kickoff",
            ["project_scope"] = isProject ? CalendarProjectScopes.Department : null,
            ["department_id"] = isProject || entryType == CalendarEntryTypes.DepartmentMeeting
                ? MarketingDepartmentId.ToString("D")
                : entryType == CalendarEntryTypes.EventDate
                    ? EventsDepartmentId.ToString("D")
                    : null,
            ["client_name_snapshot"] = entryType == CalendarEntryTypes.ClientMeeting ? "Acme" : null,
            ["is_all_day"] = isProject,
            ["start_date"] = isProject ? "2026-09-10" : null,
            ["end_date"] = isProject ? "2026-09-12" : null,
            ["starts_at"] = isProject ? null : "2026-09-10T09:00:00.0000000Z",
            ["ends_at"] = isProject ? null : "2026-09-10T10:00:00.0000000Z",
            ["time_zone_id"] = isProject ? null : "Etc/UTC",
            ["location_type"] = "Unspecified",
            ["status"] = "Scheduled",
            ["created_by_employee_id"] = CreatorId.ToString("D"),
            ["cancelled_by_employee_id"] = null,
            ["cancelled_at"] = null,
            ["archived_by_employee_id"] = null,
            ["archived_at"] = null,
            ["has_description"] = false,
            ["has_location_text"] = false,
            ["has_online_meeting_url"] = false,
        };

        if (includeParticipants)
        {
            payload["active_participants"] = isProject
                ? Array.Empty<object>()
                : new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["participant_id"] = ParticipantId.ToString("D"),
                        ["kind"] = "Internal",
                        ["participant_role"] = "Organizer",
                    },
                };
        }

        if (includeChangedFieldsKey)
        {
            payload["changed_fields"] = new[] { "title" };
        }

        return JsonSerializer.Serialize(payload);
    }
}
