using A.Square.PublicApi.Modules.Departments.Api;
using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using System.Reflection;

namespace A.Square.PublicApi.ArchitectureTests;

public sealed class DependencyBoundaryTests
{
    private static readonly Assembly HostAssembly = typeof(Program).Assembly;
    private static readonly Assembly PersistenceAssembly = typeof(PublicWebsiteDbContext).Assembly;
    private static readonly Assembly DomainAssembly = typeof(Department).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IListDepartmentsQuery).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(DepartmentsInfrastructureServiceCollectionExtensions).Assembly;
    private static readonly Assembly ApiAssembly = typeof(DepartmentsController).Assembly;

    [Fact]
    public void Persistence_does_not_reference_Departments_or_Host()
    {
        AssertDoesNotReference(
            PersistenceAssembly,
            DomainAssembly,
            ApplicationAssembly,
            InfrastructureAssembly,
            ApiAssembly,
            HostAssembly);
    }

    [Fact]
    public void Domain_does_not_reference_outer_or_sibling_layers()
    {
        AssertDoesNotReference(
            DomainAssembly,
            ApplicationAssembly,
            InfrastructureAssembly,
            ApiAssembly,
            PersistenceAssembly,
            HostAssembly);
    }

    [Fact]
    public void Application_does_not_reference_Infrastructure_Api_Persistence_or_Host()
    {
        AssertDoesNotReference(
            ApplicationAssembly,
            InfrastructureAssembly,
            ApiAssembly,
            PersistenceAssembly,
            HostAssembly);
    }

    [Fact]
    public void Infrastructure_does_not_reference_Api_or_Host()
    {
        AssertDoesNotReference(InfrastructureAssembly, ApiAssembly, HostAssembly);
    }

    [Fact]
    public void Api_does_not_reference_Infrastructure_Persistence_or_Host()
    {
        AssertDoesNotReference(ApiAssembly, InfrastructureAssembly, PersistenceAssembly, HostAssembly);
    }

    [Fact]
    public void No_Departments_module_layer_references_Host()
    {
        AssertDoesNotReference(DomainAssembly, HostAssembly);
        AssertDoesNotReference(ApplicationAssembly, HostAssembly);
        AssertDoesNotReference(InfrastructureAssembly, HostAssembly);
        AssertDoesNotReference(ApiAssembly, HostAssembly);
    }

    private static void AssertDoesNotReference(Assembly source, params Assembly[] forbidden)
    {
        var referencedNames = source
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var assembly in forbidden)
        {
            Assert.False(
                referencedNames.Contains(assembly.GetName().Name),
                $"{source.GetName().Name} must not reference {assembly.GetName().Name}.");
        }
    }
}
