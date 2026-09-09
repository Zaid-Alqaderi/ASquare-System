using System.Text.Json;
using System.Text.Json.Serialization;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseProfileUpdateService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    IProfileDirectoryService directory) : IProfileUpdateService
{
    private static readonly JsonSerializerOptions SnapshotSerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public Task<ProfileUpdateResult> UpdateSelfAsync(
        Guid callerEmployeeId,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken = default) =>
        MutateAsync(
            callerEmployeeId,
            callerEmployeeId,
            ProfilesAuditCodes.ProfileSelfUpdated,
            patch,
            cancellationToken);

    public Task<ProfileUpdateResult> UpdateAsCeoAsync(
        Guid callerEmployeeId,
        Guid targetEmployeeId,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken = default) =>
        MutateAsync(
            callerEmployeeId,
            targetEmployeeId,
            ProfilesAuditCodes.ProfileCeoUpdated,
            patch,
            cancellationToken);

    public async Task<ProfileUpdateResult> RecordUnauthorizedCrossEditAsync(
        Guid actorEmployeeId,
        Guid opaqueResourceId,
        CancellationToken cancellationToken = default)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                ProfilesAuditCodes.ModuleCode,
                ProfilesAuditCodes.ProfileUpdateDenied,
                ProfilesAuditCodes.ResourceType,
                opaqueResourceId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                DateTimeOffset.UtcNow),
            cancellationToken);

        await database.SaveChangesAsync(cancellationToken);
        return new ProfileUpdateResult.Denied();
    }

    private async Task<ProfileUpdateResult> MutateAsync(
        Guid actorEmployeeId,
        Guid targetEmployeeId,
        string actionCode,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(patch);

        if (!patch.ProfessionalBiography.IsPresent && !patch.WorkPhone.IsPresent)
        {
            return new ProfileUpdateResult.ValidationFailed(
                "At least one editable profile field must be present.");
        }

        if (patch.RowVersion == Guid.Empty)
        {
            return new ProfileUpdateResult.ValidationFailed("rowVersion must be a non-empty UUID.");
        }

        var targetIsActive = await database.Employees.AsNoTracking()
            .AnyAsync(
                employee => employee.Id == targetEmployeeId && employee.EmploymentStatus == EmploymentStatus.Active,
                cancellationToken);
        if (!targetIsActive)
        {
            return new ProfileUpdateResult.NotFound();
        }

        var profile = await database.EmployeeProfiles
            .SingleOrDefaultAsync(item => item.EmployeeId == targetEmployeeId, cancellationToken);
        if (profile is null)
        {
            return new ProfileUpdateResult.NotFound();
        }

        if (profile.RowVersion != patch.RowVersion)
        {
            return new ProfileUpdateResult.ConcurrencyConflict();
        }

        string? nextBiography = profile.ProfessionalBiography;
        if (patch.ProfessionalBiography.IsPresent)
        {
            if (!ProfileFieldNormalization.TryNormalizeBiography(
                    patch.ProfessionalBiography.Kind == OptionalPatchValueKind.Null
                        ? null
                        : patch.ProfessionalBiography.Value,
                    out nextBiography,
                    out var biographyError))
            {
                return new ProfileUpdateResult.ValidationFailed(biographyError!);
            }
        }

        string? nextWorkPhone = profile.WorkPhone;
        if (patch.WorkPhone.IsPresent)
        {
            if (!ProfileFieldNormalization.TryNormalizeWorkPhone(
                    patch.WorkPhone.Kind == OptionalPatchValueKind.Null
                        ? null
                        : patch.WorkPhone.Value,
                    out nextWorkPhone,
                    out var phoneError))
            {
                return new ProfileUpdateResult.ValidationFailed(phoneError!);
            }
        }

        var unchanged =
            string.Equals(nextBiography, profile.ProfessionalBiography, StringComparison.Ordinal) &&
            string.Equals(nextWorkPhone, profile.WorkPhone, StringComparison.Ordinal);
        if (unchanged)
        {
            var noOpDetail = await directory.GetActiveAsync(targetEmployeeId, cancellationToken);
            return noOpDetail is null
                ? new ProfileUpdateResult.NotFound()
                : new ProfileUpdateResult.NoOp(noOpDetail);
        }

        var beforeSnapshot = CreateSnapshot(profile.ProfessionalBiography, profile.WorkPhone);
        var afterSnapshot = CreateSnapshot(nextBiography, nextWorkPhone);
        var correlationId = Guid.NewGuid();
        var occurredAt = DateTimeOffset.UtcNow;

        profile.ProfessionalBiography = nextBiography;
        profile.WorkPhone = nextWorkPhone;
        profile.UpdatedAt = occurredAt;

        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                actorEmployeeId,
                ProfilesAuditCodes.ModuleCode,
                actionCode,
                ProfilesAuditCodes.ResourceType,
                targetEmployeeId,
                SharedAuditOutcomes.Succeeded,
                beforeSnapshot,
                afterSnapshot,
                ProfilesAuditCodes.SnapshotSchemaVersion,
                occurredAt),
            cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ProfileUpdateResult.ConcurrencyConflict();
        }
        finally
        {
            beforeSnapshot.Dispose();
            afterSnapshot.Dispose();
        }

        var detail = await directory.GetActiveAsync(targetEmployeeId, cancellationToken);
        return detail is null
            ? new ProfileUpdateResult.NotFound()
            : new ProfileUpdateResult.Success(detail);
    }

    private static JsonDocument CreateSnapshot(string? professionalBiography, string? workPhone) =>
        JsonSerializer.SerializeToDocument(
            new ProfileFieldSnapshot(professionalBiography, workPhone),
            SnapshotSerializerOptions);

    private sealed record ProfileFieldSnapshot(string? ProfessionalBiography, string? WorkPhone);
}
