using aspcoreFirstApp.Models;

namespace aspcoreFirstApp.Repositories;

// Repository spécifique : hérite du CRUD générique et ajoute des requêtes propres à Movie.
public interface IMovieRepository : IGenericRepository<Movie>
{
    Task<List<Movie>> GetByGenreAsync(Guid genreId);
    Task<List<Movie>> GetAvailableAsync();   // Genre chargé en eager loading
}
