using aspcoreFirstApp.Models;
using aspcoreFirstApp.ViewModels;

namespace aspcoreFirstApp.Services;

public interface IMovieService
{
    // I.4 - 1. Films d'un genre choisi par l'utilisateur
    Task<List<Movie>> GetMoviesByGenreAsync(Guid genreId);

    // I.4 - 2. Tous les films triés par nom puis (ThenBy) par genre
    Task<List<Movie>> GetAllSortedAsync();

    // I.4 - 3. Films par GenreId (délègue au repository)
    Task<List<Movie>> GetMoviesByGenreIdAsync(Guid genreId);

    // I.4 - 4. Films disponibles d'un genre, triés et paginés
    Task<PagedResult<Movie>> GetAvailableByGenrePagedAsync(Guid genreId, int page, int pageSize);

    // Diagnostic pour le compte rendu : SQL généré pour la requête 4 (ToQueryString)
    string GetAvailableByGenrePagedSql(Guid genreId, int page, int pageSize);

    // Version VOLONTAIREMENT mauvaise de la requête 4 : ToList() trop tôt
    Task<List<Movie>> GetAvailableByGenrePagedEarlyToListAsync(Guid genreId, int page, int pageSize);

    // ===== I.5 - Requêtes LINQ avancées =====

    // 5. Projection (Select) vers un ViewModel
    Task<List<MovieListItemVm>> GetMovieListAsync();

    // 6. Nombre de films par genre, y compris les genres sans film
    Task<List<GenreCountVm>> GetMovieCountByGenreAsync();
    // 6 bis. Version GroupBy sur les films : les genres vides disparaissent (démonstration)
    Task<List<GenreCountVm>> GetMovieCountByGenreGroupByAsync();

    // 7. Recherche avec filtres optionnels composés dynamiquement
    Task<List<MovieListItemVm>> SearchAsync(string? keyword, Guid? genreId, bool onlyAvailable);

    // 8. Vrai seulement si le genre ne contient aucun film (Any) ; 8 bis : même règle avec All
    Task<bool> CanDeleteGenreAsync(Guid genreId);
    Task<bool> CanDeleteGenreWithAllAsync(Guid genreId);

    // ===== Intégrité entre les deux bases =====
    // Pas de clé étrangère Rental.MovieId -> Movie.Id possible entre CinemaRentalDb et CinemaDb :
    // c'est le service qui refuse de supprimer un film déjà loué.
    Task<bool> CanDeleteMovieAsync(int movieId);
    Task<OperationResult> DeleteMovieAsync(int movieId);
}
