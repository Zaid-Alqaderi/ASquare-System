namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityEmail
{
    public static string Normalize(string email) => email.Trim().ToUpperInvariant();
}
