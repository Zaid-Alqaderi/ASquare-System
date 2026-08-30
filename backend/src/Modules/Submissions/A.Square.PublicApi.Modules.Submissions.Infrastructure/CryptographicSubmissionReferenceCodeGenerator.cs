using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

/// <summary>
/// Application-port adapter over the Domain Crockford reference-code generator.
/// </summary>
internal sealed class CryptographicSubmissionReferenceCodeGenerator : ISubmissionReferenceCodeGenerator
{
    private readonly SubmissionReferenceCodeGenerator _generator = new();

    public string Generate() => _generator.Generate();
}
