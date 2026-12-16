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

            var azp = context.Principal?.FindFirst("azp")?.Value ?? "unknown";

            var channel = context.HttpContext.RequestServices.GetRequiredService<TokenAuditChannel>();
            channel.Instance.Writer.TryWrite(CreateAuditEvent("access.token.validated", azp, context.HttpContext));
        }

        return CallbackAsync;
    }

    static TokenAuditEvent CreateAuditEvent(string eventName, string azp, HttpContext httpContext)
    {
        var method = SanitizeLogValue(httpContext.Request.Method);
        var path = SanitizeLogValue(httpContext.Request.Path.Value ?? "/");

        return new TokenAuditEvent(eventName, DateTimeOffset.Now, azp, method, path);
    }

    static string SanitizeLogValue(string value) => value.Replace("\r", string.Empty).Replace("\n", string.Empty);
}

public record TokenAuditEvent(string EventName, DateTimeOffset Timestamp, string Azp, string HttpMethod, string HttpPath);

public class TokenAuditChannel
{
    public Channel<TokenAuditEvent> Instance { get; } = Channel.CreateBounded<TokenAuditEvent>(new BoundedChannelOptions(capacity: 10_000)
    {
        SingleWriter = false,
        SingleReader = true,
        FullMode = BoundedChannelFullMode.DropOldest
    });
}

public class TokenAuditReaderService : BackgroundService
{
    private readonly TokenAuditChannel _channel;

    public TokenAuditReaderService(TokenAuditChannel channel)
    {
        _channel = channel;
    }


    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var reader = _channel.Instance.Reader;

        await foreach (var evt in reader.ReadAllAsync(stoppingToken))
        {
            Console.WriteLine($"[{evt.EventName}] ts={evt.Timestamp:u} azp={evt.Azp} htm={evt.HttpMethod} htp={evt.HttpPath}");
        }
    }
}