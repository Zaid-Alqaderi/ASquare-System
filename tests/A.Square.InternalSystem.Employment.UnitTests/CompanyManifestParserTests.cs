using A.Square.InternalSystem.Employment.Application;

namespace A.Square.InternalSystem.Employment.UnitTests;

public sealed class CompanyManifestParserTests
{
    [Fact]
    public void Parser_normalizes_email_and_rejects_duplicates()
    {
        var json = """
            {
              "schemaVersion": 1,
              "companyCode": "EXAMPLE_CO",
              "employees": [
                {
                  "employeeId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1",
                  "employeeNumber": "E-EXAMPLE-001",
                  "displayName": "Alex Example",
                  "workEmail": "Alex.Example@Example.Invalid",
                  "employmentStatus": "Active",
                  "hiredAt": "2026-01-05T00:00:00Z",
                  "activatedAt": "2026-01-06T00:00:00Z",
                  "isBootstrapCeo": true,
                  "jobAssignment": {
                    "id": "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb1",
                    "jobTitle": "Chief Executive Officer",
                    "startedAt": "2026-01-06T00:00:00Z"
                  },
                  "departmentMembership": null,
                  "roleAssignments": [
                    {
                      "id": "cccccccc-cccc-4ccc-8ccc-ccccccccccc1",
                      "roleCode": "CEO",
                      "scopeDepartmentCode": null,
                      "startedAt": "2026-01-06T00:00:00Z"
                    }
                  ],
                  "organizationalGroupMemberships": [],
                  "statusHistory": {
                    "id": "dddddddd-dddd-4ddd-8ddd-ddddddddddd1",
                    "previousStatus": "PendingOnboarding",
                    "newStatus": "Active",
                    "changedAt": "2026-01-06T00:00:00Z"
                  },
                  "changeSet": {
                    "id": "eeeeeeee-eeee-4eee-8eee-eeeeeeeeeee1",
                    "operationType": "Hire",
                    "performedAt": "2026-01-06T00:00:00Z"
                  }
                },
                {
                  "employeeId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa2",
                  "employeeNumber": "E-EXAMPLE-001",
                  "displayName": "Blair Example",
                  "workEmail": "alex.example@example.invalid",
                  "employmentStatus": "Active",
                  "hiredAt": "2026-02-01T00:00:00Z",
                  "activatedAt": "2026-02-02T00:00:00Z",
                  "isBootstrapCeo": false,
                  "jobAssignment": {
                    "id": "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb2",
                    "jobTitle": "Software Engineer",
                    "startedAt": "2026-02-02T00:00:00Z"
                  },
                  "departmentMembership": {
                    "id": "ffffffff-ffff-4fff-8fff-fffffffffff2",
                    "departmentCode": "IT_SOLUTIONS",
                    "startedAt": "2026-02-02T00:00:00Z"
                  },
                  "roleAssignments": [
                    {
                      "id": "cccccccc-cccc-4ccc-8ccc-ccccccccccc2",
                      "roleCode": "Employee",
                      "scopeDepartmentCode": null,
                      "startedAt": "2026-02-02T00:00:00Z"
                    }
                  ],
                  "organizationalGroupMemberships": [],
                  "statusHistory": {
                    "id": "dddddddd-dddd-4ddd-8ddd-ddddddddddd2",
                    "previousStatus": "PendingOnboarding",
                    "newStatus": "Active",
                    "changedAt": "2026-02-02T00:00:00Z"
                  },
                  "changeSet": {
                    "id": "eeeeeeee-eeee-4eee-8eee-eeeeeeeeeee2",
                    "operationType": "Hire",
                    "performedAt": "2026-02-02T00:00:00Z"
                  }
                }
              ],
              "identityLinks": []
            }
            """;

        var (manifest, issues) = CompanyManifestParser.TryParseAndValidateStructure(json);
        Assert.Null(manifest);
        Assert.Contains(issues, issue => issue.Path.Contains("employeeNumber", StringComparison.Ordinal));
        Assert.Contains(issues, issue => issue.Path.Contains("workEmail", StringComparison.Ordinal));
    }

    [Fact]
    public void Parser_accepts_example_manifest_shape()
    {
        var path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..",
            "tools", "bootstrap", "manifests", "company.manifest.example.json"));
        Assert.True(File.Exists(path), path);
        var (manifest, issues) = CompanyManifestParser.TryParseAndValidateStructure(File.ReadAllText(path));
        Assert.Empty(issues);
        Assert.NotNull(manifest);
        Assert.Equal("ALEX.EXAMPLE@EXAMPLE.INVALID", manifest!.Employees[0].NormalizedWorkEmail);
        Assert.Equal("Hire", manifest.Employees[0].ChangeSet.OperationType);
    }

    [Fact]
    public void Parser_rejects_parallel_assignment_id_bags_by_requiring_nested_ids()
    {
        var json = """
            {
              "schemaVersion": 1,
              "companyCode": "EXAMPLE_CO",
              "employees": [
                {
                  "employeeId": "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1",
                  "employeeNumber": "E-EXAMPLE-001",
                  "displayName": "Alex Example",
                  "workEmail": "alex.example@example.invalid",
                  "employmentStatus": "Active",
                  "hiredAt": "2026-01-05T00:00:00Z",
                  "activatedAt": "2026-01-06T00:00:00Z",
                  "isBootstrapCeo": true,
                  "jobAssignment": { "jobTitle": "CEO", "startedAt": "2026-01-06T00:00:00Z" },
                  "roleAssignments": [],
                  "organizationalGroupMemberships": [],
                  "statusHistory": {
                    "previousStatus": "PendingOnboarding",
                    "newStatus": "Active",
                    "changedAt": "2026-01-06T00:00:00Z"
                  },
                  "changeSet": {
                    "operationType": "Hire",
                    "performedAt": "2026-01-06T00:00:00Z"
                  }
                }
              ]
            }
            """;

        var (_, issues) = CompanyManifestParser.TryParseAndValidateStructure(json);
        Assert.Contains(issues, issue => issue.Path.Contains("jobAssignment.id", StringComparison.Ordinal));
    }
}
