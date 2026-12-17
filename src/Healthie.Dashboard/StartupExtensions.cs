using Healthie.Dashboard.Components;
using Healthie.Dashboard.Diagnostics;
using Healthie.Dashboard.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Healthie.Dashboard;

/// <summary>
/// Extension methods for registering the Healthie.NET UI dashboard with dependency injection
/// and mapping it to an endpoint.
/// </summary>
public static class StartupExtensions
{
    /// <summary>
    /// The fixed path where the Healthie.NET dashboard is served.
    /// </summary>
    public const string DashboardPath = "/healthie/dashboard";

    /// <summary>
    /// Registers the Healthie.NET UI dashboard services with the service collection.
    /// </summary>
    /// <param name="services">The service collection to register with.</param>
    /// <param name="configure">
    /// An optional action to configure <see cref="HealthieUIOptions"/>.
    /// </param>
    /// <returns>The service collection for fluent chaining.</returns>
    public static IServiceCollection AddHealthieUI(
        this IServiceCollection services,
        Action<HealthieUIOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = new HealthieUIOptions();
        configure?.Invoke(options);

        services.AddSingleton(options);
        // One per application: it bridges each prerender to its interactive circuit, which are
        // separate scopes on the same server, so the store that connects them must outlive both.
        services.AddSingleton<DashboardStateHandoff>();
        services.AddScoped<IHealthieDashboardService, HealthieDashboardService>();
        services.AddScoped<HealthieThemeState>();

        // Says so at startup if the board ends up reachable without authenticating while its
        // controls are on. TryAdd because calling this twice should not warn twice.
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IHostedService, UnauthenticatedDashboardWarning>());

        return services;
    }

    /// <summary>
    /// Maps the standalone Healthie.NET dashboard to <c>/healthie/dashboard</c> and its
    /// interactive server endpoints. Call this only in a host without another Blazor hub.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>
    /// Conventions for the document and its interactive endpoints. For example,
    /// <c>.RequireAuthorization("AdminPolicy")</c> gates the page and the live connection.
    /// </returns>
    /// <remarks>
    /// Register <c>AddRazorComponents().AddInteractiveServerComponents()</c> before building the
    /// host, and set up static files and antiforgery middleware. In an existing Blazor app, embed
    /// <see cref="HealthieDashboard"/> in a Razor page and use that app's authorization instead.
    /// </remarks>
    public static IEndpointConventionBuilder MapHealthieUI(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        if (endpoints is RouteGroupBuilder)
        {
            throw new NotSupportedException("MapHealthieUI must be mapped on the app directly. Apply authorization to the result and use UsePathBase if the whole app is mounted under a prefix.");
        }

        var dashboard = endpoints.MapRazorComponents<StandaloneDashboardPage>().AddInteractiveServerRenderMode();
        return dashboard.WithMetadata(new StandaloneDashboardEndpoint());
    }

    internal sealed class StandaloneDashboardEndpoint;
}
