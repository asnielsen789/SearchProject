using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace SearchAPI.Metrics;

public class SearchMetrics : ISearchMetrics
{
    private readonly Histogram<double> _searchDuration;
    private readonly Counter<int> _zeroResults;
    private readonly Histogram<double> _dbQueryDuration;

    public SearchMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create("SearchAPI");

        _searchDuration = meter.CreateHistogram<double>(
            "search_duration_seconds", "s", "Duration of a search request");

        _zeroResults = meter.CreateCounter<int>(
            "search_zero_results_total", description: "Number of searches that returned no documents");

        _dbQueryDuration = meter.CreateHistogram<double>(
            "search_db_query_seconds", "s", "Duration of the GetDocuments database query");
    }

    public void Record(TimeSpan duration, int queryTerms, bool isZeroResult)
    {
        var tags = new TagList { { "query_terms", queryTerms } };
        _searchDuration.Record(duration.TotalSeconds, tags);

        if (isZeroResult)
            _zeroResults.Add(1, tags);
    }

    public void RecordDbQuery(TimeSpan duration)
    {
        _dbQueryDuration.Record(duration.TotalSeconds);
    }
}
