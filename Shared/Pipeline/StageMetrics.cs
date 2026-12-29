using System.Diagnostics.Metrics;
using OpenTelemetry;
using OpenTelemetry.Metrics;

namespace Shared.Pipeline;

public class StageMetrics : IDisposable
{
    private readonly Meter _meter;
    private readonly MeterProvider _provider;

    public Histogram<double> Duration { get; }

    public StageMetrics(string metricName, string description, int port = 9464)
    {
        _meter = new Meter("Indexer");
        Duration = _meter.CreateHistogram<double>(metricName, "s", description);

        _provider = Sdk.CreateMeterProviderBuilder()
            .AddMeter("Indexer")
            .AddPrometheusHttpListener(o => o.UriPrefixes = [$"http://*:{port}/"])
            .Build()!;

        Console.WriteLine($"Metrics available at http://localhost:{port}/metrics");
    }

    public void Dispose()
    {
        _provider.Dispose();
        _meter.Dispose();
    }
}
