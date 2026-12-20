namespace aspcoreFirstApp.Models.VM;

// TP2 - tri dynamique et pagination
public class MovieIndexViewModel
{
    public List<Movie> Movies { get; set; } = new();
    public string? SortOrder { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;

    public string IdSortParam => SortOrder == "id" ? "id_desc" : "id";
    public string NameSortParam => SortOrder == "name" ? "name_desc" : "name";
    public string GenreSortParam => SortOrder == "genre" ? "genre_desc" : "genre";
}
