using aspcoreFirstApp.Models;
using aspcoreFirstApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace aspcoreFirstApp.Controllers;

// II.5 - Louer un film / Mes locations : réservé aux utilisateurs authentifiés (II.4).
// Le contrôleur ne contient aucune règle métier et ne référence aucun DbContext :
// il identifie l'utilisateur, délègue aux services, puis choisit la vue.
[Authorize]
public class RentalController : Controller
{
    private readonly IRentalService _rentalService;
    private readonly ICustomerService _customerService;
    private readonly UserManager<ApplicationUser> _userManager;

    public RentalController(IRentalService rentalService, ICustomerService customerService,
        UserManager<ApplicationUser> userManager)
    {
        _rentalService = rentalService;
        _customerService = customerService;
        _userManager = userManager;
    }

    // Client courant : 1) identifiant Identity depuis le cookie, 2) Customer garanti (création
    // paresseuse si l'inscription n'avait pas pu le créer - Q8)
    private async Task<int> GetCurrentCustomerIdAsync()
    {
        var userId = _userManager.GetUserId(User);
        var user = await _userManager.FindByIdAsync(userId!)
                   ?? throw new InvalidOperationException("Utilisateur introuvable.");
        return await _customerService.EnsureCustomerAsync(user);
    }

    // POST /Rental/Louer/{movieId}
    [HttpPost("Rental/Louer/{movieId:int}")]
    [ValidateAntiForgeryToken]   // obligatoire : un autre site ne peut pas faire louer à notre place (CSRF)
    public async Task<IActionResult> Louer(int movieId)
    {
        int customerId;
        try
        {
            customerId = await GetCurrentCustomerIdAsync();
        }
        catch (Exception)
        {
            TempData["RentError"] = "Votre compte client n'a pas pu être préparé. Réessayez dans un instant.";
            return RedirectToAction("Details", "Movie", new { id = movieId });
        }

        var result = await _rentalService.RentAsync(movieId, customerId);
        if (!result.Success)
        {
            TempData["RentError"] = result.Error;            // message métier affiché sur la fiche du film
            return RedirectToAction("Details", "Movie", new { id = movieId });
        }

        TempData["RentSuccess"] = "Location enregistrée. Bon film !";
        return RedirectToAction(nameof(MesLocations));
    }

    // GET /Rental/MesLocations : UNIQUEMENT les locations de l'utilisateur courant.
    // L'identifiant du client vient du cookie, jamais d'un paramètre d'URL.
    public async Task<IActionResult> MesLocations()
    {
        var customerId = await GetCurrentCustomerIdAsync();
        var rentals = await _rentalService.GetRentalHistoryAsync(customerId);
        return View(rentals);
    }

    // GET /Rental/Details/{id} - Q11
    public async Task<IActionResult> Details(int id)
    {
        var customerId = await GetCurrentCustomerIdAsync();

        // Q11 - VERSION VULNÉRABLE (pour la démonstration, à décommenter à la place de la ligne suivante) :
        // var rental = await _rentalService.GetRentalUnsafeAsync(id);

        // Version corrigée : contrôle de propriété dans le service
        var rental = await _rentalService.GetRentalForCustomerAsync(id, customerId);

        if (rental is null)
            return NotFound();   // inexistante OU appartenant à un autre client : même réponse
        return View(rental);
    }
}
