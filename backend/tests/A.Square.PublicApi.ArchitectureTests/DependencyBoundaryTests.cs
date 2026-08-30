using A.Square.PublicApi.Modules.Careers.Api;
using A.Square.PublicApi.Modules.Careers.Application;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Careers.Infrastructure;
using A.Square.PublicApi.Modules.CompanyContent.Api;
using A.Square.PublicApi.Modules.CompanyContent.Application;
using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.CompanyContent.Infrastructure;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using A.Square.PublicApi.Modules.ContentGovernance.Infrastructure;
using A.Square.PublicApi.Modules.Departments.Api;
using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Portfolio.Api;
using A.Square.PublicApi.Modules.Portfolio.Application;
using A.Square.PublicApi.Modules.Portfolio.Domain;
using A.Square.PublicApi.Modules.Portfolio.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Api;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using A.Square.PublicApi.Persistence;
using System.Reflection;
using System.Xml.Linq;

namespace A.Square.PublicApi.ArchitectureTests;

public sealed class DependencyBoundaryTests
{
    private static readonly Assembly HostAssembly = typeof(Program).Assembly;
    private static readonly Assembly PersistenceAssembly = typeof(PublicWebsiteDbContext).Assembly;

    private static readonly Assembly DepartmentsDomainAssembly = typeof(Department).Assembly;
    private static readonly Assembly DepartmentsApplicationAssembly = typeof(IListDepartmentsQuery).Assembly;
    private static readonly Assembly DepartmentsInfrastructureAssembly =
        typeof(DepartmentsInfrastructureServiceCollectionExtensions).Assembly;
    private static readonly Assembly DepartmentsApiAssembly = typeof(DepartmentsController).Assembly;

    private static readonly Assembly CompanyContentDomainAssembly = typeof(CompanyProfile).Assembly;
    private static readonly Assembly CompanyContentApplicationAssembly = typeof(IGetSiteProfileQuery).Assembly;
    private static readonly Assembly CompanyContentInfrastructureAssembly =
        typeof(CompanyContentInfrastructureServiceCollectionExtensions).Assembly;
    private static readonly Assembly CompanyContentApiAssembly = typeof(SiteController).Assembly;

    private static readonly Assembly ContentGovernanceDomainAssembly = typeof(CompanyProfilePublicationEvent).Assembly;
    private static readonly Assembly ContentGovernanceInfrastructureAssembly =
        typeof(ContentGovernanceInfrastructureServiceCollectionExtensions).Assembly;

    private static readonly Assembly PortfolioDomainAssembly = typeof(PortfolioItem).Assembly;
    private static readonly Assembly PortfolioApplicationAssembly = typeof(IListPortfolioItemsQuery).Assembly;
    private static readonly Assembly PortfolioInfrastructureAssembly =
        typeof(PortfolioInfrastructureServiceCollectionExtensions).Assembly;
    private static readonly Assembly PortfolioApiAssembly = typeof(PortfolioController).Assembly;

    private static readonly Assembly CareersDomainAssembly = typeof(CareerOpportunity).Assembly;
    private static readonly Assembly CareersApplicationAssembly = typeof(IListCareerOpportunitiesQuery).Assembly;
    private static readonly Assembly CareersInfrastructureAssembly =
        typeof(CareersInfrastructureServiceCollectionExtensions).Assembly;
    private static readonly Assembly CareersApiAssembly = typeof(CareerOpportunitiesController).Assembly;

    private static readonly Assembly SubmissionsDomainAssembly = typeof(CareerApplication).Assembly;
    private static readonly Assembly SubmissionsApplicationAssembly = typeof(ISubmissionReferenceCodeGenerator).Assembly;
    private static readonly Assembly SubmissionsInfrastructureAssembly =
        typeof(SubmissionsInfrastructureServiceCollectionExtensions).Assembly;
    private static readonly Assembly SubmissionsApiAssembly = typeof(SubmissionsApiAssemblyMarker).Assembly;

