namespace AlefCarlos.AspNetCoreDefaults.WebApi.Authentication.TokenAudit;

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
            _metrics.TokenAuditDropped.Add(1);
        }

        return written;
    }
}
