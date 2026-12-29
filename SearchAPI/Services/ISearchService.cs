using Shared.Models;

namespace SearchAPI.Services;

public interface ISearchService
{
    SearchResult Search(SearchRequest request);
}