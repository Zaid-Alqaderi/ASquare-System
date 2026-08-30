namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

/// <summary>
/// Reports available free bytes for the volume hosting the spool root. Production uses
/// <see cref="DriveInfoSpoolVolumeFreeSpace"/>; tests inject a controlled implementation.
/// </summary>
internal interface ISpoolVolumeFreeSpace
{
    long GetAvailableFreeSpaceBytes(string rootPath);
}

internal sealed class DriveInfoSpoolVolumeFreeSpace : ISpoolVolumeFreeSpace
{
    internal static readonly DriveInfoSpoolVolumeFreeSpace Instance = new();

    public long GetAvailableFreeSpaceBytes(string rootPath)
    {
        var normalized = SpoolPaths.Normalize(rootPath);
        var driveRoot = Path.GetPathRoot(normalized) ?? normalized;
        return new DriveInfo(driveRoot).AvailableFreeSpace;
    }
}

/// <summary>Test-only controllable free-space seam.</summary>
internal sealed class ConfigurableSpoolVolumeFreeSpace : ISpoolVolumeFreeSpace
{
    private long _availableBytes;

    internal ConfigurableSpoolVolumeFreeSpace(long availableBytes) => _availableBytes = availableBytes;

    internal void SetAvailableBytes(long availableBytes) => _availableBytes = availableBytes;

    public long GetAvailableFreeSpaceBytes(string rootPath) => _availableBytes;
}
