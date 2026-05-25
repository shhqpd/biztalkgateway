using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Options;
using Uni.BizGateway.Models;
using Uni.BizGateway.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient("gateway");
builder.Services.Configure<GatewayOptions>(builder.Configuration);
builder.Services.AddSingleton<RouteMatcherService>();
builder.Services.AddSingleton<IAuthValidationService, AuthValidationService>();
builder.Services.AddSingleton<IProxyRequestHandler, ProxyRequestHandler>();

var app = builder.Build();
var options = app.Services.GetRequiredService<IOptions<GatewayOptions>>().Value;
var matcher = app.Services.GetRequiredService<RouteMatcherService>();
var authService = app.Services.GetRequiredService<IAuthValidationService>();
var proxyHandler = app.Services.GetRequiredService<IProxyRequestHandler>();

app.Use(async (context, next) =>
{
    if (matcher.TryMatchInboundRoute(context.Request.Path, context.Request.Method, out var route, out _))
    {
        if (!string.IsNullOrWhiteSpace(route.AuthProfile) && options.AuthProfiles.TryGetValue(route.AuthProfile, out var profile))
        {
            var authorizationHeader = context.Request.Headers.Authorization.ToString();
            if (!await authService.ValidateAsync(authorizationHeader, profile))
            {
                context.Response.Headers["WWW-Authenticate"] = profile.Type.Equals("Basic", StringComparison.OrdinalIgnoreCase)
                    ? "Basic realm=\"Uni.BizGateway\""
                    : "Bearer";
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("Unauthorized");
                return;
            }
        }
    }

    await next.Invoke();
});

app.Map("/{**catchAll}", async context =>
{
    var path = context.Request.Path;
    var method = context.Request.Method;

    if (matcher.TryMatchInboundRoute(path, method, out var inboundRoute, out var inboundValues))
    {
        if (!options.BizTalkTargets.TryGetValue(inboundRoute.Target, out var target))
        {
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
            await context.Response.WriteAsync($"BizTalk target not found: {inboundRoute.Target}");
            return;
        }

        await proxyHandler.ForwardRequestAsync(context, target.Address, inboundValues);
        return;
    }

    if (matcher.TryMatchOutboundRoute(path, method, out var outboundRoute, out var outboundValues))
    {
        if (!options.ExternalTargets.TryGetValue(outboundRoute.Target, out var target))
        {
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
            await context.Response.WriteAsync($"External target not found: {outboundRoute.Target}");
            return;
        }

        await proxyHandler.ForwardRequestAsync(context, target.Address, outboundValues, target.AuthProfile);
        return;
    }

    context.Response.StatusCode = StatusCodes.Status404NotFound;
    await context.Response.WriteAsync("Route not found");
});

app.Run();
