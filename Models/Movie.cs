using System.ComponentModel.DataAnnotations;

namespace aspcoreFirstApp.Models;

public class Movie
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire")]
    [StringLength(100, MinimumLength = 2,
        ErrorMessage = "Le nom doit contenir entre 2 et 100 caractères.")]
    [Display(Name = "Nom")]
    public string Name { get; set; } = string.Empty;

    // TP2 - relation 1-N : chaque film appartient à un genre
    [Display(Name = "Genre")]
    public Guid GenreId { get; set; }
    public Genre? Genre { get; set; }

    // TP2 avancé : disponibilité pour la location
    [Display(Name = "Disponible")]
    [ConcurrencyCheck]
    public bool IsAvailable { get; set; } = true;

    [StringLength(500)]
    [Display(Name = "Image")]
    public string? ImagePath { get; set; }
}
