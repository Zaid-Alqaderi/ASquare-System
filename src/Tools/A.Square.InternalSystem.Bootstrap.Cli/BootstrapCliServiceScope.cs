using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Bootstrap.Cli;

internal static class BootstrapCliServiceScope
{
    /// <summary>
    /// Resolves scoped services only from an async DI scope owned for the full command lifetime.
    /// Never resolve scoped dependencies from <see cref="IHost.Services"/> (the root provider).
    /// </summary>
    internal static async Task<TResult> ExecuteAsync<TResult>(
        IHost host,
        Func<IServiceProvider, Task<TResult>> action)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(action);

        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }
}
