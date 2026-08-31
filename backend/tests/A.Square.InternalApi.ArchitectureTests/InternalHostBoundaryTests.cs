using System.Xml.Linq;

namespace A.Square.InternalApi.ArchitectureTests;

public sealed class InternalHostBoundaryTests
{
    [Fact]
    public void Internal_host_references_persistence_internal_api_and_infrastructure_without_public_api_projects()
    {
        var project = LoadProject("src/A.Square.InternalApi.Host/A.Square.InternalApi.Host.csproj");
        var references = ProjectReferences(project);

        Assert.Contains(references, reference => reference.EndsWith("A.Square.PublicApi.Persistence.csproj", StringComparison.Ordinal));
        Assert.Contains(references, reference => reference.EndsWith("A.Square.InternalApi.Authorization.csproj", StringComparison.Ordinal));
        Assert.Equal(7, references.Count(reference => reference.Contains(".Infrastructure", StringComparison.Ordinal)));
        Assert.Single(references, reference => reference.Contains("InternalApi.Modules.ContentGovernance.Api", StringComparison.Ordinal));
        Assert.DoesNotContain(references, reference => reference.Contains("PublicApi.Modules", StringComparison.Ordinal)
            && reference.EndsWith(".Api.csproj", StringComparison.Ordinal));
        Assert.DoesNotContain(references, reference => reference.Contains("PublicApi.Host", StringComparison.Ordinal));
    }

    [Fact]
    public void Public_host_has_no_reference_to_internal_host_or_internal_tests()
    {
        var project = LoadProject("src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj");
        var references = ProjectReferences(project);

        Assert.DoesNotContain(references, reference => reference.Contains("InternalApi", StringComparison.Ordinal));
        Assert.DoesNotContain(references, reference => reference.Contains("InternalApi.FunctionalTests", StringComparison.Ordinal));
    }

    [Fact]
    public void Internal_host_does_not_register_public_controller_application_parts()
    {
        var program = File.ReadAllText(Path.Combine(BackendRoot(), "src", "A.Square.InternalApi.Host", "Program.cs"));

        Assert.Contains("AddControllers()", program, StringComparison.Ordinal);
        Assert.DoesNotContain("AddApplicationPart", program, StringComparison.Ordinal);
        Assert.DoesNotContain("PublicApi.Modules.", program.Split("AddControllers", 2, StringSplitOptions.None)[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Solution_contains_separate_hosts_and_internal_test_projects()
    {
        var solution = File.ReadAllText(Path.Combine(BackendRoot(), "A.Square.PublicApi.slnx"));

        Assert.Contains("src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj", solution, StringComparison.Ordinal);
        Assert.Contains("src/A.Square.InternalApi.Host/A.Square.InternalApi.Host.csproj", solution, StringComparison.Ordinal);
        Assert.Contains("src/A.Square.InternalApi.Authorization/A.Square.InternalApi.Authorization.csproj", solution, StringComparison.Ordinal);
        Assert.Contains("tests/A.Square.InternalApi.FunctionalTests/A.Square.InternalApi.FunctionalTests.csproj", solution, StringComparison.Ordinal);
        Assert.Contains("tests/A.Square.InternalApi.ArchitectureTests/A.Square.InternalApi.ArchitectureTests.csproj", solution, StringComparison.Ordinal);
        Assert.Contains("tests/A.Square.InternalApi.AuthorizationTests/A.Square.InternalApi.AuthorizationTests.csproj", solution, StringComparison.Ordinal);
    }

    [Fact]
    public void Production_host_source_contains_no_test_authentication_scheme_or_test_claims()
    {
        var hostDirectory = Path.Combine(BackendRoot(), "src", "A.Square.InternalApi.Host");
        var productionText = string.Join('\n', Directory.EnumerateFiles(hostDirectory, "*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path) is ".cs" or ".json")
            .Select(File.ReadAllText));

        Assert.DoesNotContain("InternalFunctionalTest", productionText, StringComparison.Ordinal);
        Assert.DoesNotContain("X-ASquare-Test-Identity", productionText, StringComparison.Ordinal);
        Assert.DoesNotContain("functional-test-only", productionText, StringComparison.Ordinal);
    }

    [Fact]
    public void Authorization_contract_is_provider_neutral_and_has_no_data_or_module_dependency()
    {
        var project = LoadProject(
            "src/A.Square.InternalApi.Authorization/A.Square.InternalApi.Authorization.csproj");
        var references = ProjectReferences(project);
        var sourceDirectory = Path.Combine(
            BackendRoot(),
            "src",
            "A.Square.InternalApi.Authorization");
        var source = string.Join('\n', Directory.EnumerateFiles(sourceDirectory, "*.cs")
            .Select(File.ReadAllText));

        Assert.Empty(references);
        Assert.DoesNotContain("ClaimsPrincipal", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Microsoft.Identity", source, StringComparison.Ordinal);
        Assert.DoesNotContain("EntityFrameworkCore", source, StringComparison.Ordinal);
        Assert.DoesNotContain("PublicApi.Modules", source, StringComparison.Ordinal);
    }

    private static XDocument LoadProject(string relativePath) =>
        XDocument.Load(Path.Combine(BackendRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar)));

    private static string[] ProjectReferences(XDocument project) =>
        project.Descendants("ProjectReference")
            .Select(element => element.Attribute("Include")?.Value.Replace('\\', '/'))
            .OfType<string>()
            .ToArray();

    private static string BackendRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "A.Square.PublicApi.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate backend root.");
    }
}
