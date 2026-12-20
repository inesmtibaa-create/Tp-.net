namespace aspcoreFirstApp.Models.VM;

public class MovieCustomerViewModel
{
    public Movie Movie { get; set; } = null!;
    public List<Customer> Customers { get; set; } = new();
}
