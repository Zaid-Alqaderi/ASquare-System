namespace A.Square.InternalApi.Authorization;

public static class BusinessCapabilityMatrix
{
    public static bool Allows(BusinessRole role, string capability) => role switch
    {
        BusinessRole.Employee => capability is InternalCapabilities.ChatUse,
        BusinessRole.Head => capability is
            InternalCapabilities.CareerApplicationRead
            or InternalCapabilities.ServiceRequestRead
            or InternalCapabilities.ChatUse,
        BusinessRole.Administration or BusinessRole.ChiefExecutiveOfficer => capability is
            InternalCapabilities.ContentReadInternal
            or InternalCapabilities.ContentManage
            or InternalCapabilities.CareerOpportunityManage
            or InternalCapabilities.CareerApplicationRead
            or InternalCapabilities.ServiceManage
            or InternalCapabilities.ServiceRequestRead
            or InternalCapabilities.ChatUse,
        _ => false,
    };
}
