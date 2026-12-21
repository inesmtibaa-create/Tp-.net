using aspcoreFirstApp.Models;

namespace aspcoreFirstApp.Repositories;

// Q3 : n'hérite PAS de IGenericRepository<Review>.
// Ce contrat est pensé pour EF Core (IQueryable traduit en SQL, change tracker,
// SaveChangesAsync). MongoDB n'a ni change tracker ni Unit of Work : chaque
// écriture est immédiate. On expose donc seulement ce que Mongo fait vraiment.
public interface IReviewRepository
{
    Task<List<Review>> GetByMovieAsync(int movieId);
    Task<List<int>> GetRatingsAsync(int movieId);
    Task AddAsync(Review review);   // InsertOne : écrit immédiatement
}
