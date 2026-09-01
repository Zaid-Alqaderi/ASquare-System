namespace A.Square.InternalSystem.Modules.Vendors.Application;

public sealed class VendorValidationException(string message) : Exception(message);

public sealed class VendorAccessDeniedException : Exception
{
    public VendorAccessDeniedException()
        : base("The authenticated employee is not authorized to use the Vendor Directory.")
    {
    }
}

public sealed class VendorNotFoundException : Exception
{
    public VendorNotFoundException()
        : base("The requested vendor was not found.")
    {
    }
}

public sealed class VendorConcurrencyException : Exception
{
    public VendorConcurrencyException()
        : base("The vendor changed before this operation completed.")
    {
    }
}

public sealed class VendorDependencyUnavailableException(string message) : Exception(message);
