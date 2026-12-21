using aspcoreFirstApp.Models;
using aspcoreFirstApp.Repositories;
using aspcoreFirstApp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Services;

// Couche métier : les requêtes LINQ (syntaxe méthode) sont écrites ici,
// le repository ne fournit que l'accès aux données (Query(), GetByGenreAsync...).
public class MovieService : IMovieService
{
    private readonly IMovieRepository _movies;

    public MovieService(IMovieRepository movies) => _movies = movies;

    // 1. Films du genre choisi, avec leur genre, triés par nom pour l'affichage
    public Task<List<Movie>> GetMoviesByGenreAsync(Guid genreId) =>
        _movies.Query()
               .AsNoTracking()
               .Include(m => m.Genre)
               .Where(m => m.GenreId == genreId)
               .OrderBy(m => m.Name)
               .ToListAsync();

    // 2. OrderBy = tri principal ; ThenBy = tri secondaire (départage les noms identiques).
    //    Deux OrderBy successifs : le second remplacerait le premier.
    public Task<List<Movie>> GetAllSortedAsync() =>
        _movies.Query()
               .AsNoTracking()
               .Include(m => m.Genre)
               .OrderBy(m => m.Name)
               .ThenBy(m => m.Genre!.Name)
               .ToListAsync();

    // 3. Simple accès par clé : on réutilise la méthode du repository spécifique (Q3)
    public Task<List<Movie>> GetMoviesByGenreIdAsync(Guid genreId) =>
        _movies.GetByGenreAsync(genreId);

    // Requête 4 construite UNE seule fois, réutilisée par la méthode et par ToQueryString().
    // Rien n'est exécuté ici : c'est un IQueryable (exécution différée).
    private IQueryable<Movie> AvailableByGenre(Guid genreId) =>
        _movies.Query()
               .AsNoTracking()
               .Include(m => m.Genre)
               .Where(m => m.IsAvailable && m.GenreId == genreId);

    private static IQueryable<Movie> Paginate(IQueryable<Movie> query, int page, int pageSize) =>
        query.OrderBy(m => m.Name)              // trier AVANT de paginer, sinon l'ordre n'est pas garanti
             .ThenBy(m => m.Id)                 // ordre stable si deux films ont le même nom
             .Skip((page - 1) * pageSize)       // -> OFFSET
             .Take(pageSize);                   // -> LIMIT

    // 4. Disponibles d'un genre, triés et paginés : tout est traduit en SQL
    public async Task<PagedResult<Movie>> GetAvailableByGenrePagedAsync(Guid genreId, int page, int pageSize)
    {
        if (pageSize < 1) pageSize = 5;
        if (page < 1) page = 1;

        var query = AvailableByGenre(genreId);

        var total = await query.CountAsync();                                   // SQL 1 : SELECT COUNT(*)
        var items = await Paginate(query, page, pageSize).ToListAsync();        // SQL 2 : ... LIMIT/OFFSET

        return new PagedResult<Movie>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public string GetAvailableByGenrePagedSql(Guid genreId, int page, int pageSize) =>
        Paginate(AvailableByGenre(genreId), page, pageSize).ToQueryString();

    // À NE PAS FAIRE : ToList() exécute le SQL immédiatement (SELECT de TOUS les films).
    // Where / OrderBy / Skip / Take s'exécutent ensuite en mémoire (LINQ to Objects).
    public async Task<List<Movie>> GetAvailableByGenrePagedEarlyToListAsync(Guid genreId, int page, int pageSize)
    {
        var all = await _movies.Query().AsNoTracking().Include(m => m.Genre).ToListAsync(); // exécution immédiate
        return all
            .Where(m => m.IsAvailable && m.GenreId == genreId)
            .OrderBy(m => m.Name)
            .ThenBy(m => m.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();
    }
}
