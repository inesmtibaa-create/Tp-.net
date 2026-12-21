using aspcoreFirstApp.Models;

namespace aspcoreFirstApp.Services;

public interface ICustomerService
{
    // II.2 / Q8 : garantit que l'utilisateur a un Customer dans CinemaRentalDb
    // et renvoie son identifiant. Idempotent : peut être appelé autant de fois que nécessaire.
    Task<int> EnsureCustomerAsync(ApplicationUser user);
}
