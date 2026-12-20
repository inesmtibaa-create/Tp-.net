namespace aspcoreFirstApp.Models.VM;

// TP1 Q5 : regroupe plusieurs modèles pour une seule vue.
// TP2 : enrichi avec les avis MongoDB et les infos de location.
public class MovieCustomerViewModel
{
    public Movie Movie { get; set; } = null!;
    public List<Customer> Customers { get; set; } = new();     // clients ayant loué le film

    public List<Customer> AllCustomers { get; set; } = new();  // pour le formulaire de location
    public List<Review> Reviews { get; set; } = new();
    public bool ReviewsAvailable { get; set; } = true;          // false si MongoDB est injoignable
}
