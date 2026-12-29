using SearchAPI.Data;
using SearchAPI.Services;
using SearchAPI.Logic;
using SearchAPI.Metrics;
using OpenTelemetry.Metrics;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<IDatabase, DatabasePostgres>();
builder.Services.AddScoped<SearchLogic>();
builder.Services.AddScoped<ISearchService, SearchService>();
// Singleton so the same meter instance (and its instrument state) is shared
// across all requests rather than recreated per scope
builder.Services.AddSingleton<ISearchMetrics, SearchMetrics>();

// Wire up OpenTelemetry metrics pipeline:
// AddMeter tells OTel which named meter to listen to (matches SearchMetrics)
// AddPrometheusExporter exposes collected metrics at /metrics for Prometheus to scrape
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter("SearchAPI")
        .AddPrometheusExporter());

builder.Services.AddCors(options =>
{
    options.AddPolicy("SearchAppPolicy", policy =>
    {
        policy
            //.WithOrigins("https://localhost:5213") // <-- your Blazor WASM URL
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

app.UseHttpsRedirection();

app.UseCors("SearchAppPolicy");

app.Use((ctx, next) =>
{
    ctx.Response.OnStarting(() =>
    {
        ctx.Response.Headers["X-Instance"] = Environment.MachineName;
        return Task.CompletedTask;
    });

    return next();
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Exposes /metrics endpoint — this is what Prometheus scrapes on its interval
app.MapPrometheusScrapingEndpoint();
app.MapControllers();

app.Run();