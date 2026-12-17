using System.Diagnostics;
using AlefCarlos.AspNetCoreDefaults.WebApi.Authentication.TokenAudit;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AmbientMetadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AlefCarlos.AspNetCoreDefaults.WebApi.Authentication;

internal class ConfigureJwtBearerOptionsDefaults : IPostConfigureOptions<JwtBearerOptions>
{
    private readonly ApplicationMetadata _applicationMetadata;

    public ConfigureJwtBearerOptionsDefaults(IOptions<ApplicationMetadata> applicationMetadata)
    {
        _applicationMetadata = applicationMetadata.Value;
    }

    public void PostConfigure(string? name, JwtBearerOptions options)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        options.RefreshInterval = TimeSpan.FromHours(12);
        options.Events ??= new JwtBearerEvents();
        options.Events.OnTokenValidated = CreateTokenValidatedCallback(options.Events.OnTokenValidated);

        options.TokenValidationParameters.ValidAudience = _applicationMetadata.ApplicationName;
    }

    private Func<TokenValidatedContext, Task> CreateTokenValidatedCallback(Func<TokenValidatedContext, Task> inner)
    {
        async Task CallbackAsync(TokenValidatedContext context)
        {
            await inner(context);

            AuditToken(context);
        }

        return CallbackAsync;
    }

    private static void AuditToken(TokenValidatedContext context)
    {
        if (context.Result is { Succeeded: false })
        {
            return;
        }

        var channel = context.HttpContext.RequestServices.GetRequiredService<ITokenAuditWriter>();

        var iss = context.SecurityToken.Issuer;
        var azp = context.Principal!.FindFirst("azp")?.Value ?? "unknown";

        Activity.Current?.SetTag("authentication.token.validated.iss", iss);
        Activity.Current?.SetTag("authentication.token.validated.azp", azp);

        channel.TryWrite(CreateAuditEvent("authentication.token.validated", iss, azp, context.HttpContext));
        return;
    }

    static TokenAuditEvent CreateAuditEvent(string eventName, string issuer, string azp, HttpContext httpContext)
    {
        var method = SanitizeLogValue(httpContext.Request.Method);
        var path = SanitizeLogValue(httpContext.Request.Path.Value ?? "/");

        return new TokenAuditEvent(eventName, DateTime.UtcNow, issuer, azp, method, path);
    }

    static string SanitizeLogValue(string value) => value.Replace("\r", string.Empty).Replace("\n", string.Empty);
}
