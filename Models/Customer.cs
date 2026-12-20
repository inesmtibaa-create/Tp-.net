using System.ComponentModel.DataAnnotations;

namespace aspcoreFirstApp.Models;

public class Customer
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire.")]
    [StringLength(100, ErrorMessage = "Le nom ne peut pas dépasser 100 caractères.")]
    public string Name { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "L'adresse email n'est pas valide.")]
    public string? Email { get; set; }

    public int MembershipTypeId { get; set; }
    public MembershipType? MembershipType { get; set; }
    public ICollection<Rental> Rentals { get; set; } = new List<Rental>();
}
