namespace aspcoreFirstApp.ViewModels;

// Requête 6 : nombre de films par genre
public class GenreCountVm
{
    public string GenreName { get; set; } = string.Empty;
    public int MovieCount { get; set; }
}
