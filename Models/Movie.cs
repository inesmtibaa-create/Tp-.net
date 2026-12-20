using System.ComponentModel.DataAnnotations;

namespace aspcoreFirstApp.Models;

public class Movie
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Le nom est obligatoire")]
    [StringLength(200)]
    [Display(Name = "Nom")]
    public string Name { get; set; } = string.Empty;

    // TP2 - relation 1-N : chaque film appartient à un genre
    [Display(Name = "Genre")]
    public int GenreId { get; set; }
    public Genre? Genre { get; set; }

    // TP2 avancé : disponibilité pour la location
    [Display(Name = "Disponible")]
    public bool IsAvailable { get; set; } = true;
}
