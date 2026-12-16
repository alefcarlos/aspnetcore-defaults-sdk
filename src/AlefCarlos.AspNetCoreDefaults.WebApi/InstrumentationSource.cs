using System.Diagnostics.Metrics;

internal class InstrumentationSource : IDisposable
{
    public const string METER_NAME = "AlefCarlos.AspNetCoreDefaults.WebApi";
    private readonly Meter _meter;
    public Counter<long> TokenAuditDropped { get; }

    public InstrumentationSource(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(METER_NAME);
        TokenAuditDropped = _meter.CreateCounter<long>("authentication.token.audit.events.dropped");
    }

    public void Dispose()
    {
        _meter.Dispose();
    }
}