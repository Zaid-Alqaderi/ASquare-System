using System.Text.Json;
using A.Square.InternalSystem.Projects.Api;

namespace A.Square.InternalSystem.Projects.UnitTests;

public sealed class ProjectsBodyJsonParserTests
{
    [Fact]
    public void Create_parses_required_and_optional_user_fields()
    {
        var ownerId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        using var document = JsonDocument.Parse($$"""
            {"name":"Launch","description":"Plan","ownerEmployeeId":"{{ownerId}}","departmentId":"{{departmentId}}","startDate":"2026-10-01","endDate":"2026-10-31"}
            """);

        var ok = ProjectsBodyJsonParser.TryParseCreate(document.RootElement, out var parsed, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(ownerId, parsed!.OwnerEmployeeId);
        Assert.Equal(departmentId, parsed.DepartmentId);
        Assert.Equal(new DateOnly(2026, 10, 1), parsed.StartDate);
    }

    [Theory]
    [InlineData("{\"name\":\"Launch\"}")]
    [InlineData("{\"name\":\"Launch\",\"ownerEmployeeId\":\"not-a-uuid\"}")]
    public void Create_rejects_missing_or_invalid_owner(string json)
    {
        using var document = JsonDocument.Parse(json);
        Assert.False(ProjectsBodyJsonParser.TryParseCreate(document.RootElement, out _, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void Rename_parses_valid_body()
    {
        var rowVersion = Guid.NewGuid();
        using var document = JsonDocument.Parse($"{{\"name\":\"New Name\",\"rowVersion\":\"{rowVersion}\"}}");

        var ok = ProjectsBodyJsonParser.TryParseRename(document.RootElement, out var parsed, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal("New Name", parsed!.Name);
        Assert.Equal(rowVersion, parsed.RowVersion);
    }

    [Fact]
    public void Rename_rejects_unknown_property()
    {
        using var document = JsonDocument.Parse(
            $"{{\"name\":\"x\",\"rowVersion\":\"{Guid.NewGuid()}\",\"extra\":1}}");

        var ok = ProjectsBodyJsonParser.TryParseRename(document.RootElement, out var parsed, out var error);

        Assert.False(ok);
        Assert.Null(parsed);
        Assert.NotNull(error);
    }

    [Fact]
    public void Rename_rejects_missing_row_version()
    {
        using var document = JsonDocument.Parse("{\"name\":\"x\"}");

        var ok = ProjectsBodyJsonParser.TryParseRename(document.RootElement, out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void MoveCard_parses_valid_body()
    {
        var columnId = Guid.NewGuid();
        using var document = JsonDocument.Parse($"{{\"columnId\":\"{columnId}\",\"position\":1.5}}");

        var ok = ProjectsBodyJsonParser.TryParseMoveCard(document.RootElement, out var parsed, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(columnId, parsed!.ColumnId);
        Assert.Equal(1.5, parsed.Position);
    }

    [Fact]
    public void MoveCard_rejects_non_object_body()
    {
        using var document = JsonDocument.Parse("[]");

        var ok = ProjectsBodyJsonParser.TryParseMoveCard(document.RootElement, out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void MoveCard_rejects_non_numeric_position()
    {
        var columnId = Guid.NewGuid();
        using var document = JsonDocument.Parse($"{{\"columnId\":\"{columnId}\",\"position\":\"not-a-number\"}}");

        var ok = ProjectsBodyJsonParser.TryParseMoveCard(document.RootElement, out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void AddColumn_parses_valid_body()
    {
        using var document = JsonDocument.Parse("{\"name\":\"Review\"}");

        var ok = ProjectsBodyJsonParser.TryParseAddColumn(document.RootElement, out var parsed, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal("Review", parsed!.Name);
    }

    [Fact]
    public void AddColumn_rejects_unknown_property()
    {
        using var document = JsonDocument.Parse("{\"name\":\"Review\",\"order\":1}");

        var ok = ProjectsBodyJsonParser.TryParseAddColumn(document.RootElement, out var parsed, out var error);

        Assert.False(ok);
        Assert.Null(parsed);
        Assert.NotNull(error);
    }

    [Fact]
    public void AddColumn_rejects_non_string_name()
    {
        using var document = JsonDocument.Parse("{\"name\":1}");

        var ok = ProjectsBodyJsonParser.TryParseAddColumn(document.RootElement, out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void RenameColumn_parses_valid_body()
    {
        var rowVersion = Guid.NewGuid();
        using var document = JsonDocument.Parse($"{{\"name\":\"Done\",\"rowVersion\":\"{rowVersion}\"}}");

        var ok = ProjectsBodyJsonParser.TryParseRenameColumn(document.RootElement, out var parsed, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal("Done", parsed!.Name);
        Assert.Equal(rowVersion, parsed.RowVersion);
    }

    [Fact]
    public void RenameColumn_rejects_missing_row_version()
    {
        using var document = JsonDocument.Parse("{\"name\":\"Done\"}");

        var ok = ProjectsBodyJsonParser.TryParseRenameColumn(document.RootElement, out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void ReorderColumns_parses_valid_body()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        using var document = JsonDocument.Parse($"{{\"columnIds\":[\"{first}\",\"{second}\"]}}");

        var ok = ProjectsBodyJsonParser.TryParseReorderColumns(document.RootElement, out var parsed, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal([first, second], parsed!.ColumnIds);
    }

    [Fact]
    public void ReorderColumns_rejects_empty_array()
    {
        using var document = JsonDocument.Parse("{\"columnIds\":[]}");

        var ok = ProjectsBodyJsonParser.TryParseReorderColumns(document.RootElement, out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void ReorderColumns_rejects_duplicate_ids()
    {
        var id = Guid.NewGuid();
        using var document = JsonDocument.Parse($"{{\"columnIds\":[\"{id}\",\"{id}\"]}}");

        var ok = ProjectsBodyJsonParser.TryParseReorderColumns(document.RootElement, out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void ReorderColumns_rejects_non_uuid_entry()
    {
        using var document = JsonDocument.Parse("{\"columnIds\":[\"not-a-guid\"]}");

        var ok = ProjectsBodyJsonParser.TryParseReorderColumns(document.RootElement, out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }
}
