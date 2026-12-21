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
        var titles = await LoadTitlesAsync(movieIds);

        // Jointure en mémoire (LINQ to Objects)
        return rentals.Select(r => new RentalHistoryItemVm
        {
            RentalId = r.Id,
            MovieId = r.MovieId,
            MovieTitle = titles.TryGetValue(r.MovieId, out var name) ? name : "(film supprimé)",
            RentedAt = r.RentedAt
        }).ToList();
    }

    // ===================== I.5 - Requêtes LINQ avancées =====================

    // 9. OrderByDescending + Take -> ORDER BY RentedAt DESC LIMIT n, puis titres en une requête
    public async Task<List<RentalHistoryItemVm>> GetLastRentalsAsync(int customerId, int n)
    {
        if (n < 1) n = 1;

        var rentals = await _rentals.Query()
            .AsNoTracking()
            .Where(r => r.CustomerId == customerId)
            .OrderByDescending(r => r.RentedAt)
            .Take(n)
            .ToListAsync();

        var titles = await LoadTitlesAsync(rentals.Select(r => r.MovieId).Distinct().ToList());

        return rentals.Select(r => new RentalHistoryItemVm
        {
            RentalId = r.Id,
            MovieId = r.MovieId,
            MovieTitle = titles.TryGetValue(r.MovieId, out var name) ? name : "(film supprimé)",
            RentedAt = r.RentedAt
        }).ToList();
    }

    // 10. GroupBy + Count + OrderByDescending + Take : le classement est calculé par MySQL
    //     (GROUP BY MovieId ORDER BY COUNT(*) DESC LIMIT top), puis les titres en une requête.
    public async Task<List<MostRentedMovieVm>> GetMostRentedMoviesAsync(int top)
    {
        if (top < 1) top = 1;

        var ranking = await _rentals.Query()
            .GroupBy(r => r.MovieId)
            .Select(g => new { MovieId = g.Key, RentalCount = g.Count() })
            .OrderByDescending(x => x.RentalCount)
            .ThenBy(x => x.MovieId)
            .Take(top)
            .ToListAsync();

        var titles = await LoadTitlesAsync(ranking.Select(x => x.MovieId).ToList());

        return ranking.Select(x => new MostRentedMovieVm
        {
            MovieId = x.MovieId,
            Title = titles.TryGetValue(x.MovieId, out var name) ? name : "(film supprimé)",
            RentalCount = x.RentalCount
        }).ToList();
    }

    // 11. Deux contextes : impossible en un seul SQL.
    //     Requête 1 (CinemaRentalDb) : identifiants des films loués (DISTINCT, une seule colonne).
    //     Requête 2 (CinemaDb) : !Contains -> WHERE Id NOT IN (...), filtré par MySQL.
    public async Task<List<MovieListItemVm>> GetNeverRentedMoviesAsync()
    {
        var rentedIds = await _rentals.Query()
            .Select(r => r.MovieId)
            .Distinct()
            .ToListAsync();

        return await _movies.Query()
            .Where(m => !rentedIds.Contains(m.Id))
            .OrderBy(m => m.Name)
            .Select(m => new MovieListItemVm
            {
                Name = m.Name,
                GenreName = m.Genre!.Name,
                IsAvailable = m.IsAvailable
            })
            .ToListAsync();
    }

    // 11 bis. Version Except : Except entre deux contextes ne peut pas être traduit en SQL,
    //         il faut charger TOUS les identifiants des deux bases puis faire la différence en mémoire.
    public async Task<List<string>> GetNeverRentedMoviesExceptAsync()
    {
        var allMovieIds = await _movies.Query().Select(m => m.Id).ToListAsync();     // tout le catalogue
        var rentedIds = await _rentals.Query().Select(r => r.MovieId).ToListAsync(); // toutes les locations

        var neverRentedIds = allMovieIds.Except(rentedIds).ToList();                 // LINQ to Objects

        return await _movies.Query()
            .Where(m => neverRentedIds.Contains(m.Id))
            .OrderBy(m => m.Name)
            .Select(m => m.Name)
            .ToListAsync();
    }

    // 12. On part des CLIENTS : un client sans location compte pour 0 dans la moyenne.
    //     Cast en double? : AverageAsync renvoie null au lieu de lever une exception si aucun client.
    public async Task<double> GetAverageRentalsPerCustomerAsync()
    {
        var average = await _customers.Query()
            .Select(c => (double?)c.Rentals.Count())
            .AverageAsync();
        return Math.Round(average ?? 0, 2);
    }

    // 12 bis. On part des LOCATIONS : les clients qui n'ont jamais loué sont ignorés
    //         -> moyenne plus élevée. (Démonstration pour le compte rendu)
    public async Task<double> GetAverageRentalsPerRentingCustomerAsync()
    {
        var counts = await _rentals.Query()
            .GroupBy(r => r.CustomerId)
            .Select(g => g.Count())
            .ToListAsync();
        return counts.Count == 0 ? 0 : Math.Round(counts.Average(), 2);
    }

    // Titres des films en UNE requête (WHERE Id IN (...)) : évite le N+1 (Q4)
    private Task<Dictionary<int, string>> LoadTitlesAsync(List<int> movieIds) =>
        _movies.Query()
               .AsNoTracking()
               .Where(m => movieIds.Contains(m.Id))
               .ToDictionaryAsync(m => m.Id, m => m.Name);

    private async Task CompensateAsync(Rental rental)
    {
        _rentals.Remove(rental);
        await _rentals.SaveChangesAsync();
    }
}
