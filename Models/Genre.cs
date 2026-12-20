using System.ComponentModel.DataAnnotations;

namespace aspcoreFirstApp.Models;

public class Genre
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire")]
    [StringLength(100)]
    [Display(Name = "Nom")]
    public string Name { get; set; } = string.Empty;

    // Un genre contient plusieurs films
    public ICollection<Movie> Movies { get; set; } = new List<Movie>();
}
