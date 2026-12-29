using SearchAPI.Logic;
using Shared.Models;

namespace SearchAPI.Services;

public class SearchService : ISearchService
{
    private readonly SearchLogic _searchLogic;

    public SearchService (SearchLogic searchLogic)
    {
        _searchLogic = searchLogic;
    }

    public SearchResult Search (SearchRequest request)
    {
        return _searchLogic.Search(request.Query, request.MaxResults, request.IsCaseSensitive);
    }
}