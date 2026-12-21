using aspcoreFirstApp.Models;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Repositories;

// Réutilise tout le code générique (GetAll, Add, Update...) via l'héritage.
public class MovieRepository : GenericRepository<ApplicationDbContext, Movie>, IMovieRepository
{
    public MovieRepository(ApplicationDbContext context) : base(context) { }

    public Task<List<Movie>> GetByGenreAsync(Guid genreId) =>
        Set.AsNoTracking()
           .Include(m => m.Genre)
           .Where(m => m.GenreId == genreId)
           .ToListAsync();

    // Include = eager loading : le Genre est chargé dans la même requête SQL (JOIN)
    public Task<List<Movie>> GetAvailableAsync() =>
        Set.AsNoTracking()
           .Include(m => m.Genre)
           .Where(m => m.IsAvailable)
           .ToListAsync();
}
