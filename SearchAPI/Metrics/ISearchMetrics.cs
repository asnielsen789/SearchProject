namespace SearchAPI.Metrics;

public interface ISearchMetrics
{
    void Record(TimeSpan duration, int queryTerms, bool isZeroResult);
    void RecordDbQuery(TimeSpan duration);
}
