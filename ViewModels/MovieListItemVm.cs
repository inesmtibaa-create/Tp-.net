namespace aspcoreFirstApp.ViewModels;

// Requête 5 : ce que la vue a besoin d'afficher, sans exposer l'entité Movie
public class MovieListItemVm
{
    public string Name { get; set; } = string.Empty;
    public string GenreName { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
}
