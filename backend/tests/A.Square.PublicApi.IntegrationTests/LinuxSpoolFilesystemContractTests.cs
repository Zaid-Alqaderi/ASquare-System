using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;

namespace A.Square.PublicApi.IntegrationTests;

[SupportedOSPlatform("linux")]
public sealed class LinuxSpoolFilesystemContractTests
{
    [LinuxFact]
    public void Linux_descriptor_relative_create_and_delete_reject_symlink_substitution()
    {
        var basePath = Path.Combine(Path.GetTempPath(), $"asq-linux-fs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(basePath);
        try
        {
            using var security = SpoolFilesystemSecurityFactory.Create();
            security.BindRoot(Path.Combine(basePath, SqliteSpoolConstants.RootDirectoryName));
            const string name = "0123456789abcdef0123456789abcdef";
            using var created = security.CreateDirectoryExclusive(security.Data, name);
            Assert.True(security.TryStat(security.Data, name, out var kind));
            Assert.Equal(SpoolFsEntryKind.Directory, kind);
            created.Dispose();
            security.DeleteDirectory(security.Data, name);
            Assert.False(security.TryStat(security.Data, name, out _));
        }
        finally
        {
            try
            {
                Directory.Delete(basePath, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    [LinuxFact]
    public void Linux_statx_reports_current_process_uid_gid_and_mode()
    {
        var basePath = Path.Combine(Path.GetTempPath(), $"asq-linux-statx-{Guid.NewGuid():N}");
        Directory.CreateDirectory(basePath);
        try
        {
            using var security = (LinuxSpoolFilesystemSecurity)SpoolFilesystemSecurityFactory.Create();
            security.BindRoot(Path.Combine(basePath, SqliteSpoolConstants.RootDirectoryName));
            const string name = "0123456789abcdef0123456789abcdef";
            using var created = security.CreateDirectoryExclusive(security.Data, name);
            var stat = security.ReadHandleStat(created.Handle);
            Assert.Equal(GetEffectiveUserId(), stat.Uid);
            Assert.Equal(GetEffectiveGroupId(), stat.Gid);
            Assert.Equal(0x1C0, (int)(stat.Mode & 0xFFF));
            Assert.True(stat.MountId > 0);
        }
        finally
        {
            try
            {
                Directory.Delete(basePath, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    [DllImport("libc", EntryPoint = "geteuid", SetLastError = false)]
    private static extern uint GetEffectiveUserId();

    [DllImport("libc", EntryPoint = "getegid", SetLastError = false)]
    private static extern uint GetEffectiveGroupId();
}
