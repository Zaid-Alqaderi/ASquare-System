using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace A.Square.InternalApi.Host;

public sealed class SignalRBackplaneOptions
{
    public const string SectionName = "SignalR";

    public bool Required { get; init; }

    public string Provider { get; init; } = string.Empty;

    public string ConnectionString { get; init; } = string.Empty;

    internal bool IsConfigured =>
        string.Equals(Provider, "Redis", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(ConnectionString);
}

public interface ISignalRBackplaneStatus
{
    bool IsConfigured { get; }

    bool IsRequired { get; }
}

internal sealed class SignalRBackplaneStatus(SignalRBackplaneOptions options) : ISignalRBackplaneStatus
{
    public bool IsConfigured => options.IsConfigured;

    public bool IsRequired => options.Required;
}

public static class SignalRBackplaneServiceCollectionExtensions
{
    public static IServiceCollection AddConfiguredSignalRBackplane(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SignalRBackplaneOptions>()
            .Bind(configuration.GetSection(SignalRBackplaneOptions.SectionName));
        var options = configuration
            .GetSection(SignalRBackplaneOptions.SectionName)
            .Get<SignalRBackplaneOptions>() ?? new SignalRBackplaneOptions();

        var signalR = services.AddSignalR();
        if (options.IsConfigured)
        {
            signalR.AddStackExchangeRedis(options.ConnectionString);
        }

        services.AddSingleton<ISignalRBackplaneStatus>(new SignalRBackplaneStatus(options));
        return services;
    }
}

internal static class SignalRBackplaneConfigurationGuard
{
    internal static void ThrowIfRequired(IServiceProvider services)
    {
        var status = services.GetRequiredService<ISignalRBackplaneStatus>();
        if (status.IsRequired && !status.IsConfigured)
        {
            throw new InvalidOperationException(
                "SignalR scale-out is required but no supported backplane is configured. Set SignalR:Provider=Redis and SignalR:ConnectionString.");
        }
    }
}
