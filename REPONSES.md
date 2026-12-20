# Réponses TP1 & TP2

## TP1 – ASP.NET Core MVC et routage

### Q1 – Route `Movie/released/2020/03` → action `ByRelease(year, month)`

**Routage conventionnel** (dans `Program.cs`, *avant* la route `default`, car la première route qui correspond gagne) :

```csharp
app.MapControllerRoute(
    name: "byRelease",
    pattern: "Movie/released/{year}/{month}",
    defaults: new { controller = "Movie", action = "ByRelease" });
```

**Routage par attribut** (dans le contrôleur) :

```csharp
[Route("Movie/released/{year}/{month}")]
public IActionResult ByRelease(int year, int month) => Content($"{year}/{month}");
```

### Q2 – `/Movie/released/2020` sans le mois

Le motif a deux segments obligatoires : avec un seul segment, aucune route ne correspond et on obtient une **erreur 404**.
Pour rendre `month` optionnel, on ajoute `?` au paramètre de route (`{month?}`) et on le déclare `int?` dans l'action (sinon il vaudrait 0).

### Q3 – Contraintes

```
Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}
```
`/Movie/released/20/03` et `/Movie/released/2020/13` renvoient maintenant 404 : la route ne correspond pas, l'action n'est même pas appelée.

### Q4 – Routage par attributs pour Index, Edit, ByRelease

Voir `Controllers/MovieController.cs` (`[HttpGet("Movie")]`, `[HttpGet("Movie/Edit/{id:int}")]`, …).

- Une action qui porte un attribut de route **n'est plus accessible par les routes conventionnelles**.
- `app.MapControllers()` enregistre uniquement les routes par attributs. Dans un projet MVC qui appelle déjà `MapControllerRoute(...)`, il **n'est pas obligatoire** : `MapControllerRoute` enregistre aussi les contrôleurs routés par attributs. Il devient indispensable dans une Web API pure, sans route conventionnelle. On l'a ajouté pour être explicite.

| Critère | Par attributs | Conventionnel |
|---|---|---|
| Lisibilité | La route est écrite à côté de l'action | Toutes les routes sont centralisées dans `Program.cs` |
| Granularité | URL personnalisée par action, contraintes précises | Un seul motif général pour tout le site |
| Maintenance | Renommer une action ne change pas l'URL ; mais les routes sont dispersées et répétées | Une règle à modifier ; mais les cas particuliers s'accumulent dans `Program.cs` |
| Usage typique | API REST (`[ApiController]` exige les attributs) | Sites MVC avec vues |

### Q5 – Pourquoi un ViewModel ?

Une vue Razor n'a qu'**un seul** `@model`. On ne peut donc pas déclarer `@model Movie` et `@model List<Customer>` dans la même vue.
`MovieCustomerViewModel` regroupe les deux dans un objet typé, ce qui garde l'autocomplétion et la vérification à la compilation, sans passer par `ViewBag`.
Il permet aussi d'envoyer à la vue exactement les données dont elle a besoin, ni plus ni moins.

### Q6 – `CustomerDetails(int id)`

`/Movie/CustomerDetails/2` → `Bob` ; `/Movie/CustomerDetails/9` → `Client introuvable`.

### Q7 – Vues

`Views/Movie/Index.cshtml` contient le tableau centré (ID, Nom cliquable, Image).
`Views/Movie/Details.cshtml` contient la carte d'image à gauche et les infos alignées à droite.

---

## TP2 – Entity Framework Core & CRUD

> Le projet utilise **MySQL** (provider `Microting.EntityFrameworkCore.MySql`) au lieu de SQL Server LocalDB : `UseMySql(...)` remplace `UseSqlServer(...)`.

### Migrations créées

| Contexte | Migration | Contenu |
|---|---|---|
| ApplicationDbContext | `InitialCreate` | tables Movies, Genres |
| ApplicationDbContext | `SeedGenres` | Action, Drame, Comédie |
| ApplicationDbContext | `AddGenreToMovie` | colonne `GenreId` + clé étrangère vers Genres |
| ApplicationDbContext | `AddIsAvailableToMovie` | colonne `IsAvailable` |
| RentalDbContext | `InitialRental` (dossier `Migrations/Rental`) | base `CinemaRentalDb`, tables Customers et Rentals, 3 clients |

