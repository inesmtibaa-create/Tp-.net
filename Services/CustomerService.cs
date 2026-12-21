using aspcoreFirstApp.Models;
using aspcoreFirstApp.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Services;

// Q8 : l'utilisateur (CinemaIdentityDb) et le client (CinemaRentalDb) sont dans deux bases,
// sans transaction commune. Stratégie retenue : création PARESSEUSE et IDEMPOTENTE.
//  - On tente la création à l'inscription (cas normal).
//  - Si elle échoue, l'inscription n'est pas annulée : CustomerId reste null.
//  - Avant toute opération qui a besoin du client (louer, mes locations), on rappelle
//    EnsureCustomerAsync, qui répare automatiquement l'état.
public class CustomerService : ICustomerService
{
    private const int StandardMembershipId = 1;   // abonnement "Standard" (seed du TP3)

    private readonly IGenericRepository<Customer> _customers;   // CinemaRentalDb
    private readonly UserManager<ApplicationUser> _userManager; // CinemaIdentityDb
    private readonly IConfiguration _configuration;
    private readonly ILogger<CustomerService> _logger;

    public CustomerService(IGenericRepository<Customer> customers,
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger<CustomerService> logger)
    {
        _customers = customers;
        _userManager = userManager;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<int> EnsureCustomerAsync(ApplicationUser user)
    {
        // 1. Déjà lié à un client qui existe toujours : rien à faire
        if (user.CustomerId is int existingId &&
            await _customers.Query().AnyAsync(c => c.Id == existingId))
            return existingId;

        // Q8 - test : simule une panne de CinemaRentalDb (désactivé par défaut)
        if (_configuration.GetValue<bool>("Tp4:SimulerEchecCreationClient"))
            throw new InvalidOperationException("Panne simulée de CinemaRentalDb (Tp4:SimulerEchecCreationClient).");

        // 2. Un client avec cet e-mail existe déjà (ex. une tentative précédente a créé le client
        //    mais n'a pas pu enregistrer CustomerId) : on le réutilise au lieu d'en créer un doublon
        var email = user.Email!;
        var customer = await _customers.Query()
            .FirstOrDefaultAsync(c => c.Email == email);

        // 3. Sinon on le crée (écriture 1 : CinemaRentalDb)
        if (customer is null)
        {
            customer = new Customer
            {
                Name = email,                       // nom = e-mail (le sujet l'autorise)
                Email = email,
                MembershipTypeId = StandardMembershipId
            };
            await _customers.AddAsync(customer);
            await _customers.SaveChangesAsync();
            _logger.LogInformation("Customer {CustomerId} créé pour {Email}", customer.Id, email);
        }

        // 4. Lien côté Identity (écriture 2 : CinemaIdentityDb)
        user.CustomerId = customer.Id;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
            throw new InvalidOperationException("Impossible d'enregistrer CustomerId : " +
                string.Join(", ", result.Errors.Select(e => e.Description)));

        return customer.Id;
    }
}
