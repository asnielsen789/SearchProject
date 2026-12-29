using System.ComponentModel.Design;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.Mvc;
using SearchAPI.Services;
using Shared.Models;

namespace SearchAPI.Controllers;

[ApiController]
[Route("api/search")]
public class SearchController : ControllerBase
{
    private readonly ISearchService _searchService;

    public SearchController(ISearchService searchService)
    {
        _searchService = searchService;
    }

    [HttpPost]
    public ActionResult<SearchResult> Search([FromBody] SearchRequest request)
    {        
        var result = _searchService.Search(request);

        return Ok(result);
    }
}