namespace A.Square.InternalSystem.Website.Content.Domain;

public static class ContactPageSectionKinds
{
    public const string Hero = "Hero";
    public const string ServicePath = "ServicePath";
    public const string CareerPath = "CareerPath";
    public const string GeneralMeeting = "GeneralMeeting";

    public static bool IsSupported(string value) =>
        value is Hero or ServicePath or CareerPath or GeneralMeeting;
}
