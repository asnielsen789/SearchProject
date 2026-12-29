using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Shared.Models;

namespace SearchApp.Services;

public sealed class SearchApiClient
{
    private readonly HttpClient _http;
    private readonly string _searchPath;

    public SearchApiClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        _searchPath = config["Api:SearchPath"] ?? "/api/search";
    }

    public async Task<SearchResult?> SearchAsync(SearchRequest request, CancellationToken ct = default)
    {
        // Assumes backend: POST {BaseUrl}{SearchPath} with body SearchRequest -> returns SearchResult
        var response = await _http.PostAsJsonAsync(_searchPath, request, ct);
        response.EnsureSuccessStatusCode();
        
        return await response.Content.ReadFromJsonAsync<SearchResult>(cancellationToken: ct);
    }
}