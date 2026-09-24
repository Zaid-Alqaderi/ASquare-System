namespace A.Square.InternalSystem.Domain.Abstractions;

public static class PublicationActorKinds
{
    public const string Human = "Human";
    public const string SystemBaseline = "SystemBaseline";
}

/// <summary>
/// Publication events and revisions still carry Entra-shaped actor columns (tenant + object id).
/// Internal employees have no Entra tenant, so their employee id is stored as the object id
/// under this fixed tenant marker until the columns are renamed to employee ids.
/// </summary>
public static class InternalPublicationActor
{
    public static readonly Guid LocalTenantId = Guid.Parse("a5a5a5a5-0000-4000-8000-000000000001");
}
