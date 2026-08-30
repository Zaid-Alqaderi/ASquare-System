namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface IClientPartitionHasher
{
    string Hash(string? clientAddress);
}
