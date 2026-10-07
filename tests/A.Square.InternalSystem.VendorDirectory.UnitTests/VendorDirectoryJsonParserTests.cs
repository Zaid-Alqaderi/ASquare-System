using System.Text.Json;
using A.Square.InternalSystem.VendorDirectory.Api;
using A.Square.InternalSystem.VendorDirectory.Domain;

namespace A.Square.InternalSystem.VendorDirectory.UnitTests;

public sealed class VendorDirectoryJsonParserTests
{
    private const string RowVersion = "11111111-1111-1111-1111-111111111111";
    private const string DepartmentId = "10000000-0000-0000-0000-000000000003";

    [Fact]
    public void Create_accepts_allowlisted_body_and_normalizes_values()
    {
        using var json = JsonDocument.Parse(
            $$"""
            {
              "departmentId":"{{DepartmentId}}",
              "displayName":"  Acme  ",
              "category":" Venue ",
              "status":"Active",
              "contacts":[{"fullName":" Ada ","email":"ADA@EXAMPLE.COM","isPrimary":true}],
              "serviceOfferings":[{"serviceName":" Catering "}],
              "links":[{"linkType":"Website","url":"HTTPS://example.com"}]
            }
            """);

        Assert.True(VendorDirectoryBodyJsonParser.TryParseCreate(
            json.RootElement, out var document, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(Guid.Parse(DepartmentId), document!.DepartmentId);
        Assert.Equal("Acme", document.DisplayName);
        Assert.Equal("ada@example.com", document.Contacts.Single().Email);
        Assert.Equal(VendorStatuses.Active, document.Status);
    }

    [Theory]
    [InlineData("""{"displayName":"Acme","category":"Venue"}""")]
    [InlineData("""{"departmentId":null,"displayName":"Acme","category":"Venue"}""")]
    [InlineData("""{"departmentId":"00000000-0000-0000-0000-000000000000","displayName":"Acme","category":"Venue"}""")]
    public void Create_requires_a_recognized_departmentId(string raw)
    {
        using var json = JsonDocument.Parse(raw);

        Assert.False(VendorDirectoryBodyJsonParser.TryParseCreate(
            json.RootElement, out var document, out var error));
        Assert.Null(document);
        Assert.Contains("departmentId", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"displayName":"Acme","category":"Venue","unexpected":1}""")]
    [InlineData("""{"displayName":"Acme","DisplayName":"Other","category":"Venue"}""")]
    [InlineData("""{"displayName":"Acme","displayName":"Other","category":"Venue"}""")]
    [InlineData("""{"displayName":"Acme","category":"Venue","contacts":[{"fullName":"Ada","secret":"x"}]}""")]
    public void Create_rejects_unknown_case_variant_and_duplicate_properties(string raw)
    {
        using var json = JsonDocument.Parse(raw);

        Assert.False(VendorDirectoryBodyJsonParser.TryParseCreate(
            json.RootElement, out var document, out var error));
        Assert.Null(document);
        Assert.NotEmpty(error);
    }

    [Theory]
    [InlineData("contacts", """{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","fullName":"Ada"}""")]
    [InlineData("serviceOfferings", """{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","serviceName":"Catering"}""")]
    [InlineData("links", """{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","linkType":"Website","url":"https://example.com"}""")]
    public void Create_cannot_accept_child_ids(string collectionName, string child)
    {
        using var json = JsonDocument.Parse(
            $$"""{"departmentId":"{{DepartmentId}}","displayName":"Acme","category":"Venue","{{collectionName}}":[{{child}}]}""");

        Assert.False(VendorDirectoryBodyJsonParser.TryParseCreate(
            json.RootElement, out _, out var error));
        Assert.Contains("id", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Update_preserves_exact_current_row_version_token()
    {
        using var json = JsonDocument.Parse(
            $$"""
            {
              "rowVersion":"{{RowVersion}}",
              "displayName":"Acme",
              "category":"Venue",
              "status":"Active",
              "contacts":[],
              "serviceOfferings":[],
              "links":[]
            }
            """);

        Assert.True(VendorDirectoryBodyJsonParser.TryParseUpdate(
            json.RootElement, out var document, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(Guid.Parse(RowVersion), document!.RowVersion);
    }

    [Theory]
    [InlineData("contacts", """{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","fullName":"Ada"}""")]
    [InlineData("serviceOfferings", """{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","serviceName":"Catering"}""")]
    [InlineData("links", """{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","linkType":"Website","url":"https://example.com"}""")]
    public void Update_detects_duplicate_child_ids(string collectionName, string child)
    {
        using var json = JsonDocument.Parse(
            $$"""
            {
              "rowVersion":"{{RowVersion}}",
              "displayName":"Acme",
              "category":"Venue",
              "status":"Active",
              "{{collectionName}}":[{{child}},{{child}}]
            }
            """);

        Assert.False(VendorDirectoryBodyJsonParser.TryParseUpdate(
            json.RootElement, out _, out var error));
        Assert.Contains("more than once", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""[]""", "object")]
    [InlineData("""{"departmentId":"10000000-0000-0000-0000-000000000003","displayName":1,"category":"Venue"}""", "string")]
    [InlineData("""{"departmentId":"10000000-0000-0000-0000-000000000003","displayName":"Acme","category":"Venue","contacts":{}}""", "array")]
    [InlineData("""{"departmentId":"10000000-0000-0000-0000-000000000003","displayName":"Acme","category":"Venue","contacts":[{"fullName":"Ada","isPrimary":"yes"}]}""", "boolean")]
    [InlineData("""{"departmentId":"10000000-0000-0000-0000-000000000003","displayName":"Acme","category":"Venue","links":[{"linkType":"Web","url":false}]}""", "string")]
    public void Create_rejects_wrong_JSON_token_kinds(string raw, string expected)
    {
        using var json = JsonDocument.Parse(raw);

        Assert.False(VendorDirectoryBodyJsonParser.TryParseCreate(
            json.RootElement, out _, out var error));
        Assert.Contains(expected, error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Active", true)]
    [InlineData("Inactive", true)]
    [InlineData("Archived", false)]
    [InlineData("active", false)]
    public void Status_allowlist_is_exact(string status, bool expected)
    {
        using var json = JsonDocument.Parse(
            $$"""{"departmentId":"{{DepartmentId}}","displayName":"Acme","category":"Venue","status":"{{status}}"}""");

        Assert.Equal(expected, VendorDirectoryBodyJsonParser.TryParseCreate(
            json.RootElement, out var document, out var error));
        Assert.Equal(expected, document is not null);
        Assert.Equal(expected, error.Length == 0);
    }

    [Fact]
    public void Omitted_status_defaults_to_Active()
    {
        using var json = JsonDocument.Parse(
            $$"""{"departmentId":"{{DepartmentId}}","displayName":"Acme","category":"Venue"}""");

        Assert.True(VendorDirectoryBodyJsonParser.TryParseCreate(
            json.RootElement, out var document, out var error));
        Assert.Equal(VendorStatuses.Active, document!.Status);
        Assert.Empty(error);
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"rowVersion":null}""")]
    [InlineData("""{"rowVersion":12}""")]
    [InlineData("""{"rowVersion":"not-a-guid"}""")]
    [InlineData("""{"rowVersion":"00000000-0000-0000-0000-000000000000"}""")]
    [InlineData("""{"rowVersion":"11111111-1111-1111-1111-111111111111","extra":true}""")]
    public void Lifecycle_requires_only_a_nonempty_UUID_row_version(string raw)
    {
        using var json = JsonDocument.Parse(raw);

        Assert.False(VendorDirectoryBodyJsonParser.TryParseLifecycle(
            json.RootElement, out _, out var error));
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Lifecycle_accepts_valid_row_version()
    {
        using var json = JsonDocument.Parse($$"""{"rowVersion":"{{RowVersion}}"}""");

        Assert.True(VendorDirectoryBodyJsonParser.TryParseLifecycle(
            json.RootElement, out var rowVersion, out var error));
        Assert.Equal(Guid.Parse(RowVersion), rowVersion);
        Assert.Empty(error);
    }
}
