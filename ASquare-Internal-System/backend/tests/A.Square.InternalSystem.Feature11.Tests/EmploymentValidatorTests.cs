using A.Square.InternalSystem.Modules.Employment.Application;

namespace A.Square.InternalSystem.Feature11.Tests;

public sealed class EmploymentValidatorTests
{
    [Fact]
    public void Valid_employee_data_is_trimmed_and_hired_at_is_utc()
    {
        var validator = new EmploymentValidator(new EmploymentPolicy());

        var result = validator.ValidateEmployee(
            " E-001 ",
            " Employee ",
            "employee@example.com",
            new DateTimeOffset(2026, 8, 31, 15, 0, 0, TimeSpan.FromHours(3)),
            " Analyst ");

        Assert.Equal("E-001", result.EmployeeNumber);
        Assert.Equal("Employee", result.DisplayName);
        Assert.Equal("Analyst", result.JobTitle);
        Assert.Equal(TimeSpan.Zero, result.HiredAt.Offset);
    }

    [Fact]
    public void Invalid_work_email_is_rejected()
    {
        var validator = new EmploymentValidator(new EmploymentPolicy());

        Assert.Throws<EmploymentValidationException>(() => validator.ValidateEmployee(
            "E-001",
            "Employee",
            "not-an-email",
            DateTimeOffset.UtcNow,
            "Analyst"));
    }
}
