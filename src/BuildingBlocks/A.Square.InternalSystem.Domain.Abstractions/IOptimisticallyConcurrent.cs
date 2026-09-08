namespace A.Square.InternalSystem.Domain.Abstractions;

public interface IOptimisticallyConcurrent
{
    Guid RowVersion { get; set; }
}
