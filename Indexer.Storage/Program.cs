using System.Diagnostics;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Shared;
using Shared.Pipeline;

Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });

var rabbitHost = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "rabbitmq";
var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres") ?? Paths.POSTGRES_DATABASE;

Console.WriteLine("Starting DbStorage...");

using var metrics = new StageMetrics(
    "indexer_storage_duration_seconds", "Time to store one document in Postgres");

using var rabbitConnection = await RabbitMqHelper.ConnectWithRetry(rabbitHost);
using var channel = await rabbitConnection.CreateChannelAsync();

await channel.QueueDeclareAsync("files.extracted", durable: true, exclusive: false, autoDelete: false);

await channel.BasicQosAsync(0, 10, false);

using var db = new NpgsqlConnection(connectionString);
await db.OpenAsync();
InitSchema(db);

int docCounter = GetMaxDocId(db);

var consumer = new AsyncEventingBasicConsumer(channel);
consumer.ReceivedAsync += async (_, ea) =>
{
    var msg = RabbitMqHelper.Deserialize<FileExtractedMessage>(ea.Body.ToArray());

    try
    {
        var sw = Stopwatch.StartNew();
        docCounter++;
        StoreDocument(db, docCounter, msg);
        metrics.Duration.Record(sw.Elapsed.TotalSeconds);
        await channel.BasicAckAsync(ea.DeliveryTag, false);
        Console.WriteLine($"Stored doc {docCounter}: {Path.GetFileName(msg.FilePath)}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error storing {msg.FilePath}: {ex.Message}");
        await channel.BasicNackAsync(ea.DeliveryTag, false, true);
    }
};

await channel.BasicConsumeAsync("files.extracted", autoAck: false, consumer);

Console.WriteLine("DbStorage running, waiting for messages...");
await Task.Delay(Timeout.Infinite);

static void InitSchema(NpgsqlConnection db)
{
    using var cmd = db.CreateCommand();
    cmd.CommandText = @"
        CREATE TABLE IF NOT EXISTS document(id INTEGER PRIMARY KEY, url TEXT, idxTime TEXT, creationTime TEXT);
        CREATE TABLE IF NOT EXISTS word(id SERIAL PRIMARY KEY, name TEXT);
        CREATE UNIQUE INDEX IF NOT EXISTS word_name_idx ON word(name);
        CREATE TABLE IF NOT EXISTS occ(wordId INTEGER, docId INTEGER,
            FOREIGN KEY (wordId) REFERENCES word(id),
            FOREIGN KEY (docId) REFERENCES document(id));
        CREATE INDEX IF NOT EXISTS word_index ON occ(wordId);
    ";
    cmd.ExecuteNonQuery();
}

static int GetMaxDocId(NpgsqlConnection db)
{
    using var cmd = db.CreateCommand();
    cmd.CommandText = "SELECT COALESCE(MAX(id), 0) FROM document";
    return Convert.ToInt32(cmd.ExecuteScalar());
}

static void StoreDocument(NpgsqlConnection db, int docId, FileExtractedMessage msg)
{
    using var tx = db.BeginTransaction();

    using (var cmd = db.CreateCommand())
    {
        cmd.CommandText = "INSERT INTO document(id, url, idxTime, creationTime) VALUES(@id, @url, @idxTime, @creationTime)";
        cmd.Parameters.AddWithValue("id", docId);
        cmd.Parameters.AddWithValue("url", msg.FilePath);
        cmd.Parameters.AddWithValue("idxTime", DateTime.Now.ToString());
        cmd.Parameters.AddWithValue("creationTime", msg.CreationTime);
        cmd.ExecuteNonQuery();
    }

    using (var cmd = db.CreateCommand())
    {
        cmd.CommandText = "INSERT INTO word(name) SELECT unnest(@words) ON CONFLICT(name) DO NOTHING";
        cmd.Parameters.AddWithValue("words", msg.Words);
        cmd.ExecuteNonQuery();
    }

    List<int> wordIds;
    using (var cmd = db.CreateCommand())
    {
        cmd.CommandText = "SELECT id FROM word WHERE name = ANY(@words)";
        cmd.Parameters.AddWithValue("words", msg.Words);
        wordIds = new List<int>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            wordIds.Add(reader.GetInt32(0));
    }

    using (var cmd = db.CreateCommand())
    {
        cmd.CommandText = "INSERT INTO occ(wordId, docId) SELECT unnest(@wordIds), @docId";
        cmd.Parameters.AddWithValue("wordIds", wordIds.ToArray());
        cmd.Parameters.AddWithValue("docId", docId);
        cmd.ExecuteNonQuery();
    }

    tx.Commit();
}
