namespace A.Square.InternalSystem.FileStorage;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string RootPath { get; set; } = "storage";

    internal string ResolvedRootFullPath { get; set; } = string.Empty;
}
