using aspcoreFirstApp.Models;
using Microsoft.AspNetCore.Identity;

namespace aspcoreFirstApp.Data;

// TP4 II.3 : données initiales d'Identity, exécutées à chaque démarrage (idempotent :
// on ne crée que ce qui manque).
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var config = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        // 1. Rôles Admin et Customer, s'ils n'existent pas
        foreach (var role in new[] { Roles.Admin, Roles.Customer })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Rôle {Role} créé.", role);
            }
        }

        // 2. Compte administrateur.
        //    L'e-mail n'est pas secret (appsettings.json). Le mot de passe, lui, n'est JAMAIS
        //    dans le code ni dans un fichier versionné : il vient des User Secrets en
        //    développement (dotnet user-secrets set "Admin:Password" "...") ou de la variable
        //    d'environnement Admin__Password en production.
        var adminEmail = config["Admin:Email"];
        var adminPassword = config["Admin:Password"];

        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning("Admin:Email ou Admin:Password non configuré : compte administrateur non créé. " +
                              "Utilisez : dotnet user-secrets set \"Admin:Password\" \"<mot de passe>\"");
        }
        else
        {
            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin is null)
            {
                // Pas de Customer pour l'admin : un compte n'est pas forcément un client (Q6)
                admin = new ApplicationUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
                var result = await userManager.CreateAsync(admin, adminPassword);
                if (!result.Succeeded)
                {
                    logger.LogError("Création de l'administrateur impossible : {Errors}",
                        string.Join(" ", result.Errors.Select(e => e.Description)));
                    return;
                }
                logger.LogInformation("Compte administrateur {Email} créé.", adminEmail);
            }

            if (!await userManager.IsInRoleAsync(admin, Roles.Admin))
                await userManager.AddToRoleAsync(admin, Roles.Admin);
        }

        // 3. Comptes créés avant l'existence des rôles : on leur donne le rôle Customer
        foreach (var user in userManager.Users.ToList())
        {
            if (!string.Equals(user.Email, adminEmail, StringComparison.OrdinalIgnoreCase) &&
                (await userManager.GetRolesAsync(user)).Count == 0)
            {
                await userManager.AddToRoleAsync(user, Roles.Customer);
                logger.LogInformation("Rôle Customer attribué à {Email}.", user.Email);
            }
        }
    }
}
