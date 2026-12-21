using aspcoreFirstApp.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Data;

// Q6 : troisième contexte, dédié à la sécurité (comptes, rôles, connexions),
// dans sa propre base CinemaIdentityDb. Le catalogue (films) et la location
// (clients, locations) gardent chacun leur responsabilité.
public class AppIdentityDbContext : IdentityDbContext<ApplicationUser>
{
    public AppIdentityDbContext(DbContextOptions<AppIdentityDbContext> options)
        : base(options) { }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);   // OBLIGATOIRE : crée le modèle des tables AspNet*

        builder.Entity<ApplicationUser>(u =>
        {
            u.Property(x => x.City).HasMaxLength(100);
            u.HasIndex(x => x.CustomerId);   // index pour retrouver l'utilisateur d'un client
        });
    }
}
