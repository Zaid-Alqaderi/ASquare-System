namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface IReferencedStorageKeyLookup
{
    Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken);
}
