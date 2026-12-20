using aspcoreFirstApp.Models;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Services;

public record RentalResult(bool Success, string? Error = null);

public class RentalService
{
    private readonly ApplicationDbContext _catalog;
    private readonly RentalDbContext _rental;

    public RentalService(ApplicationDbContext catalog, RentalDbContext rental)
    {
        _catalog = catalog;
        _rental = rental;
    }

    public async Task<RentalResult> RentAsync(int movieId, int customerId)
    {
        var movie = await _catalog.Movies.FindAsync(movieId);
        if (movie is null)
            return new RentalResult(false, "Film introuvable.");
        if (!movie.IsAvailable)
            return new RentalResult(false, "Ce film est déjà loué.");
        if (!await _rental.Customers.AnyAsync(c => c.Id == customerId))
            return new RentalResult(false, "Client introuvable.");

        var rental = new Rental
        {
            MovieId = movieId,
            CustomerId = customerId,
            RentedAt = DateTime.UtcNow
        };

        _rental.Rentals.Add(rental);
        await _rental.SaveChangesAsync();

        movie.IsAvailable = false;

        try
        {
            await _catalog.SaveChangesAsync();
            return new RentalResult(true);
        }
        catch (DbUpdateConcurrencyException)
        {
            await CompensateAsync(rental);
            return new RentalResult(false,
                "Le film a été modifié pendant la location. Veuillez réessayer.");
        }
        catch (DbUpdateException)
        {
            await CompensateAsync(rental);
            return new RentalResult(false,
                "Impossible de mettre à jour le catalogue. La location a été annulée.");
        }
    }

    private async Task CompensateAsync(Rental rental)
    {
        _rental.Rentals.Remove(rental);
        await _rental.SaveChangesAsync();
    }
}
