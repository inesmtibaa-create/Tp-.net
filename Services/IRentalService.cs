using aspcoreFirstApp.ViewModels;

namespace aspcoreFirstApp.Services;

public record RentalResult(bool Success, string? Error = null);

public interface IRentalService
{
    Task<RentalResult> RentAsync(int movieId, int customerId);

    // I.6 / Q4 : traverse deux contextes (Rental -> CinemaRentalDb, Movie -> CinemaDb)
    Task<List<RentalHistoryItemVm>> GetRentalHistoryAsync(int customerId);

    // ===== I.5 - Requêtes LINQ avancées (CinemaRentalDb, parfois + CinemaDb) =====

    // 9. Les n dernières locations d'un client
    Task<List<RentalHistoryItemVm>> GetLastRentalsAsync(int customerId, int n);

    // 10. Les films les plus loués (titre + nombre de locations)
    Task<List<MostRentedMovieVm>> GetMostRentedMoviesAsync(int top);

    // 11. Films du catalogue jamais loués (deux contextes) ; 11 bis : version Except en mémoire
    Task<List<MovieListItemVm>> GetNeverRentedMoviesAsync();
    Task<List<string>> GetNeverRentedMoviesExceptAsync();

    // 12. Moyenne du nombre de locations par client ; 12 bis : clients ayant loué uniquement
    Task<double> GetAverageRentalsPerCustomerAsync();
    Task<double> GetAverageRentalsPerRentingCustomerAsync();

    // ===== II.5 / Q11 - Détail d'une location =====
    // VERSION VULNÉRABLE (démonstration Q11) : aucune vérification de propriété
    Task<RentalHistoryItemVm?> GetRentalUnsafeAsync(int rentalId);
    // Version corrigée : renvoie null si la location n'existe pas OU n'appartient pas au client
    Task<RentalHistoryItemVm?> GetRentalForCustomerAsync(int rentalId, int customerId);
}
