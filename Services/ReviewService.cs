using aspcoreFirstApp.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace aspcoreFirstApp.Services;

public class MongoDbSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string ReviewsCollection { get; set; } = "Reviews";
}


public class ReviewService
{
    private readonly IMongoCollection<Review> _reviews;

    public ReviewService(IMongoClient client, IOptions<MongoDbSettings> options)
    {
        var settings = options.Value;
       
        var database = client.GetDatabase(settings.DatabaseName);
        _reviews = database.GetCollection<Review>(settings.ReviewsCollection);
    }

    public Task<List<Review>> GetByMovieAsync(int movieId) =>
        _reviews.Find(r => r.MovieId == movieId)
                .SortByDescending(r => r.CreatedAt)
                .ToListAsync();

    public Task CreateAsync(Review review) => _reviews.InsertOneAsync(review);

    public async Task<double?> GetAverageRatingAsync(int movieId)
    {
        var ratings = await _reviews
            .Find(r => r.MovieId == movieId && r.Rating != null)
            .Project(r => r.Rating)
            .ToListAsync();

        if (ratings.Count == 0)
            return null;

        return ratings.Where(r => r.HasValue).Average(r => r!.Value);
    }
}
