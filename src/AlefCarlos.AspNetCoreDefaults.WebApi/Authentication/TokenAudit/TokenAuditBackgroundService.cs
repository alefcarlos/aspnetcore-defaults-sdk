using Microsoft.Extensions.Hosting;

namespace AlefCarlos.AspNetCoreDefaults.WebApi.Authentication.TokenAudit;

internal class TokenAuditBackgroundService : BackgroundService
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