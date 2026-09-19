namespace A.Square.InternalSystem.VendorDirectory.Application;

public static class VendorDirectoryAuditCodes
{
    public const string ModuleCode = "VendorDirectory";
    public const string ResourceType = "Vendor";
    public const int SnapshotSchemaVersion = 1;

    public const string VendorCreated = "VendorCreated";
    public const string VendorUpdated = "VendorUpdated";
    public const string VendorArchived = "VendorArchived";
    public const string VendorRestored = "VendorRestored";
    public const string VendorCreateDenied = "VendorCreateDenied";
    public const string VendorManageDenied = "VendorManageDenied";
}
