using System.Diagnostics.Metrics;

internal class InstrumentationSource : IDisposable
{
    public const string METER_NAME = "AlefCarlos.AspNetCoreDefaults.WebApi";
    private readonly Meter _meter;
    private readonly Counter<long> _tokenAuditDropped;

    public InstrumentationSource(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(METER_NAME);
        _tokenAuditDropped = _meter.CreateCounter<long>("authentication.token.audit.events.dropped");
    }

    public void TokenAuditDroppedInc(long quantity = 1)
    {
        _tokenAuditDropped.Add(quantity);
    }

    public void Dispose()
    {
        _meter.Dispose();
    }
}