using aspcoreFirstApp.Models;
using aspcoreFirstApp.Repositories;

namespace aspcoreFirstApp.Services;

public class MongoDbSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string ReviewsCollection { get; set; } = "Reviews";
}

// TP4 : le service ne parle plus à MongoDB directement, il passe par IReviewRepository.
// Le calcul de la moyenne (règle métier) reste ici.
public class ReviewService
{
    private readonly IReviewRepository _repository;

    public ReviewService(IReviewRepository repository) => _repository = repository;

    public Task<List<Review>> GetByMovieAsync(int movieId) => _repository.GetByMovieAsync(movieId);

    public Task CreateAsync(Review review) => _repository.AddAsync(review);

    public async Task<double?> GetAverageRatingAsync(int movieId)
    {
        var ratings = await _repository.GetRatingsAsync(movieId);
        return ratings.Count == 0 ? null : ratings.Average();
    }
}
