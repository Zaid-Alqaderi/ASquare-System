namespace A.Square.InternalApi.Authorization;

public static class InternalCapabilities
{
    public const string ContentReadInternal = "Content.ReadInternal";
    public const string ContentManage = "Content.Manage";
    public const string CareerOpportunityManage = "CareerOpportunity.Manage";
    public const string CareerApplicationRead = "CareerApplication.Read";
    public const string ServiceManage = "Service.Manage";
    public const string ServiceRequestRead = "ServiceRequest.Read";
    public const string ChatUse = "Chat.Use";

    public static IReadOnlyList<string> All { get; } =
    [
        ContentReadInternal,
        ContentManage,
        CareerOpportunityManage,
        CareerApplicationRead,
        ServiceManage,
        ServiceRequestRead,
        ChatUse,
    ];

    internal static bool RequiresDepartmentResource(string capability) =>
        capability is CareerApplicationRead or ServiceRequestRead;
}
