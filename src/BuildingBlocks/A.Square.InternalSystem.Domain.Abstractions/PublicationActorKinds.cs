namespace A.Square.InternalSystem.Domain.Abstractions;

public static class PublicationActorKinds
{
    public const string Human = "Human";
    public const string SystemBaseline = "SystemBaseline";
}

public static class InternalPublicationActor
{
    public static readonly Guid LocalTenantId = Guid.Parse("c0ffeeee-0000-4000-8000-000000000001");
}
