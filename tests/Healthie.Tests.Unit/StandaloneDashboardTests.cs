using Healthie.Abstractions;
using Healthie.Abstractions.Enums;
using Healthie.Abstractions.Models;
using Healthie.Abstractions.StateProviding;
using Healthie.Dashboard;
using Healthie.DependencyInjection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Healthie.Tests.Unit;

public class StandaloneDashboardTests
{
    private const string Scheme = "Fixture";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null, "System Health", false)]
    [InlineData("Payments Health", "Payments Health", true)]
    [InlineData("</title><script>alert(1)</script>", "&lt;/title&gt;&lt;script&gt;alert(1)&lt;/script&gt;", false)]
    public async Task RendersNativeInteractiveMarkupAndEscapesTitle(string? title, string expected, bool allowMutations)
    {
        await using var app = await StartAsync(title: title, allowMutations: allowMutations);
        using var client = Client(app);
        using var page = await client.GetAsync("/healthie/dashboard", Ct);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.True(page.Headers.CacheControl!.NoStore);
        var html = await page.Content.ReadAsStringAsync(Ct);
        Assert.Contains("<title>" + expected + "</title>", html);
        Assert.DoesNotContain("<script>alert", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<!--Blazor:", html, StringComparison.Ordinal);
        Assert.Contains("Standalone synthetic checker", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<component type=", html, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(allowMutations, html.Contains("aria-label=\"Pause all checkers\"", StringComparison.Ordinal));
        using var negotiate = await client.PostAsync("/_blazor/negotiate?negotiateVersion=1", null, Ct);
        Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PageAndLiveConnectionFollowTheSamePolicy(bool withPathBase, bool allowMutations)
    {
        await using var app = await StartAsync(protectedRoute: true, withPathBase: withPathBase, allowMutations: allowMutations);
        using var client = Client(app);
        var prefix = withPathBase ? "/edge" : "";
        var pagePath = prefix + "/healthie/dashboard";
        var hub = prefix + "/_blazor";
        using var deniedPage = await client.GetAsync(pagePath, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, deniedPage.StatusCode);
        using var deniedNegotiation = await client.PostAsync(hub + "/negotiate?negotiateVersion=1", null, Ct);
        Assert.Equal(HttpStatusCode.Unauthorized, deniedNegotiation.StatusCode);

        client.DefaultRequestHeaders.Add("X-Fixture-Identity", "reader");
        using var readersPage = await client.GetAsync(pagePath, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, readersPage.StatusCode);
        using var readersNegotiation = await client.PostAsync(hub + "/negotiate?negotiateVersion=1", null, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, readersNegotiation.StatusCode);
        client.DefaultRequestHeaders.Remove("X-Fixture-Identity");
        client.DefaultRequestHeaders.Add("X-Fixture-Identity", "admin");
        using var allowedPage = await client.GetAsync(pagePath, Ct);
        Assert.Equal(HttpStatusCode.OK, allowedPage.StatusCode);
        Assert.True(allowedPage.Headers.CacheControl!.NoStore);
        var html = await allowedPage.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Standalone synthetic checker", html);
        Assert.Equal(allowMutations, html.Contains("aria-label=\"Pause all checkers\"", StringComparison.Ordinal));
        Assert.Contains("<base href=\"" + client.BaseAddress + (withPathBase ? "edge/" : "") + "\"", html);

        using var negotiation = await client.PostAsync(hub + "/negotiate?negotiateVersion=1", null, Ct);
        negotiation.EnsureSuccessStatusCode();
        using var descriptor = JsonDocument.Parse(await negotiation.Content.ReadAsStringAsync(Ct));
        var token = descriptor.RootElement.GetProperty("connectionToken").GetString();
        var webSocketUrl = new UriBuilder(new Uri(client.BaseAddress!, hub + "?id=" + Uri.EscapeDataString(token!)))
        {
            Scheme = "ws",
        }.Uri;
        using var deniedSocket = new ClientWebSocket();
        await Assert.ThrowsAsync<WebSocketException>(() => deniedSocket.ConnectAsync(webSocketUrl, Ct));

        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("X-Fixture-Identity", "admin");
        await socket.ConnectAsync(webSocketUrl, Ct);
        Assert.Equal(WebSocketState.Open, socket.State);

        // A live authenticated hub accepts the normal SignalR handshake. Negotiate alone would
        // pass even if a proxy or a mismapped transport left the dashboard inert.
        await socket.SendAsync(
            "{\"protocol\":\"blazorpack\",\"version\":1}\u001e"u8.ToArray(),
            WebSocketMessageType.Binary, endOfMessage: true, Ct);
        var reply = new byte[1024];
        var received = await socket.ReceiveAsync(reply, Ct);
        Assert.StartsWith("{}\u001e", System.Text.Encoding.UTF8.GetString(reply, 0, received.Count), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SameHostWithAnotherBlazorHubFailsClosedBeforeIssuingDescriptor()
    {
        await using var app = await StartAsync(protectedRoute: true, withPathBase: true, alternativeHub: true);
        using var client = Client(app);
        client.DefaultRequestHeaders.Add("X-Fixture-Identity", "admin");
        using var response = await client.GetAsync("/edge/healthie/dashboard", Ct);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(Ct);
        Assert.DoesNotContain("<!--Blazor:", html);
        Assert.DoesNotContain("Standalone synthetic checker", html);
    }

    [Fact]
    public async Task UnsupportedRouteGroupFailsDuringMappingRatherThanServingADeadDashboard()
    {
        var builder = WebApplication.CreateBuilder();
        await using var app = builder.Build();
        Assert.Throws<NotSupportedException>(() => app.MapGroup("/ops").MapHealthieUI());
    }

    private static HttpClient Client(WebApplication app) => new()
    {
        BaseAddress = new Uri(app.Urls.Single()),
        Timeout = TimeSpan.FromSeconds(20),
    };

    private static async Task<WebApplication> StartAsync(string? title = "Standalone test", bool protectedRoute = false,
        bool withPathBase = false, bool allowMutations = true, bool alternativeHub = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            // Keep the suite independent of a contributor's local launch settings.
            EnvironmentName = "Production",
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddAuthentication(Scheme).AddScheme<AuthenticationSchemeOptions, FixtureAuthentication>(Scheme, _ => { });
        builder.Services.AddAuthorizationBuilder().AddPolicy("Fixture admin", policy => policy.RequireRole("admin"));
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddHealthie()
            .AddHealthieUI(options =>
            {
                options.DashboardTitle = title!;
                options.AllowMutations = allowMutations;
            });
        builder.Services.AddSingleton<IPulseChecker, SyntheticChecker>();

        var app = builder.Build();
        if (withPathBase)
        {
            app.UsePathBase("/edge");
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        var endpoints = app.MapHealthieUI();
        if (protectedRoute)
        {
            endpoints.RequireAuthorization("Fixture admin");
        }

        if (alternativeHub)
        {
            app.MapBlazorHub("/other-circuit");
        }

        await app.StartAsync(Ct);
        return app;
    }

    private sealed class FixtureAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Fixture-Identity"].ToString();
            if (role is not ("admin" or "reader"))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class SyntheticChecker(IStateProvider provider) : PulseChecker(provider)
    {
        public override string DisplayName => "Standalone synthetic checker";

        public override Task<PulseCheckerResult> CheckAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new PulseCheckerResult(PulseCheckerHealth.Healthy));
    }
}
