namespace Shared.Models;

public class SearchRequest
{
    public string[] Query { get; set; } = [];
    public int MaxResults { get; set; } = 20;
    public bool IsCaseSensitive { get; set; }
}