using A.Square.InternalSystem.Careers.Application;

namespace A.Square.InternalSystem.Careers.UnitTests;

public sealed class CareerOpportunityInputValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 2, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Valid_document_is_trimmed_and_normalized()
    {
        var document = Valid() with
        {
            Title = "  Software Engineer  ",
            Slug = "  SOFTWARE-ENGINEER  ",
            EngagementType = " FULL-TIME ",
            Skills = ["  TypeScript  ", "PostgreSQL"],
        };

        var accepted = CareerOpportunityInputValidation.TryNormalize(
            document,
            Now,
            out var normalized,
            out var error);

        Assert.True(accepted, error);
        Assert.NotNull(normalized);
        Assert.Equal("Software Engineer", normalized.Title);
        Assert.Equal("software-engineer", normalized.Slug);
        Assert.Equal("full-time", normalized.EngagementType);
        Assert.Equal(["TypeScript", "PostgreSQL"], normalized.Skills);
    }

    [Fact]
    public void Past_deadline_is_rejected()
    {
        var accepted = CareerOpportunityInputValidation.TryNormalize(
            Valid() with { Deadline = Now.AddSeconds(-1) },
            Now,
            out _,
            out var error);

        Assert.False(accepted);
        Assert.Equal("deadline must be in the future.", error);
    }

    [Fact]
    public void Duplicate_skills_are_rejected_case_insensitively()
    {
        var accepted = CareerOpportunityInputValidation.TryNormalize(
            Valid() with { Skills = ["Leadership", "leadership"] },
            Now,
            out _,
            out var error);

        Assert.False(accepted);
        Assert.Equal("skills cannot contain duplicates.", error);
    }

    private static CreatePublishedCareerOpportunityDocument Valid() =>
        new(
            Guid.NewGuid(),
            "Software Engineer",
            "software-engineer",
            "Build useful products.",
            "Join the team and deliver meaningful work.",
            "full-time",
            Now.AddDays(30),
            0,
            ["TypeScript"]);
}
