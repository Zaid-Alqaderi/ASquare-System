namespace A.Square.PublicApi.Modules.CompanyContent.Domain;

public static class ContactChannelTypes
{
    public const string Email = "email";
    public const string Phone = "phone";
    public const string Social = "social";
    public const string Address = "address";

    public static bool IsSupported(string value) =>
        value is Email or Phone or Social or Address;
}
