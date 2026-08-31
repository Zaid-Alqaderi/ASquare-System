using A.Square.InternalApi.Modules.ContentGovernance.Application;
using A.Square.InternalApi.Modules.ContentGovernance.Infrastructure;
using A.Square.PublicApi.Modules.CompanyContent.Domain;

namespace A.Square.InternalApi.ContentGovernance.Tests;

public sealed class ContentValidationTests
{
    [Fact]
    public void Site_draft_normalizes_line_endings_and_preserves_markup_as_plain_text()
    {
        var command = ValidSiteCommand() with
        {
            Tagline = "  <script>alert('stored')</script>\r\nplain  ",
        };

        var valid = ContentManagementService.TryNormalizeSite(command, out var normalized);

        Assert.True(valid);
        Assert.Equal("<script>alert('stored')</script>\nplain", normalized.Tagline);
    }

    [Fact]
    public void Site_draft_rejects_unknown_or_duplicate_blocks_and_control_characters()
    {
        var unknown = ValidSiteCommand() with
        {
            HomeBlocks = [new HomeBlockContentDto("Unknown", "Title", "Body", 0)],
        };
        var controlCharacter = ValidSiteCommand() with { Story = "unsafe\u0001value" };
        var duplicateOrder = ValidSiteCommand() with
        {
            Values =
            [
                new CompanyValueContentDto("One", "Body", 0),
                new CompanyValueContentDto("Two", "Body", 0),
            ],
        };

        Assert.False(ContentManagementService.TryNormalizeSite(unknown, out _));
        Assert.False(ContentManagementService.TryNormalizeSite(controlCharacter, out _));
        Assert.False(ContentManagementService.TryNormalizeSite(duplicateOrder, out _));
    }

    [Fact]
    public void Publication_requires_each_typed_home_block_exactly_once()
    {
        var incomplete = RevisionFrom(ValidSiteCommand() with
        {
            HomeBlocks = [new HomeBlockContentDto(HomeBlockKinds.Mission, "Mission", "Body", 0)],
        });
        var complete = RevisionFrom(ValidSiteCommand());

        Assert.False(ContentManagementService.SiteIsPublicationComplete(incomplete));
        Assert.True(ContentManagementService.SiteIsPublicationComplete(complete));
    }

    [Fact]
    public void Department_draft_rejects_oversized_and_duplicate_feature_order()
    {
        var oversized = ValidDepartmentCommand() with { Name = new string('a', 161) };
        var duplicateOrder = ValidDepartmentCommand() with
        {
            Features =
            [
                new DepartmentFeatureContentDto("One", null, 0),
                new DepartmentFeatureContentDto("Two", null, 0),
            ],
        };

        Assert.False(ContentManagementService.TryNormalizeDepartment(oversized, out _));
        Assert.False(ContentManagementService.TryNormalizeDepartment(duplicateOrder, out _));
    }

    private static SaveSiteDraftCommand ValidSiteCommand() => new(
        1,
        "A Square",
        "Tagline",
        "Definition",
        "Story",
        "Vision",
        "Hero",
        "Hero body",
        HomeBlockKinds.All.Select((kind, index) =>
            new HomeBlockContentDto(kind, $"Title {index}", "Description", index)).ToArray(),
        [new CompanyValueContentDto("Integrity", "Description", 0)]);

    private static SiteRevisionDto RevisionFrom(SaveSiteDraftCommand command) => new(
        Guid.NewGuid(),
        command.Name,
        command.Tagline,
        command.Definition,
        command.Story,
        command.Vision,
        command.HomeHeroHeadline,
        command.HomeHeroBody,
        command.HomeBlocks,
        command.Values,
        DateTimeOffset.UtcNow);

    private static SaveDepartmentDraftCommand ValidDepartmentCommand() => new(
        1,
        "IT Solutions",
        "Summary",
        "Description",
        "Tagline",
        "Short description",
        "Listing title",
        "Listing body",
        "Leadership",
        [new DepartmentFeatureContentDto("Feature", "Description", 0)]);
}
