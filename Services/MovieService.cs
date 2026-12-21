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
    private readonly IGenericRepository<Genre> _genres;
    private readonly IGenericRepository<Rental> _rentals;   // CinemaRentalDb (règle de suppression)

    public MovieService(IMovieRepository movies, IGenericRepository<Genre> genres,
        IGenericRepository<Rental> rentals)
    {
        _movies = movies;
        _genres = genres;
        _rentals = rentals;
    }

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

    // ===================== I.5 - Requêtes LINQ avancées =====================

    // 5. Select : le SQL ne lit que les colonnes utiles. Pas besoin d'Include :
    //    m.Genre.Name dans un Select suffit pour qu'EF génère la jointure.
    public Task<List<MovieListItemVm>> GetMovieListAsync() =>
        _movies.Query()
               .OrderBy(m => m.Name)
               .Select(m => new MovieListItemVm
               {
                   Name = m.Name,
                   GenreName = m.Genre!.Name,
                   IsAvailable = m.IsAvailable
               })
               .ToListAsync();

    // 6. On part des GENRES (et non des films) : un genre sans film apparaît avec 0.
    //    g.Movies.Count() est traduit en sous-requête COUNT(*) par genre.
    public Task<List<GenreCountVm>> GetMovieCountByGenreAsync() =>
        _genres.Query()
               .Select(g => new GenreCountVm
               {
                   GenreName = g.Name,
                   MovieCount = g.Movies.Count()
               })
               .OrderByDescending(x => x.MovieCount)
               .ThenBy(x => x.GenreName)
               .ToListAsync();

    // 6 bis. GroupBy sur les FILMS : traduit en GROUP BY, mais un genre sans film
    //        n'a aucune ligne à regrouper -> il n'apparaît pas. (Démonstration pour le compte rendu)
    public Task<List<GenreCountVm>> GetMovieCountByGenreGroupByAsync() =>
        _movies.Query()
               .GroupBy(m => m.Genre!.Name)
               .Select(g => new GenreCountVm
               {
                   GenreName = g.Key,
                   MovieCount = g.Count()
               })
               .OrderByDescending(x => x.MovieCount)
               .ThenBy(x => x.GenreName)
               .ToListAsync();

    // 7. Where chaîné sur un IQueryable : chaque filtre renseigné ajoute un AND au SQL.
    //    Rien n'est exécuté avant ToListAsync() -> UN seul SQL avec les seuls filtres actifs.
    public Task<List<MovieListItemVm>> SearchAsync(string? keyword, Guid? genreId, bool onlyAvailable)
    {
        IQueryable<Movie> query = _movies.Query();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            // Insensible à la casse explicitement (LOWER(...) LIKE), sans dépendre de la collation MySQL
            query = query.Where(m => m.Name.ToLower().Contains(kw));
        }

        if (genreId.HasValue)
            query = query.Where(m => m.GenreId == genreId.Value);

        if (onlyAvailable)
            query = query.Where(m => m.IsAvailable);

        return query
            .OrderBy(m => m.Name)
            .Select(m => new MovieListItemVm
            {
                Name = m.Name,
                GenreName = m.Genre!.Name,
                IsAvailable = m.IsAvailable
            })
            .ToListAsync();
    }

    // 8. Any -> EXISTS : s'arrête au premier film trouvé (mieux que Count() == 0)
    public async Task<bool> CanDeleteGenreAsync(Guid genreId) =>
        !await _movies.Query().AnyAsync(m => m.GenreId == genreId);

    // 8 bis. Même règle avec All : "tous les films sont d'un autre genre".
    //        All sur un ensemble vide renvoie true (aucun film -> tout genre est supprimable).
    public Task<bool> CanDeleteGenreWithAllAsync(Guid genreId) =>
        _movies.Query().AllAsync(m => m.GenreId != genreId);

    // ===================== Intégrité entre les deux bases =====================

    // Remplace la clé étrangère impossible entre deux bases : un film ayant au moins une
    // location (même ancienne) ne peut pas être supprimé. Sinon son Id pourrait être
    // réattribué à un nouveau film (AUTO_INCREMENT) et l'historique deviendrait faux.
    public async Task<bool> CanDeleteMovieAsync(int movieId) =>
        !await _rentals.Query().AnyAsync(r => r.MovieId == movieId);   // EXISTS dans CinemaRentalDb

    public async Task<OperationResult> DeleteMovieAsync(int movieId)
    {
        var movie = await _movies.GetByIdAsync(movieId);
        if (movie is null)
            return OperationResult.Fail("Film introuvable.");

        if (!await CanDeleteMovieAsync(movieId))
            return OperationResult.Fail(
                $"Impossible de supprimer « {movie.Name} » : ce film a déjà été loué. " +
                "Le supprimer rendrait l'historique des locations incohérent.");

        _movies.Remove(movie);
        await _movies.SaveChangesAsync();
        return OperationResult.Ok();
    }
}
