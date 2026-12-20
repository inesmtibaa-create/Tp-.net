namespace aspcoreFirstApp.Models;

// Géré par RentalDbContext (base CinemaRentalDb).
// MovieId pointe vers un film de la base CinemaDb : il ne peut PAS y avoir
// de vraie clé étrangère entre deux bases différentes.
public class Rental
{
    public int Id { get; set; }
    public int MovieId { get; set; }
    public int CustomerId { get; set; }
    public DateTime RentedAt { get; set; } = DateTime.UtcNow;

    public Customer? Customer { get; set; }
}
