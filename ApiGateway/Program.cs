using Shared.Models;
using StackExchange.Redis;
using System.Diagnostics.Metrics;
using System.Security.Cryptography;
using OpenTelemetry.Metrics;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowWebApp", policy =>
    {
        policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddHttpClient();

var redisConn = builder.Configuration["Redis:ConnectionString"] ?? "redis:6379";
builder.Services.AddSingleton<IConnectionMultiplexer>(
    ConnectionMultiplexer.Connect(redisConn));

builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter("ApiGateway")
        .AddPrometheusExporter());

var app = builder.Build();

var meter = new Meter("ApiGateway");
var cacheHits   = meter.CreateCounter<int>("lb_cache_hits_total",   description: "Search results served from Redis");
var cacheMisses = meter.CreateCounter<int>("lb_cache_misses_total", description: "Search requests forwarded to backend");

app.UseCors("AllowWebApp");
app.MapPrometheusScrapingEndpoint();

var backends = builder.Configuration.GetSection("Backends").Get<string[]>() ?? [];
if (backends.Length == 0) throw new Exception("No Backends configured.");

app.MapPost("/api/search", async (HttpContext ctx, IHttpClientFactory f, IConnectionMultiplexer redis) =>
{
    using var ms = new MemoryStream();
    await ctx.Request.Body.CopyToAsync(ms);
    var bodyBytes = ms.ToArray();
    var contentType = ctx.Request.ContentType ?? "application/json";

    var cache = redis.GetDatabase();
    var cacheKey = $"search:{Convert.ToHexString(SHA256.HashData(bodyBytes))}";
    var cached = await cache.StringGetAsync(cacheKey);
    if (cached.HasValue)
    {
        cacheHits.Add(1);
        ctx.Response.Headers["X-Cache"] = "HIT";
        return Results.Ok(System.Text.Json.JsonSerializer.Deserialize<SearchResult>((string)cached!));
    }
    cacheMisses.Add(1);
    ctx.Response.Headers["X-Cache"] = "MISS";

    var client = f.CreateClient();
    var url = $"{backends[0].TrimEnd('/')}/api/search";
    using var req = new HttpRequestMessage(HttpMethod.Post, url)
    {
        Content = new ByteArrayContent(bodyBytes)
    };
    req.Content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse(contentType);

    var res = await client.SendAsync(req, ctx.RequestAborted);
    res.EnsureSuccessStatusCode();
    var result = await res.Content.ReadFromJsonAsync<SearchResult>(cancellationToken: ctx.RequestAborted);

    if (result is not null)
    {
        await cache.StringSetAsync(
            cacheKey,
            System.Text.Json.JsonSerializer.Serialize(result),
            TimeSpan.FromHours(1));
    }

    return Results.Ok(result);
});

app.Run();
