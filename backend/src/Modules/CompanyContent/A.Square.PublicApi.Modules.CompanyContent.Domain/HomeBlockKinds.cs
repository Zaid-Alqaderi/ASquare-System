namespace A.Square.PublicApi.Modules.CompanyContent.Domain;

public static class HomeBlockKinds
{
    public const string Mission = "Mission";
    public const string Ecosystem = "Ecosystem";
    public const string GivingBack = "GivingBack";
    public const string CallToAction = "CallToAction";

    public static IReadOnlyList<string> All { get; } =
        [Mission, Ecosystem, GivingBack, CallToAction];

    public static bool IsSupported(string value) =>
        value is Mission or Ecosystem or GivingBack or CallToAction;
}
