namespace aspcoreFirstApp.Models.VM;

public class MovieDetailsViewModel
{
    public Movie Movie { get; set; } = null!;
    public List<Customer> Customers { get; set; } = new();
    public List<Customer> AllCustomers { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();
    public double? AverageRating { get; set; }
    public bool ReviewsAvailable { get; set; } = true;
}
