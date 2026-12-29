using Shared;
using Shared.Models;
using Npgsql;
using SearchAPI.Metrics;

namespace SearchAPI.Data;

public class DatabasePostgres : IDatabase
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly ISearchMetrics _metrics;

    public DatabasePostgres(IConfiguration config, ISearchMetrics metrics)
    {
        var connStr = config.GetConnectionString("Postgres") ?? Paths.POSTGRES_DATABASE;
        _dataSource = NpgsqlDataSource.Create(connStr);
        _metrics = metrics;
    }

    private string AsString(List<int> x) => $"({string.Join(',', x)})";

    public List<(int docId, int hits)> GetDocuments(List<int> wordIds)
    {
        var res = new List<(int docId, int hits)>();

        var sql = $@"SELECT
                    docId,
                    COUNT(wordId) as count
                FROM Occ where wordId in {AsString(wordIds)}
                GROUP BY docId
                ORDER BY count DESC;";

        using var conn = _dataSource.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            res.Add((reader.GetInt32(0), reader.GetInt32(1)));

        return res;
    }

    public BEDocument? GetDocDetails(int docId)
    {
        using var conn = _dataSource.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT * FROM document where id = {docId}";

        using var reader = cmd.ExecuteReader();
        if (reader.Read())
            return new BEDocument
            {
                mId = reader.GetInt32(0),
                mUrl = reader.GetString(1),
                mIdxTime = reader.GetString(2),
                mCreationTime = reader.GetString(3)
            };

        return null;
    }

    public List<int> GetMissing(int docId, List<int> wordIds)
    {
        var sql = "SELECT wordId FROM Occ where "
                + "wordId in " + AsString(wordIds) + " AND docId = " + docId
                + " ORDER BY wordId;";

        using var conn = _dataSource.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;

        List<int> present = [];
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            present.Add(reader.GetInt32(0));

        var result = new List<int>(wordIds);
        foreach (var w in present)
            result.Remove(w);

        return result;
    }

    public List<string> WordsFromIds(List<int> wordIds)
    {
        if (wordIds.Count == 0)
            return [];

        using var conn = _dataSource.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM Word where id in " + AsString(wordIds);

        List<string> result = [];
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            result.Add(reader.GetString(0));

        return result;
    }

    private (Dictionary<string, int> matchedWords, List<string> ignoredPatterns) GetWords(string[] query, bool isCaseSensitive)
    {
        var matched = new Dictionary<string, int>();
        List<string> ignored = [];

        using var conn = _dataSource.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @$"
            WITH q AS (SELECT unnest(@words) AS pattern),
            m AS (SELECT
                    q.pattern,
                    w.id,
                    w.name
                FROM q
                LEFT JOIN word w ON w.name {(isCaseSensitive ? "LIKE" : "ILIKE")} q.pattern)
            SELECT pattern, id, name FROM m ORDER BY pattern, name;";

        cmd.Parameters.AddWithValue("@words", query);

        var patternHadMatch = query.ToDictionary(p => p, _ => false);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var pattern = reader.GetString(0);
            if (reader.IsDBNull(1)) continue;
            patternHadMatch[pattern] = true;
            matched.TryAdd(reader.GetString(2), reader.GetInt32(1));
        }

        foreach (var kvp in patternHadMatch)
            if (!kvp.Value)
                ignored.Add(kvp.Key);

        return (matched, ignored);
    }

    public List<int> GetWordIds(string[] query, out List<string> outIgnored, bool isCaseSensitive)
    {
        var (matchedWords, ignored) = GetWords(query, isCaseSensitive);
        outIgnored = ignored;
        return matchedWords.Values.Distinct().ToList();
    }
}
