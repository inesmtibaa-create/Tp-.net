using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Models;

// Contexte de LOCATION (base CinemaRentalDb, séparée du catalogue)
public class RentalDbContext : DbContext
{
    public RentalDbContext(DbContextOptions<RentalDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Rental> Rentals => Set<Rental>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        
        modelBuilder.HasDefaultSchema("rental");

        modelBuilder.Entity<Customer>().HasData(
            new Customer { Id = 1, Name = "Alice" },
            new Customer { Id = 2, Name = "Bob" },
            new Customer { Id = 3, Name = "Charlie" });
    }
}
