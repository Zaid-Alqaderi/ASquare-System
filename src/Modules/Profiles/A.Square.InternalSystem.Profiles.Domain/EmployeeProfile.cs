using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Profiles.Domain;

public sealed class EmployeeProfile : IOptimisticallyConcurrent
{
    private EmployeeProfile()
    {
    }

    public EmployeeProfile(
        Guid employeeId,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        Guid rowVersion,
        string? professionalBiography = null,
        string? workPhone = null)
    {
        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee id is required.", nameof(employeeId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        EmployeeId = employeeId;
        ProfessionalBiography = professionalBiography;
        WorkPhone = workPhone;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        RowVersion = rowVersion;
    }

    public Guid EmployeeId { get; private set; }
    public string? ProfessionalBiography { get; set; }
    public string? WorkPhone { get; set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}
