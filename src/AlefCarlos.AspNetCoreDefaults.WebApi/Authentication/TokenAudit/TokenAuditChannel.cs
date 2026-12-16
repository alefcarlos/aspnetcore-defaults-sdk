using System.Threading.Channels;

namespace AlefCarlos.AspNetCoreDefaults.WebApi.Authentication.TokenAudit;

internal class TokenAuditChannel
{
    public Channel<TokenAuditEvent> Instance { get; } = Channel.CreateBounded<TokenAuditEvent>(new BoundedChannelOptions(capacity: 10_000)
    {
        SingleWriter = false,
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait
    });
}
