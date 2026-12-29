using System.Diagnostics;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared.Pipeline;

Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });

var rabbitHost = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "rabbitmq";

Console.WriteLine("Starting TextExtraction...");

using var metrics = new StageMetrics(
    "indexer_extraction_duration_seconds", "Time to extract words from one file");

using var connection = await RabbitMqHelper.ConnectWithRetry(rabbitHost);
using var channel = await connection.CreateChannelAsync();

await channel.QueueDeclareAsync("files.discovered", durable: true, exclusive: false, autoDelete: false);
await channel.QueueDeclareAsync("files.extracted", durable: true, exclusive: false, autoDelete: false);

await channel.BasicQosAsync(0, 10, false);

char[] separators = " \\\n\t\"$'!,?;.:-_**+=)([]{}<>/@&%€#".ToCharArray();

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var msg = RabbitMqHelper.Deserialize<FileDiscoveredMessage>(ea.Body.ToArray());

    try
    {
        var sw = Stopwatch.StartNew();
        var words = ExtractWords(msg.FilePath);
        var result = new FileExtractedMessage(msg.FilePath, msg.CreationTime, words);
        await RabbitMqHelper.Publish(channel, "files.extracted", result);
        metrics.Duration.Record(sw.Elapsed.TotalSeconds);
        await channel.BasicAckAsync(ea.DeliveryTag, false);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error processing {msg.FilePath}: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, false, true);
    }
};

await channel.BasicConsumeAsync("files.discovered", autoAck: false, consumer);

Console.WriteLine("TextExtraction running, waiting for messages...");
await Task.Delay(Timeout.Infinite);

string[] ExtractWords(string filePath)
{
    var words = new HashSet<string>();
    foreach (var line in File.ReadLines(filePath))
    {
        foreach (var word in line.Split(separators, StringSplitOptions.RemoveEmptyEntries))
        {
            words.Add(word);
        }
    }
    return words.ToArray();
}
