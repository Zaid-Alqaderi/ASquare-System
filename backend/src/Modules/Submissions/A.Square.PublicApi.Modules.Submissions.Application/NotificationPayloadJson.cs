using System.Text.Json;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class NotificationPayloadJson
{
    public static string Create(string template, string referenceCode, DateTimeOffset submittedAt)
    {
        return JsonSerializer.Serialize(
            new Dictionary<string, string>
            {
                ["template"] = template,
                ["referenceCode"] = referenceCode,
                ["submittedAt"] = submittedAt.ToUniversalTime().ToString("O"),
            });
    }
}
