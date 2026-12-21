# aspcoreFirstApp – TP .NET (ASP.NET Core MVC)

Application de location de films réalisée au fil des TP du module .NET.

## Branches

| Branche | Contenu |
|---|---|
| `main` | **projet complet : TP1, TP2, TP3 et TP4** |
| `tp1-2-3` | état du projet à la fin du TP3 (avant le TP4) |
| `tp4-version` | branche de travail du TP4 : tout le travail de TP1, TP2 et TP3, plus le TP4 (architecture en couches, repository générique, Identity), fusionnée dans `main` |

Le TP4 a été développé sur `tp4-version`, à partir de l'état final du TP3, avec au moins un commit par partie, puis fusionné dans `main`. La branche `tp1-2-3` conserve la version d'avant le TP4.

## Ce que contient chaque TP

- **TP1** – projet MVC, `MovieController`, modèles `Movie` / `Customer`, vues Razor, ViewModel.
- **TP2** – Entity Framework Core et MySQL : `Genre`, `IsAvailable`, deux bases (`ApplicationDbContext` → CinemaDb, `RentalDbContext` → CinemaRentalDb), migrations, avis clients dans **MongoDB**.
- **TP3** – `MembershipType`, `Customer` enrichi, données d'amorçage (seed), page Clients, `RentalService`.
- **TP4** – voir ci-dessous.

## TP4 – Architecture en couches, Repository générique et Identity

**Partie I – couches et LINQ**
- `Repositories/` : `IGenericRepository<T>` / `GenericRepository<TContext, T>` (un même repository pour deux DbContext), `IMovieRepository`, `IReviewRepository` (MongoDB).
- `Services/` : `MovieService`, `RentalService`, `ReviewService`, `CustomerService` ; toutes les requêtes LINQ (tri, pagination, `Select`, `GroupBy`, `Any`/`All`, `Except`, `Average`) et l'historique des locations sur deux bases sans N+1.
- Les contrôleurs ne contiennent plus de logique métier.

**Partie II – Identity et sécurité**
- Troisième base **CinemaIdentityDb** (`AppIdentityDbContext`), `ApplicationUser` avec `City` et `CustomerId`.
- Inscription avec ville ; création (idempotente) du `Customer` lié dans CinemaRentalDb.
- Rôles `Admin` / `Customer`, compte admin créé au démarrage ; mot de passe dans les User Secrets.
- Autorisation : catalogue public, administration réservée à `Admin`, location réservée aux utilisateurs connectés, page Utilisateurs pour l'admin.
- Location d'un film et « Mes locations », protection contre la double location simultanée (`[ConcurrencyCheck]`), contrôle de propriété contre l'IDOR.

**Compte rendu :** [`docs/compte-rendu.md`](docs/compte-rendu.md) et [`docs/compte-rendu.pdf`](docs/compte-rendu.pdf) (réponses Q1–Q11, SQL généré, captures, scénario de la partie III, problèmes rencontrés).

## Lancer le projet

Prérequis : SDK .NET 10, MySQL, MongoDB (`mongodb://localhost:27017`).

1. Renseigner les secrets (jamais dans `appsettings.json`) :
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "server=localhost;database=CinemaDb;user=root;password=..."
   dotnet user-secrets set "ConnectionStrings:DefaultConnection2" "server=localhost;database=CinemaRentalDb;user=root;password=..."
   dotnet user-secrets set "ConnectionStrings:IdentityConnection" "server=localhost;database=CinemaIdentityDb;user=root;password=..."
   dotnet user-secrets set "Admin:Password" "..."
   ```
2. Créer les bases :
   ```bash
   dotnet ef database update --context ApplicationDbContext
   dotnet ef database update --context RentalDbContext
   dotnet ef database update --context AppIdentityDbContext
   ```
3. `dotnet run`, puis se connecter avec `admin@cinema.local` et le mot de passe défini à l'étape 1.
