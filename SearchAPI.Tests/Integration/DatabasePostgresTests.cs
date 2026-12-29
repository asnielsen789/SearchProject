using Microsoft.Extensions.Configuration;
using Moq;
using Npgsql;
using SearchAPI.Data;
using SearchAPI.Metrics;
using Shared.Models;
using Testcontainers.PostgreSql;
using Xunit;

namespace SearchAPI.Tests.Integration;

// IAsyncLifetime spins up a real Postgres container before the tests
// and tears it down after — no manual setup required
public class DatabasePostgresTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithDatabase("searchtest")
        .WithUsername("postgres")
        .WithPassword("testpassword")
        .Build();

    private IDatabase _db = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Seed the schema and test data before any test runs
        await using var conn = new NpgsqlConnection(_postgres.GetConnectionString());
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            CREATE TABLE document(id INTEGER PRIMARY KEY, url TEXT, idxTime TEXT, creationTime TEXT);
            CREATE TABLE word(id INTEGER PRIMARY KEY, name TEXT);
            CREATE TABLE Occ(wordId INTEGER, docId INTEGER,
                FOREIGN KEY (wordId) REFERENCES word(id),
                FOREIGN KEY (docId) REFERENCES document(id));
            CREATE INDEX word_index ON Occ (wordId);

            INSERT INTO document VALUES (1, '/records/case001.txt', '2026-01-01', '2025-06-01');
            INSERT INTO document VALUES (2, '/records/case002.txt', '2026-01-01', '2025-06-01');
            INSERT INTO word VALUES (1, 'jensen');
            INSERT INTO word VALUES (2, 'toyota');
            INSERT INTO Occ VALUES (1, 1);  -- 'jensen' in case001
            INSERT INTO Occ VALUES (2, 1);  -- 'toyota' in case001
            INSERT INTO Occ VALUES (1, 2);  -- 'jensen' in case002
        ";
        await cmd.ExecuteNonQueryAsync();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = _postgres.GetConnectionString()
            })
            .Build();

        var metrics = new Mock<ISearchMetrics>();

        _db = new DatabasePostgres(config, metrics.Object);
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public void GetWordIds_ReturnsMatchingIds_ForKnownWord()
    {
        var ids = _db.GetWordIds(["jensen"], out _, false);

        Assert.Single(ids);
        Assert.Equal(1, ids[0]);
    }

    [Fact]
    public void GetWordIds_ReportsIgnored_ForUnknownWord()
    {
        _db.GetWordIds(["unknownword"], out var ignored, false);

        Assert.Contains("unknownword", ignored);
    }

    [Fact]
    public void GetDocuments_ReturnsDocs_SortedByHitCount()
    {
        // 'jensen' appears in both docs — case001 also has 'toyota' so it ranks higher
        // when searching for both terms
        var wordIds = new List<int> { 1, 2 };
        var results = _db.GetDocuments(wordIds);

        Assert.Equal(2, results.Count);
        Assert.Equal(1, results[0].docId);   // case001 has 2 hits
        Assert.Equal(2, results[0].hits);
        Assert.Equal(2, results[1].docId);   // case002 has 1 hit
        Assert.Equal(1, results[1].hits);
    }

    [Fact]
    public void GetDocuments_ReturnsEmpty_WhenNoMatch()
    {
        var results = _db.GetDocuments(new List<int> { 999 });

        Assert.Empty(results);
    }

    [Fact]
    public void GetMissing_ReturnsWordIds_NotPresentInDocument()
    {
        // case002 has 'jensen' (id=1) but not 'toyota' (id=2)
        var missing = _db.GetMissing(docId: 2, wordIds: new List<int> { 1, 2 });

        Assert.Single(missing);
        Assert.Equal(2, missing[0]);
    }

    [Fact]
    public void GetDocDetails_ReturnsCorrectDocument()
    {
        var doc = _db.GetDocDetails(1);

        Assert.NotNull(doc);
        Assert.Equal("/records/case001.txt", doc.mUrl);
    }

    [Fact]
    public void GetWordIds_IsCaseInsensitive_WhenFlagSet()
    {
        var ids = _db.GetWordIds(["JENSEN"], out _, isCaseSensitive: false);

        Assert.Single(ids);
    }

    [Fact]
    public void GetWordIds_IsCaseSensitive_WhenFlagSet()
    {
        var ids = _db.GetWordIds(["JENSEN"], out _, isCaseSensitive: true);

        Assert.Empty(ids); // 'JENSEN' != 'jensen' with case sensitivity on
    }
}
