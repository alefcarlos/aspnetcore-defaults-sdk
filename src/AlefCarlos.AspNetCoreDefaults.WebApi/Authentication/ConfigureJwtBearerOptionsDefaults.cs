using System.Diagnostics;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AmbientMetadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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

            var iss = context.SecurityToken.Issuer;
            var azp = context.Principal!.FindFirst("azp")?.Value ?? "unknown";

            Activity.Current?.SetTag("token.validated.iss", iss);
            Activity.Current?.SetTag("token.validated.azp", azp);

            var channel = context.HttpContext.RequestServices.GetRequiredService<ITokenAuditWriter>();
            channel.TryWrite(CreateAuditEvent("access.token.validated", iss, azp, context.HttpContext));
        }

        return CallbackAsync;
    }

    static TokenAuditEvent CreateAuditEvent(string eventName, string issuer, string azp, HttpContext httpContext)
    {
        var method = SanitizeLogValue(httpContext.Request.Method);
        var path = SanitizeLogValue(httpContext.Request.Path.Value ?? "/");

        return new TokenAuditEvent(eventName, DateTime.UtcNow, issuer, azp, method, path);
    }

    static string SanitizeLogValue(string value) => value.Replace("\r", string.Empty).Replace("\n", string.Empty);
}

public record TokenAuditEvent(string EventName, DateTime Timestamp, string Issuer, string Azp, string HttpMethod, string HttpPath);

public interface ITokenAuditWriter
{
    bool TryWrite(TokenAuditEvent auditEvent);
}

internal sealed class ChannelTokenAuditWriter : ITokenAuditWriter
{
    private readonly TokenAuditChannel _channel;
    private readonly InstrumentationSource _metrics;

    public ChannelTokenAuditWriter(TokenAuditChannel channel, InstrumentationSource metrics)
    {
        _channel = channel;
        _metrics = metrics;
    }

    public bool TryWrite(TokenAuditEvent auditEvent)
    {
        var written = _channel.Instance.Writer.TryWrite(auditEvent);

        if (!written)
        {
            _metrics.TokenAuditDroppedInc();
        }

        return written;
    }
}

public class TokenAuditChannel
{
    public Channel<TokenAuditEvent> Instance { get; } = Channel.CreateBounded<TokenAuditEvent>(new BoundedChannelOptions(capacity: 10_000)
    {
        SingleWriter = false,
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait
    });
}

public class TokenAuditBackgroundService : BackgroundService
{
    private readonly TokenAuditChannel _channel;

    public TokenAuditBackgroundService(TokenAuditChannel channel)
    {
        _channel = channel;
    }


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var reader = _channel.Instance.Reader;

        await foreach (var evt in reader.ReadAllAsync(stoppingToken))
        {
            Console.WriteLine($"[{evt.EventName}] ts={evt.Timestamp:o} iss={evt.Issuer} azp={evt.Azp} htm={evt.HttpMethod} htp={evt.HttpPath}");
        }
    }
}