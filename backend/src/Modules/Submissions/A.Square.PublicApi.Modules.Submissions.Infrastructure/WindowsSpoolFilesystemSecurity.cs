using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

/// <summary>
/// Windows spool guards. Directories are created with exclusive <c>NtCreateFile(FILE_CREATE)</c>
/// relative to an anchored parent handle. Existing names are never treated as successful new
/// ownership. Reparse points are opened with <c>FILE_OPEN_REPARSE_POINT</c> and rejected.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsSpoolFilesystemSecurity : ISpoolFilesystemSecurity
{
    private const uint FileListDirectory = 0x0001;
    private const uint FileAddFile = 0x0002;
    private const uint FileAddSubdirectory = 0x0004;
    private const uint FileReadAttributes = 0x0080;
    private const uint FileWriteAttributes = 0x0100;
    private const uint FileTraverse = 0x0020;
    private const uint FileDeleteChild = 0x0040;
    private const uint DeleteAccess = 0x00010000;
    private const uint ReadControl = 0x00020000;
    private const uint WriteDac = 0x00040000;
    private const uint WriteOwner = 0x00080000;
    private const uint Synchronize = 0x00100000;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x1;
    private const uint FileShareWrite = 0x2;
    private const uint FileShareDelete = 0x4;
    private const uint FileAttributeDirectory = 0x10;
    private const uint FileAttributeNormal = 0x80;
    private const uint FileAttributeReparsePoint = 0x400;
    private const uint FileOpen = 1;
    private const uint FileCreate = 2;
    private const uint FileOpenIf = 3;
    private const uint FileDirectoryFile = 0x00000001;
    private const uint FileNonDirectoryFile = 0x00000040;
    private const uint FileSynchronousIoNonAlert = 0x00000020;
    private const uint FileOpenReparsePoint = 0x00200000;
    private const uint FileDeleteOnClose = 0x00001000;
    private const uint ObjCaseInsensitive = 0x00000040;
    private const uint StatusObjectNameCollision = 0xC0000035;
    private const uint StatusObjectNameNotFound = 0xC0000034;
    private const uint StatusObjectPathNotFound = 0xC000003A;
    private const uint StatusNoMoreFiles = 0x80000006;
    private const uint StatusNoSuchFile = 0xC000000F;
    private const int FileDirectoryInformation = 1;
    private const int FileBasicInfoClass = 0;
    private const int FileDispositionInfoClass = 4;
    private const uint CreateNew = 1;
    private const uint OpenExisting = 3;
    private const uint GenericReadWrite = GenericRead | GenericWrite;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const uint FileFlagPosixSemantics = 0x01000000;
    private const int ErrorFileExists = 80;
    private const int ErrorAlreadyExists = 183;
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;
    private const int HandleFlagInherit = 0x1;

    private static readonly WellKnownSidType[] ForbiddenSidTypes =
    [
        WellKnownSidType.WorldSid,
        WellKnownSidType.BuiltinUsersSid,
        WellKnownSidType.AuthenticatedUserSid,
        WellKnownSidType.AnonymousSid,
        WellKnownSidType.InteractiveSid,
        WellKnownSidType.NetworkSid,
    ];

    private SpoolDirectoryHandle? _root;
    private SpoolDirectoryHandle? _data;
    private bool _disposed;

    public string PlatformIdentity => "windows-ntcreate";

    public SpoolDirectoryHandle Root =>
        _root ?? throw new InvalidOperationException("The submission temp spool root is not bound.");

    public SpoolDirectoryHandle Data =>
        _data ?? throw new InvalidOperationException("The submission temp spool data directory is not bound.");

    public void BindRoot(string path)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var root = SpoolPaths.Normalize(path);
        ValidateVolume(root);
        var bound = OpenOrCreateDirectoryWalk(root);
        try
        {
            RejectReparseHandle(bound.Handle);
            EnsureProtectedDacl(bound.Handle);
            var data = TryStat(bound, SqliteSpoolConstants.DataDirectoryName, out var kind)
                && kind == SpoolFsEntryKind.Directory
                ? OpenDirectory(bound, SqliteSpoolConstants.DataDirectoryName)
                : CreateDirectoryExclusive(bound, SqliteSpoolConstants.DataDirectoryName);
            RejectReparseHandle(data.Handle);
            EnsureProtectedDacl(data.Handle);
            _root?.Dispose();
            _data?.Dispose();
            _root = bound;
            _data = data;
        }
        catch
        {
            bound.Dispose();
            throw;
        }
    }

    public SpoolDirectoryHandle OpenDirectory(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var handle = NtOpenRelative(
            parent.Handle,
            name,
            DirectoryAccess,
            FileOpen,
            FileDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint);
        try
        {
            MakeNonInheritable(handle);
            RejectReparseHandle(handle);
            EnsureProtectedDacl(handle);
            return new SpoolDirectoryHandle(handle, Path.Combine(parent.AbsolutePath, name));
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public SpoolDirectoryHandle CreateDirectoryExclusive(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var handle = NtOpenRelative(
            parent.Handle,
            name,
            DirectoryAccess,
            FileCreate,
            FileDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint,
            collisionMeansExists: true);
        try
        {
            MakeNonInheritable(handle);
            RejectReparseHandle(handle);
            ApplyPrivateDirectorySecurity(handle);
            return new SpoolDirectoryHandle(handle, Path.Combine(parent.AbsolutePath, name));
        }
        catch
        {
            handle.Dispose();
            try
            {
                DeleteDirectory(parent, name);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException)
            {
            }

            throw;
        }
    }

    public SpoolExclusiveFileResult CreateFileExclusive(SpoolDirectoryHandle parent, string name, int bufferSize)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var handle = NtOpenRelative(
            parent.Handle,
            name,
            GenericReadWrite | Synchronize | WriteDac | WriteOwner | ReadControl | DeleteAccess,
            FileCreate,
            FileNonDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint,
            collisionMeansExists: true,
            fileAttributes: FileAttributeNormal,
            shareAccess: 0);
        try
        {
            MakeNonInheritable(handle);
            RejectReparseHandle(handle);
            ApplyPrivateFileSecurity(handle);
            var stream = new FileStream(handle, FileAccess.ReadWrite, bufferSize, isAsync: false);
            return new SpoolExclusiveFileResult(stream, CreatedByThisAttempt: true);
        }
        catch
        {
            handle.Dispose();
            try
            {
                DeleteFile(parent, name);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException)
            {
            }

            throw;
        }
    }

    public FileStream OpenFile(SpoolDirectoryHandle parent, string name, FileAccess access, FileShare share)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var desired = access switch
        {
            FileAccess.Read => GenericRead | Synchronize | FileReadAttributes,
            FileAccess.Write => GenericWrite | Synchronize | FileWriteAttributes,
            FileAccess.ReadWrite => GenericReadWrite | Synchronize,
            _ => throw new InvalidOperationException("The submission temp spool file access is invalid."),
        };
        uint shareMode = 0;
        if ((share & FileShare.Read) != 0)
        {
            shareMode |= FileShareRead;
        }

        if ((share & FileShare.Write) != 0)
        {
            shareMode |= FileShareWrite;
        }

        if ((share & FileShare.Delete) != 0)
        {
            shareMode |= FileShareDelete;
        }

        var handle = NtOpenRelative(
            parent.Handle,
            name,
            desired,
            FileOpen,
            FileNonDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint,
            fileAttributes: FileAttributeNormal,
            shareAccess: shareMode);
        try
        {
            MakeNonInheritable(handle);
            RejectReparseHandle(handle);
            return new FileStream(handle, access, bufferSize: 1, isAsync: false);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public void EnforcePrivateFile(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        var handle = NtOpenRelative(
            parent.Handle,
            name,
            GenericReadWrite | Synchronize | WriteDac | WriteOwner | ReadControl,
            FileOpen,
            FileNonDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint,
            fileAttributes: FileAttributeNormal,
            shareAccess: FileShareRead | FileShareWrite | FileShareDelete);
        try
        {
            MakeNonInheritable(handle);
            RejectReparseHandle(handle);
            ApplyPrivateFileSecurity(handle);
        }
        finally
        {
            handle.Dispose();
        }
    }

    public void DeleteFile(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        if (!TryStat(parent, name, out var kind))
        {
            return;
        }

        if (kind != SpoolFsEntryKind.File)
        {
            throw new InvalidOperationException(
                "The submission temp spool path must not traverse a reparse point.");
        }

        using var handle = NtOpenRelative(
            parent.Handle,
            name,
            DeleteAccess | Synchronize | FileReadAttributes,
            FileOpen,
            FileNonDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint,
            fileAttributes: FileAttributeNormal,
            shareAccess: FileShareRead | FileShareWrite | FileShareDelete);
        RejectReparseHandle(handle);
        if (!DeleteFileByHandle(handle))
        {
            throw new IOException(
                "The submission temp spool file could not be deleted.",
                Marshal.GetLastPInvokeError());
        }
    }

    public void DeleteDirectory(SpoolDirectoryHandle parent, string name)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        using var handle = NtOpenRelative(
            parent.Handle,
            name,
            DeleteAccess | Synchronize | FileReadAttributes | FileListDirectory,
            FileOpen,
            FileDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint);
        RejectReparseHandle(handle);
        if (!RemoveDirectoryByHandle(handle))
        {
            throw new IOException(
                "The submission temp spool directory could not be deleted.",
                Marshal.GetLastPInvokeError());
        }
    }

    public bool TryStat(SpoolDirectoryHandle parent, string name, out SpoolFsEntryKind kind)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        SpoolPaths.EnsureRelativeName(name);
        try
        {
            using var handle = NtOpenRelative(
                parent.Handle,
                name,
                FileReadAttributes | Synchronize,
                FileOpen,
                FileSynchronousIoNonAlert | FileOpenReparsePoint);
            var attributes = GetAttributes(handle);
            if ((attributes & FileAttributeReparsePoint) != 0)
            {
                kind = SpoolFsEntryKind.Other;
                return true;
            }

            kind = (attributes & FileAttributeDirectory) != 0
                ? SpoolFsEntryKind.Directory
                : SpoolFsEntryKind.File;
            return true;
        }
        catch (IOException exception) when (IsNotFound(exception))
        {
            kind = SpoolFsEntryKind.Absent;
            return false;
        }
        catch (InvalidOperationException)
        {
            throw;
        }
    }

    public IReadOnlyList<string> ListNames(SpoolDirectoryHandle directory, int limit)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        RejectReparseHandle(directory.Handle);
        var names = new List<string>();
        var buffer = Marshal.AllocHGlobal(4096);
        try
        {
            var restart = true;
            while (names.Count < limit)
            {
                var status = NtQueryDirectoryFile(
                    directory.Handle,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    out _,
                    buffer,
                    4096,
                    FileDirectoryInformation,
                    false,
                    IntPtr.Zero,
                    restart);
                restart = false;
                if (status == StatusNoMoreFiles || status == StatusNoSuchFile)
                {
                    break;
                }

                if (unchecked((int)status) < 0)
                {
                    throw new IOException(
                        "The submission temp spool directory could not be listed.",
                        unchecked((int)status));
                }

                var offset = 0;
                while (true)
                {
                    var next = Marshal.ReadInt32(buffer, offset);
                    var attributes = Marshal.ReadInt32(buffer, offset + 56);
                    var nameLength = Marshal.ReadInt32(buffer, offset + 60);
                    var name = Marshal.PtrToStringUni(buffer + offset + 64, nameLength / 2);
                    if (name is not "." and not "..")
                    {
                        if ((attributes & unchecked((int)FileAttributeReparsePoint)) != 0)
                        {
                            throw new InvalidOperationException(
                                "The submission temp spool path must not traverse a reparse point.");
                        }

                        names.Add(name);
                        if (names.Count >= limit)
                        {
                            break;
                        }
                    }

                    if (next == 0)
                    {
                        break;
                    }

                    offset += next;
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return names;
    }

    public bool DirectoryIsEmpty(SpoolDirectoryHandle directory) => ListNames(directory, 1).Count == 0;

    public void RejectReparsePath(string path)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var walk = OpenExistingDirectoryWalk(SpoolPaths.Normalize(path));
        RejectReparseHandle(walk.Handle);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _data?.Dispose();
        _root?.Dispose();
        _data = null;
        _root = null;
    }

    private SpoolDirectoryHandle OpenOrCreateDirectoryWalk(string path)
    {
        var rootPath = Path.GetPathRoot(path) ?? throw new InvalidOperationException(
            "The submission temp spool root must be on a local drive letter.");
        var current = OpenVolumeRoot(rootPath);
        var components = SpoolPaths.SplitComponents(path);
        try
        {
            for (var index = 0; index < components.Count; index++)
            {
                var name = components[index];
                var isFinal = index == components.Count - 1;
                var isParentOfFinal = index == components.Count - 2;
                SafeFileHandle next;
                if (isFinal)
                {
                    try
                    {
                        next = NtOpenRelative(
                            current,
                            name,
                            DirectoryAccess,
                            FileOpen,
                            FileDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint);
                    }
                    catch (IOException exception) when (IsNotFound(exception))
                    {
                        next = NtOpenRelative(
                            current,
                            name,
                            DirectoryAccess,
                            FileCreate,
                            FileDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint,
                            collisionMeansExists: true);
                        ApplyPrivateDirectorySecurity(next);
                    }
                }
                else
                {
                    next = NtOpenRelative(
                        current,
                        name,
                        isParentOfFinal ? ParentDirectoryAccess : TraverseDirectoryAccess,
                        FileOpen,
                        FileDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint);
                }

                current.Dispose();
                current = next;
                MakeNonInheritable(current);
                RejectReparseHandle(current);
                if (isFinal)
                {
                    EnsureProtectedDacl(current);
                }
            }

            return new SpoolDirectoryHandle(current, path);
        }
        catch
        {
            current.Dispose();
            throw;
        }
    }

    private SpoolDirectoryHandle OpenExistingDirectoryWalk(string path)
    {
        var rootPath = Path.GetPathRoot(path) ?? throw new InvalidOperationException(
            "The submission temp spool path is invalid.");
        var current = OpenVolumeRoot(rootPath);
        try
        {
            foreach (var name in SpoolPaths.SplitComponents(path))
            {
                var next = NtOpenRelative(
                    current,
                    name,
                    TraverseDirectoryAccess,
                    FileOpen,
                    FileDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint);
                current.Dispose();
                current = next;
                RejectReparseHandle(current);
            }

            return new SpoolDirectoryHandle(current, path);
        }
        catch
        {
            current.Dispose();
            throw;
        }
    }

    private static SafeFileHandle OpenVolumeRoot(string rootPath)
    {
        var ntPath = ToNtPath(SpoolPaths.TrimTrailingSeparators(rootPath) + "\\");
        var handle = NtOpenAbsolute(
            ntPath,
            TraverseDirectoryAccess,
            FileOpen,
            FileDirectoryFile | FileSynchronousIoNonAlert | FileOpenReparsePoint);
        MakeNonInheritable(handle);
        RejectReparseHandle(handle);
        return handle;
    }

    private static void ValidateVolume(string root)
    {
        if (root.StartsWith(@"\\", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The submission temp spool root must not be a UNC or network path.");
        }

        var pathRoot = Path.GetPathRoot(root);
        if (string.IsNullOrEmpty(pathRoot) || pathRoot.Length < 3 || pathRoot[1] != ':')
        {
            throw new InvalidOperationException("The submission temp spool root must be on a local drive letter.");
        }

        var drive = new DriveInfo(pathRoot);
        if (drive.DriveType is not DriveType.Fixed)
        {
            throw new InvalidOperationException("The submission temp spool root must be on a local fixed drive.");
        }
    }

    private static uint DirectoryAccess =>
        FileListDirectory | FileAddFile | FileAddSubdirectory | FileTraverse | FileDeleteChild
        | FileReadAttributes | FileWriteAttributes | DeleteAccess | ReadControl | WriteDac
        | WriteOwner | Synchronize;

    private static uint TraverseDirectoryAccess =>
        FileListDirectory | FileTraverse | FileReadAttributes | Synchronize;

    private static uint ParentDirectoryAccess =>
        TraverseDirectoryAccess | FileAddSubdirectory;

    private static SafeFileHandle NtOpenRelative(
        SafeFileHandle parent,
        string name,
        uint access,
        uint disposition,
        uint options,
        bool collisionMeansExists = false,
        uint fileAttributes = FileAttributeDirectory,
        uint shareAccess = FileShareRead | FileShareWrite | FileShareDelete)
    {
        var unicode = AllocateUnicodeString(name);
        try
        {
            var attributes = new ObjectAttributes
            {
                Length = Marshal.SizeOf<ObjectAttributes>(),
                RootDirectory = parent.DangerousGetHandle(),
                ObjectName = unicode,
                Attributes = ObjCaseInsensitive,
            };
            return NtCreate(
                access,
                ref attributes,
                disposition,
                options,
                collisionMeansExists,
                fileAttributes,
                shareAccess);
        }
        finally
        {
            FreeUnicodeString(unicode);
        }
    }

    private static SafeFileHandle NtOpenAbsolute(
        string ntPath,
        uint access,
        uint disposition,
        uint options)
    {
        var unicode = AllocateUnicodeString(ntPath);
        try
        {
            var attributes = new ObjectAttributes
            {
                Length = Marshal.SizeOf<ObjectAttributes>(),
                RootDirectory = IntPtr.Zero,
                ObjectName = unicode,
                Attributes = ObjCaseInsensitive,
            };
            return NtCreate(
                access,
                ref attributes,
                disposition,
                options,
                collisionMeansExists: false,
                FileAttributeDirectory,
                FileShareRead | FileShareWrite | FileShareDelete);
        }
        finally
        {
            FreeUnicodeString(unicode);
        }
    }

    private static SafeFileHandle NtCreate(
        uint access,
        ref ObjectAttributes attributes,
        uint disposition,
        uint options,
        bool collisionMeansExists,
        uint fileAttributes,
        uint shareAccess)
    {
        var status = NtCreateFile(
            out var raw,
            access,
            ref attributes,
            out _,
            IntPtr.Zero,
            fileAttributes,
            shareAccess,
            disposition,
            options,
            IntPtr.Zero,
            0);
        if (status == StatusObjectNameCollision && collisionMeansExists)
        {
            throw new InvalidOperationException("The submission temp spool entry already exists.");
        }

        if (unchecked((int)status) < 0)
        {
            throw new IOException(
                "The submission temp spool path could not be opened.",
                unchecked((int)status));
        }

        return new SafeFileHandle(raw, ownsHandle: true);
    }

    private static void RejectReparseHandle(SafeFileHandle handle)
    {
        var attributes = GetAttributes(handle);
        if ((attributes & FileAttributeReparsePoint) != 0)
        {
            throw new InvalidOperationException(
                "The submission temp spool path must not traverse a reparse point.");
        }
    }

    private static uint GetAttributes(SafeFileHandle handle)
    {
        var info = new FileBasicInfo();
        if (!GetFileInformationByHandleEx(handle, FileBasicInfoClass, ref info, (uint)Marshal.SizeOf<FileBasicInfo>()))
        {
            throw new IOException(
                "The submission temp spool path could not be inspected.",
                Marshal.GetLastPInvokeError());
        }

        return info.FileAttributes;
    }

    private static void EnsureProtectedDacl(SafeFileHandle handle)
    {
        var security = GetHandleSecurity(handle);
        var owner = security.GetOwner(typeof(SecurityIdentifier));
        if (!CurrentUser().Equals(owner))
        {
            throw new InvalidOperationException(
                "The submission temp spool root must be owned by the current process identity.");
        }

        if (security.AreAccessRulesProtected is false)
        {
            throw new InvalidOperationException(
                "The submission temp spool root must use a protected access control list.");
        }

        var forbidden = ForbiddenSidTypes
            .Select(type => new SecurityIdentifier(type, null))
            .ToArray();
        foreach (FileSystemAccessRule rule in security.GetAccessRules(
                     includeExplicit: true,
                     includeInherited: true,
                     typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType is not AccessControlType.Allow)
            {
                continue;
            }

            if (forbidden.Any(sid => sid.Equals(rule.IdentityReference)))
            {
                throw new InvalidOperationException(
                    "The submission temp spool root must not grant access to broad security groups.");
            }
        }
    }

    private static void ApplyPrivateDirectorySecurity(SafeFileHandle handle)
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.SetOwner(CurrentUser());
        security.AddAccessRule(
            new FileSystemAccessRule(
                CurrentUser(),
                FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,
                AccessControlType.Allow));
        SetHandleSecurity(handle, security);
        EnsureProtectedDacl(handle);
    }

    private static void ApplyPrivateFileSecurity(SafeFileHandle handle)
    {
        var security = new FileSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.SetOwner(CurrentUser());
        security.AddAccessRule(
            new FileSystemAccessRule(
                CurrentUser(),
                FileSystemRights.FullControl,
                AccessControlType.Allow));
        SetHandleSecurity(handle, security);
    }

    private static CommonObjectSecurity GetHandleSecurity(SafeFileHandle handle)
    {
        var length = 0;
        GetKernelObjectSecurity(handle, OwnerDaclInfo, IntPtr.Zero, 0, ref length);
        var buffer = Marshal.AllocHGlobal(length);
        try
        {
            if (!GetKernelObjectSecurity(handle, OwnerDaclInfo, buffer, length, ref length))
            {
                throw new InvalidOperationException(
                    "The submission temp spool security descriptor could not be read.");
            }

            var bytes = new byte[length];
            Marshal.Copy(buffer, bytes, 0, length);
            var security = new DirectorySecurity();
            security.SetSecurityDescriptorBinaryForm(bytes);
            return security;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static void SetHandleSecurity(SafeFileHandle handle, CommonObjectSecurity security)
    {
        var bytes = security.GetSecurityDescriptorBinaryForm()
            ?? throw new InvalidOperationException(
                "The submission temp spool security descriptor could not be built.");
        var buffer = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, buffer, bytes.Length);
            if (!SetKernelObjectSecurity(handle, ProtectedOwnerDaclInfo, buffer))
            {
                throw new InvalidOperationException(
                    "The submission temp spool permissions could not be enforced.");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private const int OwnerDaclInfo = 0x00000001 | 0x00000004;
    private const int ProtectedOwnerDaclInfo = OwnerDaclInfo | unchecked((int)0x80000000);

    private static SecurityIdentifier CurrentUser()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return identity.User
            ?? throw new InvalidOperationException(
                "The submission temp spool owner identity could not be resolved.");
    }

    private static bool IsNotFound(IOException exception)
    {
        var code = unchecked((uint)exception.HResult);
        return code is StatusObjectNameNotFound or StatusObjectPathNotFound
            || exception.HResult is ErrorFileNotFound or ErrorPathNotFound or unchecked((int)StatusObjectNameNotFound);
    }

    private static string ToNtPath(string win32) => @"\??\" + win32;

    private static IntPtr AllocateUnicodeString(string value)
    {
        var native = Marshal.StringToHGlobalUni(value);
        var length = checked((ushort)(value.Length * 2));
        var block = Marshal.AllocHGlobal(Marshal.SizeOf<UnicodeString>());
        var unicode = new UnicodeString
        {
            Length = length,
            MaximumLength = length,
            Buffer = native,
        };
        Marshal.StructureToPtr(unicode, block, false);
        return block;
    }

    private static void FreeUnicodeString(IntPtr block)
    {
        if (block == IntPtr.Zero)
        {
            return;
        }

        var unicode = Marshal.PtrToStructure<UnicodeString>(block);
        if (unicode.Buffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(unicode.Buffer);
        }

        Marshal.FreeHGlobal(block);
    }

    private static void MakeNonInheritable(SafeFileHandle handle)
    {
        if (!SetHandleInformation(handle, HandleFlagInherit, 0))
        {
            throw new InvalidOperationException(
                "The submission temp spool handle could not be marked non-inheritable.");
        }
    }

    private static bool DeleteFileByHandle(SafeFileHandle handle)
    {
        var disposition = new FileDispositionInfo { DeleteFile = true };
        return SetFileInformationByHandle(handle, FileDispositionInfoClass, ref disposition, (uint)Marshal.SizeOf<FileDispositionInfo>());
    }

    private static bool RemoveDirectoryByHandle(SafeFileHandle handle) => DeleteFileByHandle(handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct ObjectAttributes
    {
        public int Length;
        public IntPtr RootDirectory;
        public IntPtr ObjectName;
        public uint Attributes;
        public IntPtr SecurityDescriptor;
        public IntPtr SecurityQualityOfService;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct UnicodeString
    {
        public ushort Length;
        public ushort MaximumLength;
        public IntPtr Buffer;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoStatusBlock
    {
        public IntPtr Status;
        public IntPtr Information;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileBasicInfo
    {
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public uint FileAttributes;
        public uint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileDispositionInfo
    {
        [MarshalAs(UnmanagedType.U1)]
        public bool DeleteFile;
    }

    [DllImport("ntdll.dll")]
    private static extern uint NtCreateFile(
        out IntPtr fileHandle,
        uint desiredAccess,
        ref ObjectAttributes objectAttributes,
        out IoStatusBlock ioStatusBlock,
        IntPtr allocationSize,
        uint fileAttributes,
        uint shareAccess,
        uint createDisposition,
        uint createOptions,
        IntPtr eaBuffer,
        uint eaLength);

    [DllImport("ntdll.dll")]
    private static extern uint NtQueryDirectoryFile(
        SafeFileHandle fileHandle,
        IntPtr eventHandle,
        IntPtr apcRoutine,
        IntPtr apcContext,
        out IoStatusBlock ioStatusBlock,
        IntPtr fileInformation,
        uint length,
        int fileInformationClass,
        [MarshalAs(UnmanagedType.U1)] bool returnSingleEntry,
        IntPtr fileName,
        [MarshalAs(UnmanagedType.U1)] bool restartScan);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(
        SafeFileHandle handle,
        int infoClass,
        ref FileBasicInfo info,
        uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(
        SafeFileHandle handle,
        int infoClass,
        ref FileDispositionInfo info,
        uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetHandleInformation(SafeFileHandle handle, int mask, int flags);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKernelObjectSecurity(
        SafeFileHandle handle,
        int securityInformation,
        IntPtr securityDescriptor,
        int length,
        ref int lengthNeeded);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKernelObjectSecurity(
        SafeFileHandle handle,
        int securityInformation,
        IntPtr securityDescriptor);
}
