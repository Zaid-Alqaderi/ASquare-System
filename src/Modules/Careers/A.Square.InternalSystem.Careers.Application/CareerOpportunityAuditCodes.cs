namespace A.Square.InternalSystem.Careers.Application;

public static class CareerOpportunityAuditCodes
{
    public const string ModuleCode = "Careers";
    public const string ResourceType = "CareerOpportunity";
    public const int SnapshotSchemaVersion = 1;

    public const string CareerOpportunityPublished = "CareerOpportunityPublished";
    public const string CareerOpportunityCreateDenied = "CareerOpportunityCreateDenied";
    public const string CareerOpportunityUpdated = "CareerOpportunityUpdated";
    public const string CareerOpportunityUpdateDenied = "CareerOpportunityUpdateDenied";
    public const string CareerOpportunityArchived = "CareerOpportunityArchived";
    public const string CareerOpportunityArchiveDenied = "CareerOpportunityArchiveDenied";
}
