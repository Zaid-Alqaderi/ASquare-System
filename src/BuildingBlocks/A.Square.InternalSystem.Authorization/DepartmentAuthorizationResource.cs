namespace A.Square.InternalSystem.Authorization;

public interface IDepartmentAuthorizationResource
{
    Guid DepartmentId { get; }
}

public readonly record struct DepartmentAuthorizationResource(Guid DepartmentId) :
    IDepartmentAuthorizationResource;

