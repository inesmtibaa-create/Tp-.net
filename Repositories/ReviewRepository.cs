using aspcoreFirstApp.Models;
using aspcoreFirstApp.Services;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace aspcoreFirstApp.Repositories;

public class ReviewRepository : IReviewRepository
{
    private readonly IMongoCollection<Review> _reviews;

    public ReviewRepository(IMongoClient client, IOptions<MongoDbSettings> options)
    {
        var settings = options.Value;
        var database = client.GetDatabase(settings.DatabaseName);
        _reviews = database.GetCollection<Review>(settings.ReviewsCollection);
    }

    public Task<List<Review>> GetByMovieAsync(int movieId) =>
        _reviews.Find(r => r.MovieId == movieId)
                .SortByDescending(r => r.CreatedAt)
                .ToListAsync();

    public async Task<List<int>> GetRatingsAsync(int movieId)
    {
        var ratings = await _reviews
            .Find(r => r.MovieId == movieId && r.Rating != null)
            .Project(r => r.Rating)
            .ToListAsync();
        return ratings.Where(r => r.HasValue).Select(r => r!.Value).ToList();
    }

    public Task AddAsync(Review review) => _reviews.InsertOneAsync(review);
}
