using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class IdempotencyKeyValidationTests
{
    [Theory]
    [InlineData("a1b2c3d4-e5f6-4789-a012-3456789abcde")]
    [InlineData("A1B2C3D4-E5F6-4789-A012-3456789ABCDE")]
    public void Accepts_hyphenated_uuid_v4_case_insensitive_hex(string value)
    {
        var parsed = IdempotencyKeys.ParseUuidV4(value);
        Assert.Equal(Guid.Parse(value), parsed);
        Assert.Equal(4, parsed.Version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("a1b2c3d4e5f64789a0123456789abcde")]
    [InlineData("a1b2c3d4-e5f6-4789-a012-3456789abcde ")]
    [InlineData(" a1b2c3d4-e5f6-4789-a012-3456789abcde")]
    [InlineData("a1b2c3d4-e5f6-3789-a012-3456789abcde")]
    [InlineData("a1b2c3d4-e5f6-5789-a012-3456789abcde")]
    [InlineData("a1b2c3d4-e5f6-6789-a012-3456789abcde")]
    [InlineData("a1b2c3d4-e5f6-8789-a012-3456789abcde")]
    public void Rejects_invalid_idempotency_key_forms(string? value)
    {
        Assert.Throws<SubmissionException>(() => IdempotencyKeys.ParseUuidV4(value));
    }
}
