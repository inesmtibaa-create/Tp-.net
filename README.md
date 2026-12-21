# 🎬 CineRent

**A movie rental web application built with ASP.NET Core MVC (.NET 10), using three MySQL databases, MongoDB and ASP.NET Core Identity, structured in layers (controllers → services → repositories).**

Visitors browse the catalogue and read reviews. Registered customers rent movies and see their rental history. Administrators manage the catalogue, the customers and the user accounts.

> Built step by step during a university .NET course (INSAT). The final step (TP4) refactored the application into a layered architecture and added authentication, authorization and concurrency control.

---

## ✨ Features

| For visitors | For customers | For administrators |
|---|---|---|
| Browse movies (paginated) and genres | Sign up (with city) / sign in | Create, edit, delete movies and genres |
| Movie details, average rating and reviews | Rent an available movie in one click | Manage customers |
| | "My rentals" history | List all users with their city, role and customer number |
| | Post a review | |

## 🧱 Architecture

```
Controllers / Razor Pages   → HTTP only: read input, call a service, pick a view
        │
     Services               → business rules + every LINQ query
        │
   Repositories             → IGenericRepository<T>, IMovieRepository, IReviewRepository
        │
 ┌──────┴───────┬───────────────────┬────────────────────┬──────────────┐
 CinemaDb       CinemaRentalDb      CinemaIdentityDb     MongoDB
 (movies,       (customers,         (users, roles —      (reviews)
  genres)        rentals, plans)     ASP.NET Identity)
```

Each bounded part of the domain has its own store: **3 EF Core `DbContext`s on 3 MySQL databases**, plus **MongoDB** for the reviews, which are schema-less documents.

## 🔍 Engineering highlights

- **One generic repository for several DbContexts:** `GenericRepository<TContext, T>`, with one DI registration per entity, binds each entity to its database explicitly. Services depend only on `IGenericRepository<T>`.
- **Unit of Work through the scoped DbContext:** repositories never call `SaveChanges`. The service commits once per business operation, in a single transaction.
- **No N+1 across databases:** a join across two `DbContext`s isn't possible, so the rental history is loaded with 2 queries (`WHERE Id IN (...)`) instead of 1 + N.
- **Server-side LINQ:** projections, `GroupBy`, `Any/All`, `Except` and pagination (`Skip/Take` → `LIMIT/OFFSET`), checked with `ToQueryString()` and the SQL logs.
- **Concurrency-safe rentals:** `[ConcurrencyCheck]` on `Movie.IsAvailable`. The movie is reserved *before* the rental is written (`UPDATE … WHERE IsAvailable = 1`), so two customers clicking at the same moment can't both rent it. Tested with an artificial delay and two browsers.
- **Security:**
  - role-based authorization that is secure by default (`[Authorize(Roles="Admin")]` on the controller class, `[AllowAnonymous]` only where needed);
  - ownership checks against **IDOR** (another customer's rental returns 404);
  - anti-forgery tokens on every write;
  - a password policy, and secrets kept in **User Secrets**, never in the repository.
- **Consistency across databases without distributed transactions:**
  - customer creation at sign-up is idempotent and is repaired lazily if it failed;
  - a movie that has been rented can't be deleted (that rule replaces a foreign key that can't exist between two databases).
- **Dependency injection lifetimes:** captive dependencies are caught at startup by `ValidateScopes` / `ValidateOnBuild`.

## 🛠️ Tech stack

`C#` · `ASP.NET Core MVC` · `.NET 10` · `Entity Framework Core 10` · `MySQL` · `MongoDB.Driver` · `ASP.NET Core Identity` · `Razor Pages` · `Bootstrap 5`

## 📸 Screenshots

| Movie catalogue (admin view) | My rentals |
|---|---|
| ![Catalogue](docs/screenshots/ii4-admin-films-boutons.png) | ![My rentals](docs/screenshots/ii5-3-deuxieme-location.png) |

| Two customers rent the same movie at the same time | User management (admin) |
|---|---|
| ![Concurrency](docs/screenshots/q10-2-concurrence.png) | ![Users](docs/screenshots/iii8-utilisateurs.png) |

## 🚀 Getting started

**Requirements:** .NET 10 SDK, MySQL 8, MongoDB (`mongodb://localhost:27017`).

1. Store the connection strings and the admin password as User Secrets:
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection"  "Server=127.0.0.1;Port=3306;Database=CinemaDb;User=root;Password=..."
   dotnet user-secrets set "ConnectionStrings:DefaultConnection2" "Server=127.0.0.1;Port=3306;Database=CinemaRentalDb;User=root;Password=..."
   dotnet user-secrets set "ConnectionStrings:IdentityConnection" "Server=127.0.0.1;Port=3306;Database=CinemaIdentityDb;User=root;Password=..."
   dotnet user-secrets set "Admin:Password" "..."
   ```
2. Create the databases:
   ```bash
   dotnet ef database update --context ApplicationDbContext
   dotnet ef database update --context RentalDbContext
   dotnet ef database update --context AppIdentityDbContext
   ```
3. Run with `dotnet run`, then sign in as `admin@cinema.local` with the password from step 1. The roles and the admin account are seeded at startup.

## 📂 Project structure

```
Controllers/     MVC controllers (Movie, Genre, Customer, Rental, UserManagement)
Services/        business logic and LINQ queries
Repositories/    generic + specific repositories (EF Core and MongoDB)
Data/            Identity DbContext, roles, seeding
Models/          entities and DbContexts
ViewModels/      DTOs returned by the services
Areas/Identity/  scaffolded Register / Login pages (with the City field)
docs/            technical report (French) and screenshots
```

## 🌿 Branches

| Branch | Content |
|---|---|
| `main` | complete project (TP1 → TP4) |
| `tp1-2-3` | the project before the architecture/security refactoring (TP1–TP3) |
| `tp4-version` | development branch of the final step, merged into `main` |

## 📄 Technical report

A detailed report in French covers each design decision: the generated SQL, the N+1 analysis, DI lifetimes, the authentication middleware order, the HTTP 401/403 behaviour, concurrency and IDOR. It includes screenshots of every test and a "what went wrong and how I fixed it" section.
→ [`docs/compte-rendu.pdf`](docs/compte-rendu.pdf)

## 👩‍💻 Author

**Ines Mtibaa**, student at INSAT (Tunisia).
