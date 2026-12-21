namespace aspcoreFirstApp.ViewModels;

// II.4 - UserManagement : ce que l'admin voit d'un utilisateur (jamais le hachage du mot de passe)
public class UserListItemVm
{
    public string Email { get; set; } = string.Empty;
    public string? City { get; set; }
    public int? CustomerId { get; set; }
    public string Role { get; set; } = string.Empty;
}
