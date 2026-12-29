using System.Diagnostics;
using RabbitMQ.Client;
using Shared.Pipeline;

Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });

var rabbitHost = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "rabbitmq";
var folder = Environment.GetEnvironmentVariable("DATA_FOLDER") ?? @"../../seData/large";

Console.WriteLine("Starting FileDiscovery...");

using var metrics = new StageMetrics(
    "indexer_discovery_duration_seconds", "Time to publish one file to RabbitMQ");

using var connection = await RabbitMqHelper.ConnectWithRetry(rabbitHost);
using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync("files.discovered", durable: true, exclusive: false, autoDelete: false);
Console.WriteLine($"Connected to RabbitMQ, scanning {folder}...");

var root = new DirectoryInfo(folder);
var extensions = new HashSet<string> { ".txt" };
int count = 0;

var options = new EnumerationOptions
{
    RecurseSubdirectories = true,
    AttributesToSkip = FileAttributes.ReparsePoint
};

foreach (var file in root.EnumerateFiles("*", options))
{
    if (!extensions.Contains(file.Extension)) continue;

    var sw = Stopwatch.StartNew();
    var message = new FileDiscoveredMessage(file.FullName, file.CreationTime.ToString());
    await RabbitMqHelper.Publish(channel, "files.discovered", message);
    metrics.Duration.Record(sw.Elapsed.TotalSeconds);
    count++;
}

Console.WriteLine($"FileDiscovery complete: {count} files published");
