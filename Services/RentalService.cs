using aspcoreFirstApp.Models;
using aspcoreFirstApp.Repositories;
using aspcoreFirstApp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Services;

// TP4 : le service ne référence plus aucun DbContext, uniquement des repositories.
public class RentalService : IRentalService
{
    private readonly IGenericRepository<Movie> _movies;       // CinemaDb
    private readonly IGenericRepository<Rental> _rentals;     // CinemaRentalDb
    private readonly IGenericRepository<Customer> _customers; // CinemaRentalDb

    public RentalService(IGenericRepository<Movie> movies,
        IGenericRepository<Rental> rentals, IGenericRepository<Customer> customers)
    {
        _movies = movies;
        _rentals = rentals;
        _customers = customers;
    }

    public async Task<RentalResult> RentAsync(int movieId, int customerId)
    {
        var movie = await _movies.GetByIdAsync(movieId);   // suivi par le change tracker
        if (movie is null)
            return new RentalResult(false, "Film introuvable.");
        if (!movie.IsAvailable)
            return new RentalResult(false, "Ce film est déjà loué.");
        if (!await _customers.Query().AnyAsync(c => c.Id == customerId))
            return new RentalResult(false, "Client introuvable.");

        var rental = new Rental
        {
            MovieId = movieId,
            CustomerId = customerId,
            RentedAt = DateTime.UtcNow
        };

        await _rentals.AddAsync(rental);
        await _rentals.SaveChangesAsync();          // écriture 1 : CinemaRentalDb

        movie.IsAvailable = false;

        try
        {
            await _movies.SaveChangesAsync();       // écriture 2 : CinemaDb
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

    // Q4 : stratégie en deux requêtes, sans N+1.
    public async Task<List<RentalHistoryItemVm>> GetRentalHistoryAsync(int customerId)
    {
        // Requête 1 (CinemaRentalDb) : les locations du client
        var rentals = await _rentals.Query()
            .AsNoTracking()
            .Where(r => r.CustomerId == customerId)
            .OrderByDescending(r => r.RentedAt)
            .ToListAsync();

        // Les identifiants de films concernés, sans doublon
        var movieIds = rentals.Select(r => r.MovieId).Distinct().ToList();

        // Requête 2 (CinemaDb) : tous les titres en UNE requête -> WHERE Id IN (...)
        var titles = await _movies.Query()
            .AsNoTracking()
            .Where(m => movieIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name);

        // Jointure en mémoire (LINQ to Objects)
        return rentals.Select(r => new RentalHistoryItemVm
        {
            RentalId = r.Id,
            MovieId = r.MovieId,
            MovieTitle = titles.TryGetValue(r.MovieId, out var name) ? name : "(film supprimé)",
            RentedAt = r.RentedAt
        }).ToList();
    }

    private async Task CompensateAsync(Rental rental)
    {
        _rentals.Remove(rental);
        await _rentals.SaveChangesAsync();
    }
}