    [Fact]
    public void Every_production_project_has_exact_internal_project_reference_whitelist()
    {
        AssertInternalReferencesExactly(PersistenceAssembly);

        AssertInternalReferencesExactly(DepartmentsDomainAssembly);
        AssertInternalReferencesExactly(
            DepartmentsApplicationAssembly,
            DepartmentsDomainAssembly);
        AssertInternalReferencesExactly(
            DepartmentsInfrastructureAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsDomainAssembly,
            PersistenceAssembly);
        AssertInternalReferencesExactly(
            DepartmentsApiAssembly,
            DepartmentsApplicationAssembly);

        AssertInternalReferencesExactly(CompanyContentDomainAssembly);
        AssertInternalReferencesExactly(
            CompanyContentApplicationAssembly,
            CompanyContentDomainAssembly);
        AssertInternalReferencesExactly(
            CompanyContentInfrastructureAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentDomainAssembly,
            PersistenceAssembly);
        AssertInternalReferencesExactly(
            CompanyContentApiAssembly,
            CompanyContentApplicationAssembly);

        AssertInternalReferencesExactly(ContentGovernanceDomainAssembly);
        AssertInternalReferencesExactly(
            ContentGovernanceInfrastructureAssembly,
            ContentGovernanceDomainAssembly,
            CompanyContentDomainAssembly,
            DepartmentsDomainAssembly,
            PersistenceAssembly);

        AssertInternalReferencesExactly(PortfolioDomainAssembly);
        AssertInternalReferencesExactly(
            PortfolioApplicationAssembly,
            PortfolioDomainAssembly);
        AssertInternalReferencesExactly(
            PortfolioInfrastructureAssembly,
            PortfolioApplicationAssembly,
            PortfolioDomainAssembly,
            DepartmentsDomainAssembly,
            PersistenceAssembly);
        AssertInternalReferencesExactly(
            PortfolioApiAssembly,
            PortfolioApplicationAssembly);

        AssertInternalReferencesExactly(CareersDomainAssembly);
        AssertInternalReferencesExactly(
            CareersApplicationAssembly,
            CareersDomainAssembly);
        AssertInternalReferencesExactly(
            CareersInfrastructureAssembly,
            CareersApplicationAssembly,
            CareersDomainAssembly,
            DepartmentsDomainAssembly,
            PersistenceAssembly);
        AssertInternalReferencesExactly(
            CareersApiAssembly,
            CareersApplicationAssembly);

        AssertInternalReferencesExactly(SubmissionsDomainAssembly);
        AssertInternalReferencesExactly(
            SubmissionsApplicationAssembly,
            SubmissionsDomainAssembly);
        AssertInternalReferencesExactly(
            SubmissionsInfrastructureAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsDomainAssembly,
            CareersDomainAssembly,
            DepartmentsDomainAssembly,
            PersistenceAssembly);
        AssertInternalReferencesExactly(
            SubmissionsApiAssembly,
            SubmissionsApplicationAssembly);

        AssertInternalReferencesExactly(
            HostAssembly,
            PersistenceAssembly,
            DepartmentsApiAssembly,
            DepartmentsInfrastructureAssembly,
            CompanyContentApiAssembly,
            CompanyContentInfrastructureAssembly,
            PortfolioApiAssembly,
            PortfolioInfrastructureAssembly,
            CareersApiAssembly,
            CareersInfrastructureAssembly,
            SubmissionsApiAssembly,
            SubmissionsInfrastructureAssembly,
            ContentGovernanceInfrastructureAssembly);
    }

    [Theory]
    [InlineData(
        @"..\A.Square.PublicApi.Modules.Departments.Domain\A.Square.PublicApi.Modules.Departments.Domain.csproj")]
    [InlineData(
        "../A.Square.PublicApi.Modules.Departments.Domain/A.Square.PublicApi.Modules.Departments.Domain.csproj")]
    public void Internal_project_name_extraction_accepts_both_separator_styles(string include)
    {
        Assert.Equal(
            "A.Square.PublicApi.Modules.Departments.Domain",
            GetInternalProjectName(include));
    }

