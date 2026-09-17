using System.Security.Cryptography;

namespace A.Square.InternalSystem.Website.Submissions.Domain;

/// <summary>
/// Cryptographically secure generator for ASQ-XXXX-XXXX-XXXX-XXXX reference codes
/// using 80 bits of entropy encoded as Crockford Base32.
/// </summary>
public sealed class SubmissionReferenceCodeGenerator
{
    private const int EntropyByteCount = 10;
    private const int EncodedCharacterCount = 16;

    public string Generate()
    {
        Span<byte> entropy = stackalloc byte[EntropyByteCount];
        RandomNumberGenerator.Fill(entropy);

        Span<char> encoded = stackalloc char[EncodedCharacterCount];
        var buffer = 0;
        var bitsInBuffer = 0;
        var encodedIndex = 0;

        foreach (var value in entropy)
        {
            buffer = (buffer << 8) | value;
            bitsInBuffer += 8;

            while (bitsInBuffer >= 5)
            {
                bitsInBuffer -= 5;
                var alphabetIndex = (buffer >> bitsInBuffer) & 0x1F;
                encoded[encodedIndex++] = SubmissionReferenceCodes.Alphabet[alphabetIndex];
            }
        }

        if (encodedIndex != EncodedCharacterCount || bitsInBuffer != 0)
        {
            throw new InvalidOperationException(
                "Reference-code generation produced an unexpected bit length.");
        }

        return string.Concat(
            SubmissionReferenceCodes.Prefix,
            "-",
            new string(encoded[..4]),
            "-",
            new string(encoded[4..8]),
            "-",
            new string(encoded[8..12]),
            "-",
            new string(encoded[12..16]));
    }
}
