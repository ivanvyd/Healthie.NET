using Healthie.Abstractions;
using Healthie.Abstractions.Scheduling;
using Healthie.Abstractions.StateProviding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Healthie.Checkers;

/// <summary>Registration for opt-in evidence-producing HTTP checks.</summary>
public static class HttpAssertionsExtensions
{
    /// <summary>
    /// Checks an absolute HTTP(S) endpoint and stores the measured assertions in the normal checker
    /// state. Supply authentication through the named client, not the URL. The regular
    /// <see cref="HttpPulseChecker"/> is unaffected.
    /// </summary>
    public static IServiceCollection AddHealthieHttpAssertions(
        this IServiceCollection services,
        string name,
        Uri url,
        PulseSchedule schedule,
        HttpAssertions assertions,
        uint unhealthyThreshold = 0)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(assertions);
        if (!url.IsAbsoluteUri || url.Scheme is not ("https" or "http") ||
            url.UserInfo.Length != 0 || url.Query.Length != 0 || url.Fragment.Length != 0)
        {
            throw new ArgumentException("Use an absolute HTTP(S) endpoint without credentials, query or fragment.", nameof(url));
        }

        assertions.Validate();
        services.TryAddSingleton<IHttpAssertionEvaluator, HttpAssertionEvaluator>();
        services.AddHttpClient(HttpAssertionPulseChecker.HttpClientName)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler((handler, _) =>
            {
                // Measure the configured endpoint, not the sign-in page it might redirect to.
                // Never share a cookie jar between endpoints.
                if (handler is SocketsHttpHandler sockets)
                {
                    sockets.AllowAutoRedirect = false;
                    sockets.UseCookies = false;
                }
                else if (handler is HttpClientHandler client)
                {
                    client.AllowAutoRedirect = false;
                    client.UseCookies = false;
                }
            });

        return services.AddSingleton<IPulseChecker>(provider => new HttpAssertionPulseChecker(
            provider.GetRequiredService<IStateProvider>(),
            provider.GetRequiredService<IHttpClientFactory>(),
            provider.GetRequiredService<IHttpAssertionEvaluator>(),
            name, url, schedule, assertions, unhealthyThreshold));
    }
}
