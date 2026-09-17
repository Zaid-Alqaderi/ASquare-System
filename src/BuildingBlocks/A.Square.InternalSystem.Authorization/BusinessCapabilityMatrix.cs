namespace A.Square.InternalSystem.Authorization;

public static class BusinessCapabilityMatrix
{
    public static bool Allows(BusinessRole role, string capability) => role switch
    {
        BusinessRole.Employee => capability is InternalCapabilities.ChatUse,
        BusinessRole.Head => capability is
            InternalCapabilities.CareerOpportunityManage
            or InternalCapabilities.ServiceManage
            or InternalCapabilities.ChatUse,
        BusinessRole.GlobalAdministrator => capability is
            InternalCapabilities.ContentReadInternal
            or InternalCapabilities.ContentManage
            or InternalCapabilities.ChatUse,
        BusinessRole.ChiefExecutiveOfficer => capability is
            InternalCapabilities.ContentReadInternal
            or InternalCapabilities.ContentManage
            or InternalCapabilities.CareerOpportunityManage
            or InternalCapabilities.CareerApplicationRead
            or InternalCapabilities.CareerApplicationManage
            or InternalCapabilities.ServiceManage
            or InternalCapabilities.ServiceRequestRead
            or InternalCapabilities.ServiceRequestManage
            or InternalCapabilities.ChatUse,
        _ => false,
    };
}