    [Fact]
    public void Internal_project_name_extraction_includes_non_PublicApi_A_Square_projects()
    {
        Assert.Equal(
            "A.Square.SharedKernel",
            GetInternalProjectName("../Shared/A.Square.SharedKernel.csproj"));
    }

    [Fact]
    public void Persistence_does_not_reference_feature_modules_or_Host()
    {
        AssertDoesNotReference(
            PersistenceAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly,
            ContentGovernanceDomainAssembly,
            ContentGovernanceInfrastructureAssembly,
            HostAssembly);
    }

    [Fact]
    public void Departments_Domain_does_not_reference_outer_or_sibling_layers()
    {
        AssertDoesNotReference(
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            PersistenceAssembly,
            HostAssembly);
    }

    [Fact]
    public void Departments_Application_does_not_reference_Infrastructure_Api_Persistence_or_Host()
    {
        AssertDoesNotReference(
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            PersistenceAssembly,
            HostAssembly);
    }

    [Fact]
    public void Departments_Infrastructure_does_not_reference_Api_Host_or_ContentGovernance()
    {
        AssertDoesNotReference(
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            HostAssembly,
            ContentGovernanceDomainAssembly,
            ContentGovernanceInfrastructureAssembly);
    }

    [Fact]
    public void Departments_Api_does_not_reference_Domain_Infrastructure_Persistence_or_Host()
    {
        AssertDoesNotReference(
            DepartmentsApiAssembly,
            DepartmentsDomainAssembly,
            DepartmentsInfrastructureAssembly,
            PersistenceAssembly,
            HostAssembly);
    }

    [Fact]
    public void No_Departments_module_layer_references_Host()
    {
        AssertDoesNotReference(DepartmentsDomainAssembly, HostAssembly);
        AssertDoesNotReference(DepartmentsApplicationAssembly, HostAssembly);
        AssertDoesNotReference(DepartmentsInfrastructureAssembly, HostAssembly);
        AssertDoesNotReference(DepartmentsApiAssembly, HostAssembly);
    }

    [Fact]
    public void CompanyContent_Domain_does_not_reference_outer_or_sibling_layers()
    {
        AssertDoesNotReference(
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PersistenceAssembly,
            HostAssembly);
    }

    [Fact]
    public void CompanyContent_Application_does_not_reference_Infrastructure_Api_Persistence_or_Host()
    {
        AssertDoesNotReference(
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PersistenceAssembly,
            HostAssembly);
    }

    [Fact]
    public void CompanyContent_Infrastructure_does_not_reference_Api_Host_or_ContentGovernance()
    {
        AssertDoesNotReference(
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            HostAssembly,
            ContentGovernanceDomainAssembly,
            ContentGovernanceInfrastructureAssembly);
    }

    [Fact]
    public void CompanyContent_Api_does_not_reference_Domain_Infrastructure_Persistence_or_Host()
    {
        AssertDoesNotReference(
            CompanyContentApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentInfrastructureAssembly,
            PersistenceAssembly,
            HostAssembly);
    }

    [Fact]
    public void No_CompanyContent_module_layer_references_Host()
    {
        AssertDoesNotReference(CompanyContentDomainAssembly, HostAssembly);
        AssertDoesNotReference(CompanyContentApplicationAssembly, HostAssembly);
        AssertDoesNotReference(CompanyContentInfrastructureAssembly, HostAssembly);
        AssertDoesNotReference(CompanyContentApiAssembly, HostAssembly);
    }

    [Fact]
    public void ContentGovernance_Domain_does_not_reference_outer_or_sibling_layers()
    {
        AssertDoesNotReference(
            ContentGovernanceDomainAssembly,
            ContentGovernanceInfrastructureAssembly,
            PersistenceAssembly,
            HostAssembly,
            CompanyContentDomainAssembly,
            DepartmentsDomainAssembly);
    }

