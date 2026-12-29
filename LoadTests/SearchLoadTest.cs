using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using Shared.Models;

var baseUrl = Environment.GetEnvironmentVariable("BASE_URL") ?? "http://localhost:30080";

var queries = new[]
{
    new SearchRequest { Query = ["jensen"],                MaxResults = 10 },
    new SearchRequest { Query = ["toyota", "corolla"],    MaxResults = 10 },
    new SearchRequest { Query = ["jensen", "afd", "2024"],MaxResults = 10 },
    new SearchRequest { Query = ["xqznotinindex"],        MaxResults = 10 }, // zero-result case
};

await RunScenario("Steady load", concurrency: 10, duration: TimeSpan.FromMinutes(1));
await RunScenario("Spike",       concurrency: 50, duration: TimeSpan.FromSeconds(90));

async Task RunScenario(string name, int concurrency, TimeSpan duration)
{
    Console.WriteLine($"\n--- {name}: {concurrency} users for {duration.TotalSeconds}s ---");

    var latencies = new ConcurrentBag<long>();  // milliseconds per request
    var failures  = new ConcurrentBag<string>(); // status codes or error messages
    var cts       = new CancellationTokenSource(duration);

    // Each worker loops requests until the duration expires
    async Task Worker(int id)
    {
        using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };
        int i = id;
        while (!cts.Token.IsCancellationRequested)
        {
            var query = queries[i++ % queries.Length];
            var sw = Stopwatch.StartNew();
            try
            {
                var resp = await http.PostAsJsonAsync("/api/search", query, cts.Token);
                sw.Stop();
                latencies.Add(sw.ElapsedMilliseconds);
                if (!resp.IsSuccessStatusCode)
                    failures.Add(resp.StatusCode.ToString());
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                sw.Stop();
                latencies.Add(sw.ElapsedMilliseconds);
                failures.Add(ex.GetType().Name);
            }
        }
    }

    var workers = Enumerable.Range(0, concurrency).Select(Worker);
    await Task.WhenAll(workers);

    PrintReport(latencies, failures, duration);
}

static void PrintReport(ConcurrentBag<long> latencies, ConcurrentBag<string> failures, TimeSpan duration)
{
    if (latencies.IsEmpty) { Console.WriteLine("No requests completed."); return; }

    var sorted = latencies.OrderBy(x => x).ToArray();
    long total  = sorted.Length;
    long failed = failures.Count;
    double rps  = total / duration.TotalSeconds;

    long P(double pct) => sorted[(int)Math.Min(total - 1, Math.Floor(total * pct / 100.0))];

    Console.WriteLine($"  Requests : {total}  |  Failed: {failed}  |  RPS: {rps:F1}");
    Console.WriteLine($"  Latency  : min={sorted[0]}ms  avg={sorted.Average():F0}ms  " +
                      $"p95={P(95)}ms  p99={P(99)}ms  max={sorted[^1]}ms");

    // SLA thresholds (police records)
    bool p99ok  = P(99) < 2000;
    bool p95ok  = P(95) < 1000;
    bool failok = failed * 100.0 / total < 1.0;
    Console.WriteLine($"  SLA      : p99<2s [{(p99ok  ? "PASS" : "FAIL")}]  " +
                      $"p95<1s [{(p95ok  ? "PASS" : "FAIL")}]  " +
                      $"errors<1% [{(failok ? "PASS" : "FAIL")}]");
}
