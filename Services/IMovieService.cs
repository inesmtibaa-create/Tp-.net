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
}