    [Fact]
    public void ContentGovernance_Infrastructure_does_not_reference_Host_or_Application_Api()
    {
        AssertDoesNotReference(
            ContentGovernanceInfrastructureAssembly,
            HostAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentApiAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsApiAssembly);
    }

    [Fact]
    public void No_ContentGovernance_Application_or_Api_projects_exist()
    {
        var modules = Path.Combine(FindBackendDirectory(), "src", "Modules", "ContentGovernance");
        Assert.False(File.Exists(Path.Combine(modules, "A.Square.PublicApi.Modules.ContentGovernance.Application", "A.Square.PublicApi.Modules.ContentGovernance.Application.csproj")));
        Assert.False(File.Exists(Path.Combine(modules, "A.Square.PublicApi.Modules.ContentGovernance.Api", "A.Square.PublicApi.Modules.ContentGovernance.Api.csproj")));
    }

    [Fact]
    public void Portfolio_Domain_does_not_reference_outer_or_sibling_layers()
    {
        AssertDoesNotReference(
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void Portfolio_Application_does_not_reference_Infrastructure_Api_Persistence_Host_or_other_modules()
    {
        AssertDoesNotReference(
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void Portfolio_Infrastructure_does_not_reference_Api_Host_or_disallowed_module_layers()
    {
        AssertDoesNotReference(
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            HostAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void Portfolio_Infrastructure_may_reference_Departments_Domain_only_as_approved_edge()
    {
        AssertReferences(PortfolioInfrastructureAssembly, DepartmentsDomainAssembly);
    }

    [Fact]
    public void Portfolio_Infrastructure_project_references_are_limited_to_approved_whitelist()
    {
        var referencedNames = PortfolioInfrastructureAssembly
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .Where(name => name is not null && name.StartsWith("A.Square.PublicApi", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            PortfolioApplicationAssembly.GetName().Name!,
            PortfolioDomainAssembly.GetName().Name!,
            PersistenceAssembly.GetName().Name!,
            DepartmentsDomainAssembly.GetName().Name!,
        };

        Assert.True(
            referencedNames.IsSubsetOf(allowed),
            "Portfolio.Infrastructure referenced unexpected assemblies: "
                + string.Join(", ", referencedNames.Except(allowed).OrderBy(name => name, StringComparer.Ordinal)));

        Assert.True(referencedNames.SetEquals(allowed));
    }

    [Fact]
    public void Portfolio_Api_does_not_reference_Domain_Infrastructure_Persistence_Host_or_other_modules()
    {
        AssertDoesNotReference(
            PortfolioApiAssembly,
            PortfolioDomainAssembly,
            PortfolioInfrastructureAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void No_Portfolio_module_layer_references_Host()
    {
        AssertDoesNotReference(PortfolioDomainAssembly, HostAssembly);
        AssertDoesNotReference(PortfolioApplicationAssembly, HostAssembly);
        AssertDoesNotReference(PortfolioInfrastructureAssembly, HostAssembly);
        AssertDoesNotReference(PortfolioApiAssembly, HostAssembly);
    }

    [Fact]
    public void Careers_Domain_does_not_reference_outer_or_sibling_layers()
    {
        AssertDoesNotReference(
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void Careers_Application_does_not_reference_Infrastructure_Api_Persistence_Host_or_other_modules()
    {
        AssertDoesNotReference(
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void Careers_Infrastructure_does_not_reference_Api_Host_or_disallowed_module_layers()
    {
        AssertDoesNotReference(
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            HostAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void Careers_Infrastructure_may_reference_Departments_Domain_only_as_approved_edge()
    {
        AssertReferences(CareersInfrastructureAssembly, DepartmentsDomainAssembly);
    }

    [Fact]
    public void Careers_Infrastructure_project_references_are_limited_to_approved_whitelist()
    {
        var referencedNames = CareersInfrastructureAssembly
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .Where(name => name is not null && name.StartsWith("A.Square.PublicApi", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            CareersApplicationAssembly.GetName().Name!,
            CareersDomainAssembly.GetName().Name!,
            PersistenceAssembly.GetName().Name!,
            DepartmentsDomainAssembly.GetName().Name!,
        };

        Assert.True(
            referencedNames.IsSubsetOf(allowed),
            "Careers.Infrastructure referenced unexpected assemblies: "
                + string.Join(", ", referencedNames.Except(allowed).OrderBy(name => name, StringComparer.Ordinal)));

        Assert.True(referencedNames.SetEquals(allowed));
    }

    [Fact]
    public void Careers_Api_does_not_reference_Domain_Infrastructure_Persistence_Host_or_other_modules()
    {
        AssertDoesNotReference(
            CareersApiAssembly,
            CareersDomainAssembly,
            CareersInfrastructureAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void No_Careers_module_layer_references_Host()
    {
        AssertDoesNotReference(CareersDomainAssembly, HostAssembly);
        AssertDoesNotReference(CareersApplicationAssembly, HostAssembly);
        AssertDoesNotReference(CareersInfrastructureAssembly, HostAssembly);
        AssertDoesNotReference(CareersApiAssembly, HostAssembly);
    }

    [Fact]
    public void Submissions_Domain_does_not_reference_outer_or_sibling_layers()
    {
        AssertDoesNotReference(
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly);
    }

    [Fact]
    public void Submissions_Application_does_not_reference_Infrastructure_Api_Persistence_Host_or_other_modules()
    {
        AssertDoesNotReference(
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly);
    }

    [Fact]
    public void Submissions_Infrastructure_does_not_reference_Api_Host_or_disallowed_module_layers()
    {
        AssertDoesNotReference(
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly,
            HostAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly);
    }

    [Fact]
    public void Submissions_Infrastructure_may_reference_Careers_Domain_and_Departments_Domain_as_approved_edges()
    {
        AssertReferences(SubmissionsInfrastructureAssembly, CareersDomainAssembly);
        AssertReferences(SubmissionsInfrastructureAssembly, DepartmentsDomainAssembly);
    }

    [Fact]
    public void Submissions_Infrastructure_project_references_are_limited_to_approved_whitelist()
    {
        var referencedNames = SubmissionsInfrastructureAssembly
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .Where(name => name is not null && name.StartsWith("A.Square.PublicApi", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            SubmissionsApplicationAssembly.GetName().Name!,
            SubmissionsDomainAssembly.GetName().Name!,
            PersistenceAssembly.GetName().Name!,
            CareersDomainAssembly.GetName().Name!,
            DepartmentsDomainAssembly.GetName().Name!,
        };

        Assert.True(
            referencedNames.IsSubsetOf(allowed),
            "Submissions.Infrastructure referenced unexpected assemblies: "
                + string.Join(", ", referencedNames.Except(allowed).OrderBy(name => name, StringComparer.Ordinal)));

        Assert.True(referencedNames.SetEquals(allowed));
    }

    [Fact]
    public void Submissions_Api_does_not_reference_Domain_Infrastructure_Persistence_Host_or_other_modules()
    {
        AssertDoesNotReference(
            SubmissionsApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsInfrastructureAssembly,
            PersistenceAssembly,
            HostAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly);
    }

    [Fact]
    public void No_Submissions_module_layer_references_Host()
    {
        AssertDoesNotReference(SubmissionsDomainAssembly, HostAssembly);
        AssertDoesNotReference(SubmissionsApplicationAssembly, HostAssembly);
        AssertDoesNotReference(SubmissionsInfrastructureAssembly, HostAssembly);
        AssertDoesNotReference(SubmissionsApiAssembly, HostAssembly);
    }

    [Fact]
    public void Feature_modules_do_not_reference_each_other_except_approved_Infrastructure_domain_edges()
    {
        AssertDoesNotReference(
            DepartmentsDomainAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            DepartmentsApplicationAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            DepartmentsInfrastructureAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);

        AssertDoesNotReference(
            CompanyContentDomainAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            CompanyContentApplicationAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            CompanyContentInfrastructureAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            CompanyContentApiAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);

        AssertDoesNotReference(
            PortfolioDomainAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            PortfolioApplicationAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            PortfolioApiAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);

        AssertDoesNotReference(
            PortfolioInfrastructureAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);

        AssertDoesNotReference(
            CareersDomainAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            CareersApplicationAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            CareersApiAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);

        AssertDoesNotReference(
            CareersInfrastructureAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);

        AssertDoesNotReference(
            SubmissionsDomainAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly);
        AssertDoesNotReference(
            SubmissionsApplicationAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly);
        AssertDoesNotReference(
            SubmissionsApiAssembly,
            DepartmentsDomainAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersDomainAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly);

        AssertDoesNotReference(
            SubmissionsInfrastructureAssembly,
            DepartmentsApplicationAssembly,
            DepartmentsInfrastructureAssembly,
            DepartmentsApiAssembly,
            CompanyContentDomainAssembly,
            CompanyContentApplicationAssembly,
            CompanyContentInfrastructureAssembly,
            CompanyContentApiAssembly,
            PortfolioDomainAssembly,
            PortfolioApplicationAssembly,
            PortfolioInfrastructureAssembly,
            PortfolioApiAssembly,
            CareersApplicationAssembly,
            CareersInfrastructureAssembly,
            CareersApiAssembly);

        AssertReferences(PortfolioInfrastructureAssembly, DepartmentsDomainAssembly);
        AssertReferences(CareersInfrastructureAssembly, DepartmentsDomainAssembly);
        AssertReferences(SubmissionsInfrastructureAssembly, CareersDomainAssembly);
        AssertReferences(SubmissionsInfrastructureAssembly, DepartmentsDomainAssembly);
    }

    [Fact]
    public void Submissions_Domain_and_Application_do_not_reference_AspNetCore()
    {
        foreach (var assembly in new[] { SubmissionsDomainAssembly, SubmissionsApplicationAssembly })
        {
            var aspNet = assembly.GetReferencedAssemblies()
                .Where(name => name.Name!.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
            Assert.Empty(aspNet);
        }
    }

    [Fact]
    public void Domain_and_Application_assemblies_do_not_reference_AspNetCore()
    {
        foreach (var assembly in new[]
                 {
                     DepartmentsDomainAssembly,
                     DepartmentsApplicationAssembly,
                     CompanyContentDomainAssembly,
                     CompanyContentApplicationAssembly,
                     PortfolioDomainAssembly,
                     PortfolioApplicationAssembly,
                     CareersDomainAssembly,
                     CareersApplicationAssembly,
                     SubmissionsDomainAssembly,
                     SubmissionsApplicationAssembly,
                 })
        {
            var aspNet = assembly.GetReferencedAssemblies()
                .Where(name => name.Name!.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))
                .Select(name => name.Name)
                .ToArray();

            Assert.True(
                aspNet.Length == 0,
                $"{assembly.GetName().Name} must not reference Microsoft.AspNetCore.* assemblies: "
                + string.Join(", ", aspNet));
        }
    }

    [Fact]
    public void Submissions_Domain_does_not_define_or_expose_IFormFile_types()
    {
        var formFileTypes = SubmissionsDomainAssembly
            .GetTypes()
            .Where(type => type.Name.Contains("IFormFile", StringComparison.Ordinal)
                || type.Name.Equals("FormFile", StringComparison.Ordinal))
            .Select(type => type.FullName)
            .ToArray();

        Assert.Empty(formFileTypes);

        var formFileReferences = SubmissionsDomainAssembly
            .GetReferencedAssemblies()
            .Where(name => name.Name is "Microsoft.AspNetCore.Http.Features"
                or "Microsoft.AspNetCore.Http"
                or "Microsoft.AspNetCore.Http.Abstractions")
            .Select(name => name.Name)
            .ToArray();

        Assert.Empty(formFileReferences);
    }

    [Fact]
    public void Careers_and_Departments_do_not_reference_Submissions()
    {
        AssertDoesNotReference(
            CareersDomainAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            CareersApplicationAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            CareersInfrastructureAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            CareersApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);

        AssertDoesNotReference(
            DepartmentsDomainAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            DepartmentsApplicationAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            DepartmentsInfrastructureAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
        AssertDoesNotReference(
            DepartmentsApiAssembly,
            SubmissionsDomainAssembly,
            SubmissionsApplicationAssembly,
            SubmissionsInfrastructureAssembly,
            SubmissionsApiAssembly);
    }

    [Fact]
    public void Submissions_Domain_and_Application_do_not_reference_Azure_or_HttpClient()
    {
        foreach (var assembly in new[] { SubmissionsDomainAssembly, SubmissionsApplicationAssembly })
        {
            var names = assembly.GetReferencedAssemblies().Select(name => name.Name!).ToArray();
            Assert.DoesNotContain(names, name => name.StartsWith("Azure.", StringComparison.Ordinal));
            Assert.DoesNotContain("System.Net.Http", names, StringComparer.Ordinal);
            Assert.DoesNotContain("Azure.Storage.Blobs", names, StringComparer.Ordinal);
        }
    }

    [Fact]
    public void Submissions_Application_does_not_reference_IFormFile_or_form_binding_assemblies()
    {
        var names = SubmissionsApplicationAssembly
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .ToArray();
        Assert.DoesNotContain("Microsoft.AspNetCore.Http", names);
        Assert.DoesNotContain("Microsoft.AspNetCore.Http.Features", names);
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

    private static void AssertInternalReferencesExactly(
        Assembly source,
        params Assembly[] expected)
    {
        var backendDirectory = FindBackendDirectory();
        var sourceName = source.GetName().Name!;
        var projectFile = Directory
            .EnumerateFiles(
                Path.Combine(backendDirectory, "src"),
                $"{sourceName}.csproj",
                SearchOption.AllDirectories)
            .Single();
        var project = XDocument.Load(projectFile);
        var actualNames = project
            .Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .Where(include => !string.IsNullOrWhiteSpace(include))
            .Select(include => GetInternalProjectName(include!))
            .Where(name => name is not null)
            .Select(name => name!)
            .ToHashSet(StringComparer.Ordinal);
        var expectedNames = expected
            .Select(assembly => assembly.GetName().Name!)
            .ToHashSet(StringComparer.Ordinal);

        Assert.True(
            actualNames.SetEquals(expectedNames),
            $"{sourceName} internal references differed. "
            + $"Expected: [{string.Join(", ", expectedNames.OrderBy(name => name, StringComparer.Ordinal))}]. "
            + $"Actual: [{string.Join(", ", actualNames.OrderBy(name => name, StringComparer.Ordinal))}].");
    }

    private static string? GetInternalProjectName(string projectReferenceInclude)
    {
        var normalizedInclude = projectReferenceInclude.Replace('\\', '/');
        var fileName = normalizedInclude[(normalizedInclude.LastIndexOf('/') + 1)..];
        var projectName = Path.GetFileNameWithoutExtension(fileName);
        return projectName.StartsWith("A.Square.", StringComparison.Ordinal)
            ? projectName
            : null;
    }

    private static string FindBackendDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "A.Square.PublicApi.slnx"))
                && Directory.Exists(Path.Combine(directory.FullName, "src")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate the backend solution directory for project-reference checks.");
    }

    private static void AssertReferences(Assembly source, Assembly required)
    {
        var referencedNames = source
            .GetReferencedAssemblies()
            .Select(name => name.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.True(
            referencedNames.Contains(required.GetName().Name),
            $"{source.GetName().Name} must reference {required.GetName().Name}.");
    }
}
