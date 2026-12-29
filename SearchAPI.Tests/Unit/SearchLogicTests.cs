using Moq;
using SearchAPI.Data;
using SearchAPI.Logic;
using SearchAPI.Metrics;
using Shared.Models;
using Xunit;

namespace SearchAPI.Tests.Unit;

public class SearchLogicTests
{
    private readonly Mock<IDatabase> _db = new();
    private readonly Mock<ISearchMetrics> _metrics = new();

    private SearchLogic CreateSut() => new(_db.Object, _metrics.Object);

    [Fact]
    public void Search_ReturnsDocuments_WhenWordsFoundInIndex()
    {
        var query = new[] { "jensen" };
        var ignored = new List<string>();
        _db.Setup(d => d.GetWordIds(query, out ignored, false))
           .Returns(new List<int> { 1 });
        _db.Setup(d => d.GetDocuments(new List<int> { 1 }))
           .Returns(new List<(int docId, int hits)> { (42, 1) });
        _db.Setup(d => d.GetDocDetails(42))
           .Returns(new BEDocument { mId = 42, mUrl = "/records/case1.txt" });
        _db.Setup(d => d.GetMissing(42, It.IsAny<List<int>>()))
           .Returns(new List<int>());
        _db.Setup(d => d.WordsFromIds(It.IsAny<List<int>>()))
           .Returns(new List<string>());

        var result = CreateSut().Search(query, 10, false);

        Assert.Equal(1, result.NoOfHits);
        Assert.Single(result.DocumentHits);
        Assert.Equal("/records/case1.txt", result.DocumentHits[0].Document.mUrl);
    }

    [Fact]
    public void Search_ReturnsEmpty_WhenNoWordsInIndex()
    {
        var query = new[] { "unknownword" };
        var ignored = new List<string> { "unknownword" };
        _db.Setup(d => d.GetWordIds(query, out ignored, false))
           .Returns(new List<int>());

        var result = CreateSut().Search(query, 10, false);

        Assert.Equal(0, result.NoOfHits);
        Assert.Empty(result.DocumentHits);
    }

    [Fact]
    public void Search_RecordsZeroResult_WhenNoWordsInIndex()
    {
        var query = new[] { "unknownword" };
        var ignored = new List<string>();
        _db.Setup(d => d.GetWordIds(query, out ignored, false))
           .Returns(new List<int>());

        CreateSut().Search(query, 10, false);

        // Verify metrics recorded a zero-result with the correct query term count
        _metrics.Verify(m => m.Record(
            It.IsAny<TimeSpan>(),
            1,
            true), Times.Once);
    }

    [Fact]
    public void Search_RecordsNonZeroResult_WhenDocumentsFound()
    {
        var query = new[] { "jensen" };
        var ignored = new List<string>();
        _db.Setup(d => d.GetWordIds(query, out ignored, false))
           .Returns(new List<int> { 1 });
        _db.Setup(d => d.GetDocuments(It.IsAny<List<int>>()))
           .Returns(new List<(int, int)> { (1, 1) });
        _db.Setup(d => d.GetDocDetails(It.IsAny<int>()))
           .Returns(new BEDocument { mId = 1, mUrl = "/records/case1.txt" });
        _db.Setup(d => d.GetMissing(It.IsAny<int>(), It.IsAny<List<int>>()))
           .Returns(new List<int>());
        _db.Setup(d => d.WordsFromIds(It.IsAny<List<int>>()))
           .Returns(new List<string>());

        CreateSut().Search(query, 10, false);

        _metrics.Verify(m => m.Record(
            It.IsAny<TimeSpan>(),
            1,
            false), Times.Once);
    }

    [Fact]
    public void Search_CapsResults_AtMaxAmount()
    {
        var query = new[] { "jensen" };
        var ignored = new List<string>();
        _db.Setup(d => d.GetWordIds(query, out ignored, false))
           .Returns(new List<int> { 1 });
        // 5 documents found, but maxAmount is 2
        _db.Setup(d => d.GetDocuments(It.IsAny<List<int>>()))
           .Returns(Enumerable.Range(1, 5).Select(i => (i, 1)).ToList());
        _db.Setup(d => d.GetDocDetails(It.IsAny<int>()))
           .Returns<int>(id => new BEDocument { mId = id, mUrl = $"/records/{id}.txt" });
        _db.Setup(d => d.GetMissing(It.IsAny<int>(), It.IsAny<List<int>>()))
           .Returns(new List<int>());
        _db.Setup(d => d.WordsFromIds(It.IsAny<List<int>>()))
           .Returns(new List<string>());

        var result = CreateSut().Search(query, maxAmount: 2, isCaseSensitive: false);

        Assert.Equal(2, result.DocumentHits.Count);
        Assert.Equal(5, result.NoOfHits); // total hits unaffected by cap
    }

    [Fact]
    public void Search_RecordsDbQueryLatency()
    {
        var query = new[] { "jensen" };
        var ignored = new List<string>();
        _db.Setup(d => d.GetWordIds(query, out ignored, false))
           .Returns(new List<int> { 1 });
        _db.Setup(d => d.GetDocuments(It.IsAny<List<int>>()))
           .Returns(new List<(int, int)> { (1, 1) });
        _db.Setup(d => d.GetDocDetails(It.IsAny<int>()))
           .Returns(new BEDocument { mId = 1, mUrl = "/records/case1.txt" });
        _db.Setup(d => d.GetMissing(It.IsAny<int>(), It.IsAny<List<int>>()))
           .Returns(new List<int>());
        _db.Setup(d => d.WordsFromIds(It.IsAny<List<int>>()))
           .Returns(new List<string>());

        CreateSut().Search(query, 10, false);

        _metrics.Verify(m => m.RecordDbQuery(It.IsAny<TimeSpan>()), Times.Once);
    }
}