Commandes (avec plusieurs contextes, `--context` devient **obligatoire**) :

```
dotnet ef migrations add AddGenreToMovie --context ApplicationDbContext
dotnet ef database update --context ApplicationDbContext
dotnet ef migrations add InitialRental --context RentalDbContext -o Migrations/Rental
dotnet ef database update --context RentalDbContext
```

### Ce qu'EF envoie à la base

En développement, les requêtes SQL s'affichent dans la console : le niveau de log `Microsoft.EntityFrameworkCore.Database.Command` est réglé dans `appsettings.Development.json`.

- `Include(m => m.Genre)` → `LEFT JOIN Genres` (une seule requête, pas de N+1).
- `Skip/Take` → `LIMIT @p OFFSET @p`.
- `Add`, `Update`, `Remove` ne font que changer l'état suivi par le contexte. C'est `SaveChangesAsync()` qui envoie l'`INSERT`, l'`UPDATE` ou le `DELETE`, dans une transaction.
- `AsNoTracking()` sert aux lectures seules : les entités ne sont pas suivies par le contexte, ce qui est plus rapide.

### Partie avancée 1 – Deux DbContext : ce qu'on observe

- Chaque contexte a **sa propre base, sa chaîne de connexion, ses migrations et sa table `__EFMigrationsHistory`**.
- **Pas de jointure ni de clé étrangère** entre `Rental.MovieId` et `Movie.Id` : ils sont dans deux bases différentes. On fait deux requêtes et on assemble les résultats en C#, comme dans `Details`.
- **Pas de transaction commune** : dans `Rent`, on appelle d'abord `_rentalDb.SaveChangesAsync()` puis `_db.SaveChangesAsync()`. Si la seconde échoue, la location reste enregistrée et les données deviennent incohérentes.
- `DbContextOptions<T>` **générique** est indispensable. Avec la version non générique, le conteneur d'injection ne saurait pas quelles options donner à quel contexte.
- `HasDefaultSchema("rental")` crée un schéma `rental` sous SQL Server. MySQL n'a pas de schémas (schéma = base), donc on configure `SchemaBehavior(MySqlSchemaBehavior.Ignore)`.

### Partie avancée 2 – MongoDB : différences constatées

| | SQL Server / MySQL + EF Core | MongoDB |
|---|---|---|
| **Schéma** | Fixe, défini par les classes et créé par les migrations. Chaque ligne a les mêmes colonnes. | **Sans schéma imposé**. Chaque document peut avoir des champs différents : un avis peut n'avoir ni note ni étiquettes. Les listes (`Tags`) sont stockées directement dans le document, sans table de liaison. |
| **Migrations** | `dotnet ef migrations add` / `database update` | **Aucune**. La base et la collection sont créées à la première insertion. Ajouter un champ = modifier la classe C#. |
| **Accès aux données** | `DbContext`, `DbSet`, suivi des modifications, `SaveChanges` | Driver `MongoDB.Driver` : `IMongoCollection<T>` avec `Find` et `InsertOne`. Pas de suivi : chaque appel part immédiatement à la base. |
| **Relations** | Clés étrangères, `Include`, jointures | Aucune contrainte : `MovieId` est une référence « logique ». L'intégrité est à la charge de l'application. |
| **Transactions** | ACID sur plusieurs tables (`SaveChanges` est transactionnel) | Atomique **par document**. Les transactions multi-documents demandent un *replica set*. Aucune transaction n'est possible entre MongoDB et SQL. |
| **Clé** | `int` auto-incrémenté | `ObjectId` généré par le client (`_id`) |
| **Outils** | Explorateur de serveur, MySQL Workbench | `mongosh`, MongoDB Compass |

Lancer MongoDB : `docker run -d --name cinema-mongo -p 27017:27017 mongo:7` (ou `docker start cinema-mongo` s'il existe déjà).
