using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;

namespace Healthie.Dashboard.Components;

/// <summary>The Razor host for the standalone dashboard. Register it through MapHealthieUI.</summary>
public partial class StandaloneDashboardPage
{
    private const string BlazorHubType = "Microsoft.AspNetCore.Components.Server.ComponentHub";

    [Inject] private EndpointDataSource Endpoints { get; set; } = default!;
    [CascadingParameter] private HttpContext RequestContext { get; set; } = default!;

    private string FrameworkScript =>
#if NET10_0_OR_GREATER
        // .NET 10 serves the runtime script as a static web asset of the application.
        Assets["_framework/blazor.web.js"];
#else
        "_framework/blazor.web.js";
#endif

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        var owner = RequestContext.GetEndpoint()?.Metadata.GetMetadata<StartupExtensions.StandaloneDashboardEndpoint>();

        // Component descriptors are valid across hubs in the same app. Do not issue one if a
        // connection could open via a different endpoint or this page was mapped by another app.
        if (owner is null || Endpoints.Endpoints.Any(endpoint =>
                endpoint.Metadata.GetMetadata<HubMetadata>()?.HubType.FullName == BlazorHubType
                && !ReferenceEquals(owner, endpoint.Metadata.GetMetadata<StartupExtensions.StandaloneDashboardEndpoint>())))
        {
            throw new InvalidOperationException("MapHealthieUI is for a standalone host without another Blazor hub. Embed HealthieDashboard in an existing Blazor app.");
        }

        RequestContext.Response.Headers.CacheControl = "no-store";
    }
}
