using System;
using System.Collections.Generic;
using Shared.Models;
using SearchAPI.Data;
using SearchAPI.Metrics;

namespace SearchAPI.Logic;

public class SearchLogic
{
    IDatabase mDatabase;
    ISearchMetrics _metrics;

    public SearchLogic(IDatabase database, ISearchMetrics metrics)
    {
        mDatabase = database;
        _metrics = metrics;
    }

    /* Perform search of documents containing words from query. The result will
     * contain details about amost maxAmount of documents.
     */
    public SearchResult Search(String[] query, int maxAmount, bool isCaseSensitive)
    {
        List<string> ignored;

        DateTime start = DateTime.Now;
        var wordIds = new List<int>();

        wordIds = mDatabase.GetWordIds(query, out ignored, isCaseSensitive);

        if (wordIds.Count == 0) // no words present in index
        {
            // Record as zero-result — none of the query terms exist in the index
            _metrics.Record(DateTime.Now - start, query.Length, isZeroResult: true);
            return new SearchResult
            {
                Query = query,
                NoOfHits = 0,
                DocumentHits = new List<DocumentHit>(),
                Ignored = ignored,
                TimeUsed = DateTime.Now - start
            };
        }

        // perform the search - get all docIds
        // Timed separately so we can distinguish DB slowness from API slowness
        var dbStart = DateTime.Now;
        var docIds = mDatabase.GetDocuments(wordIds);
        _metrics.RecordDbQuery(DateTime.Now - dbStart);

        // get ids for the first maxAmount             
        var top = new List<int>();
        foreach (var p in docIds.GetRange(0, Math.Min(maxAmount, docIds.Count)))
            top.Add(p.docId);

        // compose the result.
        // all the documentHit
        List<DocumentHit> docresult = new List<DocumentHit>();
        int idx = 0;
        foreach (var docId in top)
        {
            BEDocument doc = mDatabase.GetDocDetails(docId);
            if (doc is null) { idx++; continue; }
            var missing = mDatabase.WordsFromIds(mDatabase.GetMissing(doc.mId, wordIds));
            missing.AddRange(ignored);
            var docHit = new DocumentHit { Document = doc, NoOfHits = docIds[idx++].hits, Missing = missing };
            docresult.Add(docHit);
        }

        var elapsed = DateTime.Now - start;
        _metrics.Record(elapsed, query.Length, isZeroResult: docIds.Count == 0);

        return new SearchResult
        {
            Query = query,
            NoOfHits = docIds.Count,
            DocumentHits = docresult,
            Ignored = ignored,
            TimeUsed = elapsed
        };
    }
}
