namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal static class SqliteSpoolConstants
{
    public const string RootDirectoryName = "wp13-spool-v2";
    public const string DatabaseFileName = "spool.db";
    public const string LockRegistryFileName = "spool-locks";
    public const string DataDirectoryName = "data";
    public const int ApplicationId = 0x41535153; // 'ASQS'
    public const int UserVersion = 1;
    public const int PageSize = 4096;
    public const long CareerReservedBytes = 10_000_000;
    public const long ServiceReservedBytes = 50_000_000;
    public const int CareerMaxFiles = 1;
    public const int ServiceMaxFiles = 5;
}
