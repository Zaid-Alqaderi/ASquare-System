namespace A.Square.InternalApi.Authorization;

public interface IDepartmentAuthorizationResource
{
    Guid DepartmentId { get; }
}

public readonly record struct DepartmentAuthorizationResource(Guid DepartmentId) :
    IDepartmentAuthorizationResource;
