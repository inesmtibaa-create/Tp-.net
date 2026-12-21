namespace aspcoreFirstApp.ViewModels;

// Requête 10 : film le plus loué (titre depuis CinemaDb, nombre depuis CinemaRentalDb)
public class MostRentedMovieVm
{
    public int MovieId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int RentalCount { get; set; }
}
