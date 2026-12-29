using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace Shared.Pipeline;

public static class RabbitMqHelper
{
    public static async Task<IConnection> ConnectWithRetry(string hostname, int maxRetries = 10)
    {
        var factory = new ConnectionFactory { HostName = hostname };
        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                return await factory.CreateConnectionAsync();
            }
            catch
            {
                Console.WriteLine($"RabbitMQ not ready, retrying ({i + 1}/{maxRetries})...");
                await Task.Delay(3000);
            }
        }
        throw new Exception($"Could not connect to RabbitMQ at {hostname} after {maxRetries} retries");
    }

    public static async Task Publish<T>(IChannel channel, string queue, T message)
    {
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        await channel.BasicPublishAsync("", queue, body);
    }

    public static T Deserialize<T>(byte[] body)
    {
        return JsonSerializer.Deserialize<T>(Encoding.UTF8.GetString(body))!;
    }
}
