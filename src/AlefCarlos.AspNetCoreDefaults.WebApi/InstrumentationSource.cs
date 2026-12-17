using System.Diagnostics.Metrics;

internal class InstrumentationSource : IDisposable
{
    public const string MeterName = "AlefCarlos.AspNetCoreDefaults.WebApi";
    private readonly Meter _meter;
    public Counter<long> TokenAuditDropped { get; }

    public InstrumentationSource(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(MeterName);
        TokenAuditDropped = _meter.CreateCounter<long>("authentication.token.audit.events.dropped");
    }

    public void Dispose()
    {
        _meter.Dispose();
    }
}