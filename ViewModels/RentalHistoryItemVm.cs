namespace aspcoreFirstApp.ViewModels;

// Une ligne de l'historique : titre du film (CinemaDb) + date (CinemaRentalDb)
public class RentalHistoryItemVm
{
    public int RentalId { get; set; }
    public int MovieId { get; set; }
    public int CustomerId { get; set; }
    public string MovieTitle { get; set; } = string.Empty;
    public DateTime RentedAt { get; set; }
}
