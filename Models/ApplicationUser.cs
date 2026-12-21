using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace aspcoreFirstApp.Models;

// Utilisateur Identity enrichi. Stocké dans CinemaIdentityDb (AppIdentityDbContext).
public class ApplicationUser : IdentityUser
{
    [StringLength(100)]
    public string? City { get; set; }

    // Identifiant du Customer correspondant dans CinemaRentalDb.
    // Simple entier, SANS clé étrangère : une contrainte FK ne peut pas relier deux bases
    // différentes. Nullable tant que le Customer n'a pas été créé (voir Q8).
    public int? CustomerId { get; set; }
}
