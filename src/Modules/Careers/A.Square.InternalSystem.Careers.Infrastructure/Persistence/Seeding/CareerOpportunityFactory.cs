using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.Careers.Infrastructure.Persistence.Seeding;

public readonly record struct CareerSkillSeed(Guid Id, string SkillName, int DisplayOrder);

public readonly record struct CareerOpportunitySeed(
    Guid Id,
    Guid DepartmentId,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    int DisplayOrder,
    CareerSkillSeed[] Skills);

public static class CareerOpportunityFactory
{
    public static readonly CareerOpportunitySeed SoftwareEngineeringIntern = new(
        Guid.Parse("33333333-3333-3333-3333-333333333101"),
        FoundationReferenceData.Departments.ItSolutionsId,
        "Software Engineering & Web Intern (JUST Students)",
        "software-engineering-and-web-intern",
        "Build real-world Next.js web applications, mobile tools, and cloud microservices while receiving direct mentorship from experienced software engineers.",
        "Build real-world Next.js web applications, mobile tools, and cloud microservices while receiving direct mentorship from experienced software engineers. Contribute to client projects before graduation and practice TypeScript, React, and Next.js under senior JUST alumni mentors.",
        EngagementTypes.Internship,
        1,
        [
            new(Guid.Parse("33333333-3333-3333-3333-333333333201"), "Next.js", 0),
            new(Guid.Parse("33333333-3333-3333-3333-333333333202"), "TypeScript", 1),
            new(Guid.Parse("33333333-3333-3333-3333-333333333203"), "React", 2),
        ]);

    public static readonly CareerOpportunitySeed FullStackDeveloper = new(
        Guid.Parse("33333333-3333-3333-3333-333333333105"),
        FoundationReferenceData.Departments.ItSolutionsId,
        "Full-Stack Next.js Developer / Mentor",
        "full-stack-nextjs-developer",
        "Lead technical architecture for client applications and mentor student engineers working on real-world software projects.",
        "Lead technical architecture for client applications and mentor student engineers working on real-world software projects. Own Next.js App Router, TypeScript, Tailwind CSS, database design, and API integrations while guiding code reviews.",
        EngagementTypes.FullTime,
        2,
        [
            new(Guid.Parse("33333333-3333-3333-3333-333333333213"), "Next.js App Router", 0),
            new(Guid.Parse("33333333-3333-3333-3333-333333333214"), "TypeScript", 1),
            new(Guid.Parse("33333333-3333-3333-3333-333333333215"), "Mentorship", 2),
        ]);

    public static IReadOnlyList<CareerOpportunitySeed> DevelopmentSeeds { get; } =
    [
        SoftwareEngineeringIntern,
        FullStackDeveloper,
    ];

    public static CareerOpportunity CreateOpen(CareerOpportunitySeed seed, DateTimeOffset now) =>
        new()
        {
            Id = seed.Id,
            DepartmentId = seed.DepartmentId,
            Title = seed.Title,
            Slug = seed.Slug,
            Summary = seed.Summary,
            Description = seed.Description,
            EngagementType = seed.EngagementType,
            Status = CareerOpportunityStatuses.Open,
            PublishedAt = now,
            Deadline = null,
            DisplayOrder = seed.DisplayOrder,
            CreatedAt = now,
            UpdatedAt = now,
        };

    public static IEnumerable<OpportunitySkill> CreateSkills(CareerOpportunitySeed seed) =>
        seed.Skills.Select(skill => new OpportunitySkill
        {
            Id = skill.Id,
            OpportunityId = seed.Id,
            SkillName = skill.SkillName,
            DisplayOrder = skill.DisplayOrder,
        });
}
