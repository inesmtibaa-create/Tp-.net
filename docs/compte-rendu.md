# TP4 – Compte rendu

**Architecture en couches, Repository générique et Identity**  
Ines Mtibaa – branche `tp4-version`


## Q1 – Repository générique et deux DbContext

![Erreur DbContext](screenshots/q1-1-erreur-dbcontext.png)

Le `GenericRepository<T>` du sujet demande un `DbContext` dans son constructeur. Or `AddDbContext<ApplicationDbContext>()` et `AddDbContext<RentalDbContext>()` n'enregistrent que les types concrets, jamais la classe de base `DbContext` : le conteneur ne peut donc pas construire le repository et lève une `InvalidOperationException` (« Unable to resolve service for type DbContext »). L'application démarre quand même : les génériques ouverts ne sont pas validés au démarrage, l'erreur n'apparaît qu'à la première requête qui a besoin du repository.

Enregistrer `DbContext` manuellement ne résoudrait rien : il faudrait choisir un seul des deux contextes, et le conteneur ne peut pas savoir que `Movie` appartient à CinemaDb alors que `Rental` appartient à CinemaRentalDb.

**Solution retenue :** un paramètre de type supplémentaire `GenericRepository<TContext, T> where TContext : DbContext`, et un enregistrement par entité qui associe chaque entité à son contexte (`IGenericRepository<Movie>` → `GenericRepository<ApplicationDbContext, Movie>`). Les services ne dépendent que de `IGenericRepository<T>` et ignorent la base utilisée.

![Solution : deux bases](screenshots/q1-2-solution-deux-bases.png)

**Alternative écartée :** des repositories spécifiques par contexte (`CatalogRepository<T>`, `RentalRepository<T>`). Cela fonctionne aussi, mais chaque classe nécessite sa propre interface pour que l'injection les distingue, ce qui multiplie les types. Notre solution coûte une ligne d'enregistrement par entité, mais le lien entité ↔ base est explicite et lisible dans `Program.cs`.

## Q2 – Où appeler SaveChangesAsync() ?

`AddAsync`, `Update` et `Remove` ne font que modifier le *change tracker* du `DbContext` : aucun SQL n'est envoyé. Seul `SaveChangesAsync()` écrit en base.

Si chaque méthode du repository appelait `SaveChangesAsync()`, chaque opération serait une transaction séparée : une opération métier en plusieurs étapes (ajouter un genre puis un film) pourrait être enregistrée à moitié en cas d'échec.

**Choix retenu :** le repository expose `SaveChangesAsync()` mais ne l'appelle jamais lui-même ; c'est le **service** qui l'appelle une seule fois, à la fin de l'opération métier. Comme le `DbContext` est enregistré *scoped*, tous les repositories d'une même requête HTTP partagent la même instance : un seul appel enregistre toutes leurs modifications dans **une transaction**. Le `DbContext` joue ainsi le rôle de **Unit of Work**.

Test : avant la sauvegarde, seul « titanic » existe ; un appel sans sauvegarde n'écrit rien.

![Avant](screenshots/q2-1-avant-save.png)

Un seul `_genres.SaveChangesAsync()` enregistre le genre **et** le film ajouté via `_movies` :

![Save](screenshots/q2-2-save-true.png)
![Après](screenshots/q2-3-apres-save.png)

**Limite :** ce Unit of Work ne couvre qu'une seule base. Une opération qui écrit dans CinemaDb et CinemaRentalDb (louer un film) nécessite deux `SaveChanges` distincts, sans transaction commune (voir Q4, Q8, Q10).

## Q3 – Repositories spécifiques et IReviewRepository

`IMovieRepository : IGenericRepository<Movie>` hérite du CRUD générique et ajoute `GetByGenreAsync(Guid)` et `GetAvailableAsync()`. `MovieRepository` hérite de `GenericRepository<ApplicationDbContext, Movie>` : aucun code CRUD n'est réécrit. `Include(m => m.Genre)` charge le genre dans la même requête SQL (*eager loading*, JOIN).

![GetAvailableAsync](screenshots/q3-1-movierepository-available.png)

**Pourquoi `IReviewRepository` n'hérite pas de `IGenericRepository<T>` :** ce contrat est conçu pour EF Core et plusieurs de ses méthodes n'ont pas de sens avec MongoDB :

| Méthode | EF Core | MongoDB |
|---|---|---|
| `SaveChangesAsync()` | écrit les modifications en attente | pas de change tracker : chaque écriture est immédiate (`InsertOne`) |
| `Update(T)` / `Remove(T)` synchrones | marquent l'entité en mémoire | pas de suivi : il faut un appel asynchrone avec filtre (`ReplaceOneAsync`, `DeleteOneAsync`) |
| `Query()` → `IQueryable<T>` | traduit en SQL | support LINQ partiel, pas d'`Include` ni de jointure |
| `GetByIdAsync(object)` | clé `int` / `Guid` | clé `ObjectId` |

Hériter obligerait `ReviewRepository` à implémenter ces méthodes avec `NotImplementedException`, ce qui viole le **principe de substitution de Liskov** (une classe doit respecter le contrat qu'elle annonce) et le **principe de ségrégation des interfaces** (ne pas imposer des méthodes inutiles). `IReviewRepository` expose donc uniquement ce que MongoDB fait réellement (`GetByMovieAsync`, `GetRatingsAsync`, `AddAsync`). Le calcul de la moyenne (règle métier) reste dans `ReviewService`.

Test : la page Détails affiche les avis MongoDB et la moyenne (2,0 / 5) via `ReviewService` → `IReviewRepository` ; le refactoring n'a rien cassé.

![ReviewRepository MongoDB](screenshots/q3-2-reviewrepository-mongodb.png)

## I.4 – MovieService et LINQ (syntaxe méthode)

`MovieService` dépend uniquement de `IMovieRepository` ; toutes les requêtes sont écrites en syntaxe méthode (dot notation).

**1. Films d'un genre choisi** – `Include(Genre)`, `Where(GenreId)`, `OrderBy(Name)` :

![ByGenre](screenshots/i4-1-bygenre.png)

**2. Tri par nom puis `ThenBy` genre** – `ThenBy` est un tri secondaire : il ne départage que les films de même nom (deux `OrderBy` successifs, le second remplacerait le premier). Le tri MySQL est insensible à la casse (collation), d'où « Q2-Film » entre « how… » et « the… ».

![Sorted](screenshots/i4-2-sorted-thenby.png)

**3. Films par `GenreId`** – délégué à `IMovieRepository.GetByGenreAsync` (Q3). Sans `OrderBy`, l'ordre renvoyé par la base n'est pas garanti (ici l'ordre d'insertion), contrairement à la requête 1.

![ByGenreId](screenshots/i4-3-bygenreid.png)

**4. Films disponibles d'un genre, triés et paginés** – `Where(IsAvailable && GenreId)` → `OrderBy(Name).ThenBy(Id)` → `Skip((page-1)*pageSize)` → `Take(pageSize)`. On trie **avant** de paginer, sinon l'ordre des lignes, donc le contenu des pages, n'est pas garanti. `ThenBy(Id)` rend l'ordre stable. Titanic, loué en Q4, n'est pas compté (`totalCount = 3`).

![Paged page 1](screenshots/i4-4-paged-page1-sql.png)

SQL généré par `ToQueryString()` (page 1, `pageSize = 2`) :

```sql
SET @genreId = '08df5e90-6667-46c3-871b-4961aac00844';

SELECT `m0`.`Id`, `m0`.`GenreId`, `m0`.`ImagePath`, `m0`.`IsAvailable`, `m0`.`Name`, `g`.`Id`, `g`.`Name`
FROM (
    SELECT `m`.`Id`, `m`.`GenreId`, `m`.`ImagePath`, `m`.`IsAvailable`, `m`.`Name`
    FROM `Movies` AS `m`
    WHERE `m`.`IsAvailable` AND (`m`.`GenreId` = @genreId)
    ORDER BY `m`.`Name`, `m`.`Id`
    LIMIT 2 OFFSET 0              -- Take(2) -> LIMIT, Skip(0) -> OFFSET
) AS `m0`
INNER JOIN `Genres` AS `g` ON `m0`.`GenreId` = `g`.`Id`
ORDER BY `m0`.`Name`, `m0`.`Id`
```

**Où apparaît la pagination :** `Skip/Take` deviennent `LIMIT 2 OFFSET 0` dans la **sous-requête**. EF Core pagine d'abord les films, puis fait la jointure avec `Genres` (l'`Include`) sur ces seules lignes : le filtre, le tri et la pagination sont exécutés **par MySQL**, et seules 2 lignes reviennent au serveur web.

**Version avec `ToList()` trop tôt** – même résultat affiché (page 2 : « the notebook »)…

![EarlyToList](screenshots/i4-5-early-tolist.png)

**Trace réellement exécutée – version correcte (page 2)** :

```sql
-- Parameters=[@genreId (Guid), @p (Int32)]
SELECT `m0`.`Id`, `m0`.`GenreId`, `m0`.`ImagePath`, `m0`.`IsAvailable`, `m0`.`Name`, `g`.`Id`, `g`.`Name`
FROM (
    SELECT `m`.`Id`, `m`.`GenreId`, `m`.`ImagePath`, `m`.`IsAvailable`, `m`.`Name`
    FROM `Movies` AS `m`
    WHERE `m`.`IsAvailable` AND (`m`.`GenreId` = @genreId)
    ORDER BY `m`.`Name`, `m`.`Id`
    LIMIT @p OFFSET @p
) AS `m0`
INNER JOIN `Genres` AS `g` ON `m0`.`GenreId` = `g`.`Id`
ORDER BY `m0`.`Name`, `m0`.`Id`
```

En page 2 avec `pageSize = 2`, `Take(2)` et `Skip(2)` valent tous deux 2 : EF Core n'envoie qu'**un seul paramètre** `@p`, utilisé pour `LIMIT` et pour `OFFSET`. Les valeurs sont paramétrées (pas concaténées dans le SQL), ce qui protège de l'injection SQL et permet à MySQL de réutiliser le plan d'exécution.

**Trace – version avec `ToList()` trop tôt (page 2)** :

```sql
-- Parameters=[]
SELECT `m`.`Id`, `m`.`GenreId`, `m`.`ImagePath`, `m`.`IsAvailable`, `m`.`Name`, `g`.`Id`, `g`.`Name`
FROM `Movies` AS `m`
INNER JOIN `Genres` AS `g` ON `m`.`GenreId` = `g`.`Id`
```

**Comparaison – exécution différée vs immédiate :**

| | Version correcte | `ToList()` trop tôt |
|---|---|---|
| `WHERE` (disponible + genre) | dans le SQL, exécuté par MySQL | absent : filtré en mémoire C# |
| `ORDER BY` | dans le SQL | absent : trié en mémoire |
| `LIMIT / OFFSET` | dans le SQL | absent : `Skip/Take` en mémoire |
| Paramètres | `@genreId`, `@p` | aucun |
| Lignes transférées | 2 (une page) | **toute la table** `Movies` |
| Résultat affiché | « the notebook » | « the notebook » (identique) |

Tant qu'on enchaîne `Where`, `OrderBy`, `Skip`, `Take` sur un `IQueryable`, EF Core ne fait que **construire** la requête (exécution **différée**) ; tout est traduit en un seul SQL au moment de `ToListAsync()`. Un `ToList()` placé trop tôt déclenche l'exécution **immédiate** : le SQL est figé à ce stade (simple `SELECT` de toute la table), et les opérateurs suivants deviennent du LINQ to Objects exécuté sur le serveur web. Le résultat est le même, mais avec un million de films, la version naïve chargerait un million de lignes en mémoire pour en afficher deux. Règle : n'appeler `ToList`/`ToListAsync` qu'**à la fin** de la requête.

## I.5 – Requêtes LINQ avancées (couche Service)

Règle respectée : toute requête portant une règle métier est écrite dans un **service** (`MovieService` pour CinemaDb, `RentalService` quand les locations sont impliquées). Les repositories n'exposent que `Query()`.

**5. `GetMovieListAsync()` – `Select` (projection).** Renvoie des `MovieListItemVm` (Name, GenreName, IsAvailable) au lieu de l'entité `Movie` : le SQL ne lit que les colonnes utiles et la vue ne manipule jamais l'entité. Pas besoin d'`Include` : `m.Genre.Name` dans le `Select` suffit à générer la jointure.

![Q5](screenshots/i5-q5-projection.png)

**6. `GetMovieCountByGenreAsync()` – `Count`, `OrderByDescending`, `GroupBy`.** Pour inclure les genres sans film, on part des **genres** (`g.Movies.Count()`, sous-requête par genre). La version `GroupBy` sur les **films** (6 bis) perd « comedie » et « science fiction » : un genre sans film n'a aucune ligne à regrouper.

![Q6](screenshots/i5-q6-groupby.png)

<!-- I5-Q6-SQL -->

**7. `SearchAsync(keyword, genreId, onlyAvailable)` – `Where` chaîné sur `IQueryable`.** Chaque filtre renseigné ajoute un `AND` ; rien n'est exécuté avant `ToListAsync()`, d'où un seul SQL contenant uniquement les filtres actifs. `ToLower()` rend la recherche insensible à la casse indépendamment de la collation MySQL (« THE » trouve « the notebook »).

![Q7 casse](screenshots/i5-q7-casse.png)

Trois filtres combinés (mot-clé « o » + romantique + disponibles) : titanic, loué, est exclu.

![Q7 filtres](screenshots/i5-q7-filtres-combines.png)

<!-- I5-Q7-SQL -->

**8. `CanDeleteGenreAsync(genreId)` – `Any` / `All`.** `!Any(m => m.GenreId == id)` (traduit en `EXISTS`, s'arrête au premier film trouvé, contrairement à `Count() == 0`) et `All(m => m.GenreId != id)` sont équivalents. `All` sur un ensemble vide renvoie `true`. Q2-Genre contient un film : non supprimable.

![Q8](screenshots/i5-q8-any-all.png)

**9. `GetLastRentalsAsync(customerId, n)` – `OrderByDescending`, `Take`.** `ORDER BY RentedAt DESC LIMIT n` côté CinemaRentalDb, puis les titres en une requête (`IN`), sans N+1.

![Q9](screenshots/i5-q9-dernieres-locations.png)

**10. `GetMostRentedMoviesAsync(top)` – `GroupBy`, agrégation, `Take`.** Le classement (`GROUP BY MovieId`, `COUNT(*)`, `ORDER BY ... DESC LIMIT top`) est calculé par MySQL dans CinemaRentalDb ; les titres viennent ensuite de CinemaDb en une seule requête.

![Q10](screenshots/i5-q10-plus-loues.png)

<!-- I5-Q10-SQL -->

**11. `GetNeverRentedMoviesAsync()` – `Contains` / `Except`, deux contextes.** Requête 1 : identifiants distincts des films loués (CinemaRentalDb). Requête 2 : `!rentedIds.Contains(m.Id)` traduit en `NOT IN (...)` et filtré par MySQL. La version `Except` donne le même résultat mais charge **tous** les identifiants des deux bases pour faire la différence en mémoire : `Except` entre deux contextes ne peut pas être traduit en SQL.

![Q11](screenshots/i5-q11-jamais-loues.png)

<!-- I5-Q11-SQL -->

**12. `GetAverageRentalsPerCustomerAsync()` – `Average`, `Count`.** « Par client » inclut les clients sans location : on part des **clients** (`c.Rentals.Count()`), soit 4 locations / 3 clients = **1,33**. En partant des locations (`GroupBy(CustomerId)`), le client sans location est ignoré : 4 / 2 = **2**. Le cast en `double?` évite l'exception d'`Average` sur une séquence vide.

![Q12](screenshots/i5-q12-moyenne.png)

## Q4 – Historique des locations sur deux contextes

`Rental` est dans CinemaRentalDb (`RentalDbContext`) et `Movie` dans CinemaDb (`ApplicationDbContext`). Une requête LINQ to Entities est traduite en **un seul SQL**, exécuté sur **une seule connexion** vers **une seule base**. Un `join` entre les deux contextes demanderait un SQL lisant deux bases via deux connexions différentes : EF Core refuse et lève une exception.

![Join entre deux contextes](screenshots/q4-1-join-deux-contextes.png)

**Stratégie en deux requêtes** (`RentalService.GetRentalHistoryAsync`) :
1. Requête 1 (CinemaRentalDb) : les locations du client, triées par date décroissante.
2. On extrait les `MovieId` distincts.
3. Requête 2 (CinemaDb) : tous les titres en une seule fois avec `Where(m => movieIds.Contains(m.Id))`, traduit en `WHERE Id IN (...)`, puis `ToDictionaryAsync`.
4. Jointure **en mémoire** (LINQ to Objects) pour construire les `RentalHistoryItemVm`.

**Risque évité : le N+1.** La version naïve charge le film dans une boucle (`foreach` location → une requête `Movies`) : 1 requête pour les locations + N requêtes pour les films, soit 101 allers-retours pour 100 locations. Notre version fait **toujours 2 requêtes**, quel que soit le nombre de locations.

Version N+1 (à ne pas faire) : une requête `Movies` par location.

![N+1 JSON](screenshots/q4-2-nplusone-json.png)

Trace EF Core (3 locations) : **1 requête `Rentals` + 3 requêtes `Movies`**, une par location.

```sql
-- 1) CinemaRentalDb
SELECT `r`.`Id`, `r`.`CustomerId`, `r`.`MovieId`, `r`.`RentedAt`
FROM `Rentals` AS `r`
WHERE `r`.`CustomerId` = @customerId

-- 2) CinemaDb, répétée pour CHAQUE location (x3)
SELECT `m`.`Id`, `m`.`GenreId`, `m`.`ImagePath`, `m`.`IsAvailable`, `m`.`Name`
FROM `Movies` AS `m`
WHERE `m`.`Id` = @r_MovieId
LIMIT 1
```

Version retenue (`GetRentalHistoryAsync`) : titre du film et date de location.

![Historique JSON](screenshots/q4-3-history-json.png)

Trace EF Core : **exactement 2 requêtes**, quel que soit le nombre de locations. Le `Contains` est traduit en `IN (...)`.

```sql
-- 1) CinemaRentalDb
SELECT `r`.`Id`, `r`.`CustomerId`, `r`.`MovieId`, `r`.`RentedAt`
FROM `Rentals` AS `r`
WHERE `r`.`CustomerId` = @customerId
ORDER BY `r`.`RentedAt` DESC

-- 2) CinemaDb : UNE seule requête pour tous les films
SELECT `m`.`Id`, `m`.`GenreId`, `m`.`ImagePath`, `m`.`IsAvailable`, `m`.`Name`
FROM `Movies` AS `m`
WHERE `m`.`Id` IN (?, ?, ?)
```

| Version | Requêtes pour 3 locations | Pour N locations |
|---|---|---|
| N+1 (boucle) | 4 | N + 1 |
| Deux requêtes (`Contains` → `IN`) | 2 | 2 |

Remarque : comme il n'existe pas de clé étrangère entre les deux bases, une location peut pointer vers un film supprimé du catalogue. Le service le gère en affichant « (film supprimé) » au lieu de planter.

## Q5 – MovieService en singleton : captive dependency

**Rappel des durées de vie :** *transient* = une instance à chaque résolution ; *scoped* = une instance **par requête HTTP** ; *singleton* = une instance **pour toute la vie de l'application**. Le `DbContext` est enregistré *scoped* car il n'est **pas thread-safe** et conserve en mémoire les entités chargées (change tracker) : il faut un contexte neuf par requête, libéré à la fin.

**Expérience 1 :** `AddSingleton<IMovieService, MovieService>()` à la place de `AddScoped`. En environnement *Development*, l'application refuse de démarrer :

```
Unhandled exception. System.AggregateException: Some services are not able to be constructed
(Error while validating the service descriptor 'ServiceType: aspcoreFirstApp.Services.IMovieService
Lifetime: Singleton ImplementationType: aspcoreFirstApp.Services.MovieService':
Cannot consume scoped service 'aspcoreFirstApp.Repositories.IMovieRepository'
from singleton 'aspcoreFirstApp.Services.IMovieService'.)
 ---> System.InvalidOperationException: Cannot consume scoped service
      'aspcoreFirstApp.Repositories.IMovieRepository' from singleton 'aspcoreFirstApp.Services.IMovieService'.
   at Microsoft.Extensions.DependencyInjection.ServiceLookup.CallSiteValidator.VisitCallSite(...)
   at Microsoft.Extensions.DependencyInjection.ServiceProvider.ValidateService(ServiceDescriptor descriptor)
   at Microsoft.AspNetCore.Builder.WebApplicationBuilder.Build()
   at Program.<Main>$(String[] args) in ...\Program.cs:line 61
```

**Explication – captive dependency :**

```
MovieService            (singleton : vit aussi longtemps que l'application)
 └── IMovieRepository   (scoped)
      └── ApplicationDbContext (scoped)
```

Un singleton est construit **une seule fois** : son constructeur reçoit un repository, qui reçoit un `DbContext`. Ces objets à durée de vie courte sont alors **capturés** par l'objet à durée de vie longue et ne sont plus jamais renouvelés : c'est une **dépendance captive**. Règle : un service ne doit jamais dépendre d'un service de durée de vie plus courte que la sienne.

En *Development*, `WebApplication.CreateBuilder` active `ValidateScopes` et `ValidateOnBuild` : le conteneur parcourt tous les enregistrements au `Build()` (ligne 61, `builder.Build()`) et détecte le problème **avant** que l'application ne démarre. On remarque que l'erreur est levée au démarrage, alors que l'erreur de Q1 (générique ouvert) n'apparaissait qu'à la première requête : `ValidateOnBuild` ne peut pas valider les génériques ouverts.

**Conséquences si la validation est désactivée (comportement par défaut en Production) :**
- un **seul `DbContext` partagé** par tous les utilisateurs : deux requêtes simultanées l'utilisent en même temps → `InvalidOperationException: A second operation was started on this context instance before a previous operation completed` ;
- **données périmées** : le change tracker garde les entités des requêtes précédentes ;
- **fuite mémoire** : le contexte n'est jamais libéré et accumule des entités.

<!-- Q5-EXP2 -->

**Solution :** garder `MovieService` en *scoped* (même durée de vie que ses dépendances). Si un singleton a réellement besoin d'un `DbContext` (ex. service d'arrière-plan), il doit injecter `IServiceScopeFactory` et créer un scope à chaque utilisation, ou utiliser `IDbContextFactory<T>`.

## Q6 – Où placer Identity ?

**Choix : un troisième contexte dédié, `AppIdentityDbContext : IdentityDbContext<ApplicationUser>`, dans sa propre base `CinemaIdentityDb`.**

Chaque contexte a une responsabilité unique :

| Contexte | Base | Responsabilité |
|---|---|---|
| `ApplicationDbContext` (catalogue) | CinemaDb | films et genres : ce que l'on loue |
| `RentalDbContext` | CinemaRentalDb | clients, abonnements, locations : l'activité commerciale |
| `AppIdentityDbContext` | CinemaIdentityDb | comptes, mots de passe hachés, rôles, connexions : la **sécurité** |

- **Dans le catalogue ?** Non : les films n'ont aucun lien avec l'authentification. On mélangerait des données publiques (catalogue) et des données sensibles (hachés de mots de passe, jetons), et chaque migration du catalogue embarquerait les ~7 tables `AspNet*`.
- **Dans `RentalDbContext` ?** C'est l'option la plus tentante, car un utilisateur correspond à un client. Mais un compte n'est pas un client : l'administrateur a un compte sans être client, et un client peut exister sans compte (clients saisis en TP2). Hériter `RentalDbContext` de `IdentityDbContext` couplerait le domaine métier au framework de sécurité.
- **Contexte dédié (retenu) :** responsabilité unique, migrations indépendantes (`Migrations/Identity`), droits d'accès séparables (la base des comptes peut être mieux protégée), et Identity peut évoluer (ou être remplacé par un fournisseur externe) sans toucher au métier.

**Contrepartie :** le lien utilisateur ↔ client traverse deux bases. `ApplicationUser.CustomerId` est donc un simple entier **sans clé étrangère** : une contrainte de clé étrangère ne peut référencer qu'une table de la **même base** ; MySQL ne peut pas vérifier qu'un `Customer` d'une autre base existe. La cohérence doit être assurée par le code (voir Q8), et l'incident d'Id réutilisé (partie I.5) montre ce qui arrive quand elle ne l'est pas.

## II.1 – Mise en place d'Identity

- `ApplicationUser : IdentityUser` avec `City` (string, 100 caractères max) et `CustomerId` (`int?`, sans clé étrangère, voir Q6).
- `AppIdentityDbContext : IdentityDbContext<ApplicationUser>` (base CinemaIdentityDb), `base.OnModelCreating(builder)` obligatoire pour générer le modèle des tables `AspNet*`.
- Enregistrement : `AddDefaultIdentity<ApplicationUser>(o => o.SignIn.RequireConfirmedAccount = false).AddRoles<IdentityRole>().AddEntityFrameworkStores<AppIdentityDbContext>()` et `AddRazorPages()`.
- Pipeline : `UseAuthentication()` avant `UseAuthorization()`, puis `MapRazorPages()`.
- Politique de mot de passe via `Configure<IdentityOptions>` : 8 caractères minimum, un chiffre, une majuscule, une minuscule ; e-mail unique.
- Migration dédiée : `dotnet ef migrations add InitialIdentity --context AppIdentityDbContext --output-dir Migrations/Identity`, puis `dotnet ef database update --context AppIdentityDbContext`.

Tables `AspNet*` créées dans CinemaIdentityDb, et colonnes `City` et `CustomerId` dans `AspNetUsers` :

![Tables AspNet et colonne City](screenshots/ii1-tables-aspnet-city.png)

### II.1.8 – Pages Identity scaffoldées et champ City

Les pages d'Identity fournies par `AddDefaultIdentity` sont compilées dans le paquet `Microsoft.AspNetCore.Identity.UI` (Razor Class Library) et ne sont pas modifiables. Le scaffolding copie leur code source dans `Areas/Identity/Pages/Account/` ; une page du projet est prioritaire sur celle du paquet au même chemin :

```
dotnet aspnet-codegenerator identity -dc aspcoreFirstApp.Data.AppIdentityDbContext --files "Account.Register;Account.Login;Account.Logout"
```

`-dc` réutilise le contexte existant (sinon l'outil en crée un nouveau et modifie `Program.cs`), `--files` limite la génération aux trois pages demandées.

Ajout de `City` : propriété `City` dans `InputModel` (`[Required]`, `[StringLength(100)]`), champ « Ville » dans `Register.cshtml`, et `user.City = Input.City` dans `OnPostAsync` **avant** `CreateAsync`. Validation côté serveur et client :

![Ville obligatoire](screenshots/ii1-8-register-ville-obligatoire.png)

Le compte créé a bien sa ville en base ; `CustomerId` reste `NULL` jusqu'à la partie II.2 :

![City en base](screenshots/ii1-8-aspnetusers-city.png)

## Q7 – Inverser `UseAuthentication` et `UseAuthorization`

Les middlewares s'exécutent **dans l'ordre de déclaration** :
- `UseAuthentication()` répond à « **qui êtes-vous ?** » : il lit le cookie `.AspNetCore.Identity.Application` et remplit `HttpContext.User` (nom, rôles) ;
- `UseAuthorization()` répond à « **avez-vous le droit ?** » : il lit `[Authorize]` / `[Authorize(Roles = "Admin")]` et vérifie `HttpContext.User`.

Test avec une action temporaire `[Authorize] Secret()`.

**Ordre normal** (authentification puis autorisation) : connecté, l'accès est accordé.

![Ordre normal](screenshots/q7-1-ordre-normal-acces.png)

**Ordre inversé** (autorisation puis authentification) : bien que connecté, l'utilisateur est redirigé vers `/Identity/Account/Login?ReturnUrl=%2FRepoTest%2FSecret`, alors que le menu affiche « Bonjour … / Déconnexion » sur cette même page.

![Ordre inversé](screenshots/q7-2-ordre-inverse-boucle.png)

**Explication :** l'autorisation s'exécute alors qu'aucun middleware n'a encore lu le cookie : `HttpContext.User` est un utilisateur **anonyme**, donc `[Authorize]` échoue et déclenche un *challenge* (redirection vers Login). La page Login est `[AllowAnonymous]` : elle passe l'autorisation, puis l'authentification s'exécute et remplit `User`, d'où « Bonjour … » dans le menu. Se reconnecter renvoie vers `Secret`, qui renvoie de nouveau vers Login : **boucle de redirection**. Les pages sans `[Authorize]` fonctionnent normalement, ce qui rend l'erreur difficile à repérer.

**Règle :** `UseRouting()` → `UseAuthentication()` → `UseAuthorization()` → mapping des endpoints.

## II.2 / Q8 – Inscription liée au client : deux écritures, deux bases

À l'inscription, deux écritures sont nécessaires : l'`ApplicationUser` dans **CinemaIdentityDb** (`UserManager.CreateAsync`) et le `Customer` dans **CinemaRentalDb**, puis la mise à jour de `ApplicationUser.CustomerId`. Il n'existe **aucune transaction commune** aux deux bases (deux `DbContext`, deux connexions).

**Si la seconde écriture échoue**, l'utilisateur existe et peut se connecter, mais il n'a pas de client : `CustomerId` est `NULL` et il ne pourrait jamais louer. Les deux bases sont incohérentes.

**Stratégie 1 – compensation :** si la création du client échoue, on annule la première écriture (`UserManager.DeleteAsync(user)`) et on affiche une erreur.
- ✔ État final cohérent dans le cas simple.
- ✘ La compensation est elle-même une écriture qui peut échouer (la base est peut-être indisponible) : on retombe dans l'incohérence, sans plus aucun moyen de la corriger.
- ✘ Mauvaise expérience : l'inscription échoue pour une raison qui ne concerne pas le compte.
- ✘ Cas plus subtil : le client est créé mais l'enregistrement de `CustomerId` échoue → client orphelin, et un nouvel essai crée un doublon.

**Stratégie 2 – création paresseuse :** le client n'est pas indispensable pour s'inscrire, seulement pour louer. On le crée à la première opération qui en a besoin.
- ✔ L'inscription ne dépend plus de CinemaRentalDb.
- ✔ L'état se **répare tout seul** : tant que `CustomerId` est `NULL`, chaque location retente la création.
- ✘ Un utilisateur peut exister temporairement sans client (état prévu et géré).

**Choix implémenté – création paresseuse et idempotente (`CustomerService.EnsureCustomerAsync`)**, appelée à deux endroits :
1. à l'inscription (`Register.OnPostAsync`), dans un `try/catch` : en cas d'échec, l'inscription n'est **pas** annulée, l'erreur est journalisée ;
2. avant toute location / « Mes locations » (partie II.5) : filet de sécurité qui répare un compte sans client.

`EnsureCustomerAsync` est **idempotente** (on peut l'appeler plusieurs fois sans effet de bord) :
1. si `CustomerId` pointe vers un client existant → on le renvoie ;
2. sinon, si un client avec le même e-mail existe déjà (création réussie mais lien non enregistré lors d'un essai précédent) → on le **réutilise** (pas de doublon) ;
3. sinon on crée le client (nom = e-mail, abonnement Standard) ;
4. on enregistre `CustomerId` via `UserManager.UpdateAsync`.

C'est plus robuste que la compensation : aucune étape ne laisse d'état impossible à corriger, et chaque nouvel appel converge vers l'état cohérent.

Les comptes créés avant cette étape (`CustomerId = NULL`) sont réparés de la même manière.

**Test 1 – inscription normale (scénario III-3) :** `test2@mail.com` s'inscrit avec la ville Tunis ; un `Customer` n°5 est créé dans CinemaRentalDb (nom = e-mail, abonnement Standard `MembershipTypeId = 1`) et son identifiant est enregistré dans `AspNetUsers.CustomerId`. Les comptes créés avant la partie II.2 ont encore `CustomerId = NULL`.

![AspNetUsers.CustomerId](screenshots/q8-1-aspnetusers-customerid.png)
![Customer créé](screenshots/q8-2-customers-cree.png)

**Test 2 – panne simulée de CinemaRentalDb** (`dotnet user-secrets set "Tp4:SimulerEchecCreationClient" "true"`) : `test3@mail.com` s'inscrit et est connecté normalement, l'inscription n'est **pas** annulée, mais `CustomerId` reste `NULL` et aucun client n'est créé. Le journal signale « Création du client différée ».

![Échec simulé](screenshots/q8-3-echec-simule-customerid-null.png)

**Test 3 – réparation paresseuse :** connecté en `test3@mail.com`, un appel à `EnsureCustomerAsync` (fait automatiquement avant une location en II.5) crée le client manquant n°6 et enregistre le lien : `CustomerId` passe de `null` à `6`.

![Réparation](screenshots/q8-4-reparation-paresseuse.png)

<!-- Q8-TESTS -->

## II.3 – Rôles et compte administrateur (seed)

`IdentitySeeder.SeedAsync` est appelé au démarrage (`Program.cs`, juste après `builder.Build()`, dans un scope car `UserManager` et `RoleManager` sont *scoped*). Il est **idempotent** : il ne crée que ce qui manque, donc un redémarrage ne duplique rien.
1. Rôles `Admin` et `Customer` créés s'ils n'existent pas (noms centralisés dans `Data/Roles.cs`).
2. Compte administrateur créé s'il n'existe pas, puis ajouté au rôle `Admin`. Il n'a pas de `Customer` : un compte n'est pas forcément un client (Q6).
3. Les comptes créés avant l'existence des rôles reçoivent le rôle `Customer` ; les nouvelles inscriptions le reçoivent dans `Register.OnPostAsync`.

![Rôles](screenshots/ii3-roles-utilisateurs.png)

**Mot de passe de l'administrateur hors du code source.** L'e-mail, non sensible, est dans `appsettings.json` (`Admin:Email`). Le mot de passe est lu depuis la configuration :

```csharp
var adminEmail = config["Admin:Email"];        // appsettings.json
var adminPassword = config["Admin:Password"];  // User Secrets (dev) ou variable d'environnement (prod)
```

En développement, il est stocké avec **User Secrets**, dans un fichier `secrets.json` situé **hors du dépôt** (`%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>\`, identifiant déclaré dans le `.csproj`) :

```
dotnet user-secrets set "Admin:Password" "********"
```

`IConfiguration` fusionne les sources dans cet ordre, la dernière l'emportant : `appsettings.json` → `appsettings.Development.json` → User Secrets (en Development uniquement) → variables d'environnement. En production, on utilise la variable d'environnement `Admin__Password` (`__` remplace `:`). Si le mot de passe n'est pas configuré, l'application démarre quand même et journalise un avertissement sans créer l'admin.

Preuve que le mot de passe n'apparaît nulle part dans le dépôt (seule la **clé** de configuration est présente) :

```
$ git grep -n "Admin:Password\|<mot de passe>"
Data/IdentitySeeder.cs:30:   //    développement (dotnet user-secrets set "Admin:Password" "...") ou de la variable
Data/IdentitySeeder.cs:33:   var adminPassword = config["Admin:Password"];
Data/IdentitySeeder.cs:37:   logger.LogWarning("Admin:Email ou Admin:Password non configuré : ...
Data/IdentitySeeder.cs:38:   "Utilisez : dotnet user-secrets set \"Admin:Password\" \"<mot de passe>\"");
```

Les chaînes de connexion MySQL (qui contiennent le mot de passe root) sont stockées de la même façon dans les User Secrets.

## II.4 – Autorisation

| Ressource | Règle | Mise en œuvre |
|---|---|---|
| Liste et détails des films | accès anonyme | `[AllowAnonymous]` sur `Movie.Index`, `Movie.Details` |
| Création, édition, suppression de `Genre` et `Movie` | rôle `Admin` | `[Authorize(Roles = Roles.Admin)]` sur `MovieController` et `GenreController` (la liste des genres reste `[AllowAnonymous]`) |
| Louer un film, Mes locations | utilisateur authentifié | `[Authorize]` sur `RentalController` (partie II.5) |
| Liste des utilisateurs (e-mail, ville) | rôle `Admin` | `[Authorize(Roles = Roles.Admin)]` sur `UserManagementController` |

**Sécurisé par défaut :** l'attribut `Admin` est posé sur **toute la classe** et les actions publiques sont ouvertes explicitement avec `[AllowAnonymous]`. Une action ajoutée plus tard sans attribut est donc protégée, et non publique par oubli. Les boutons « Nouveau / Modifier / Supprimer » et les liens « Clients / Utilisateurs » ne sont affichés qu'à l'admin (`User.IsInRole(Roles.Admin)`), mais ce n'est qu'un confort : la protection réelle est l'attribut sur le contrôleur, car un utilisateur peut taper l'URL directement. La liste des clients ayant loué un film (données personnelles) n'est plus affichée qu'à l'admin.

**UserManagement :** `UserManager.Users` projeté en `UserListItemVm` (e-mail, ville, rôle, n° client — jamais le hachage du mot de passe). Les rôles sont obtenus en **deux requêtes** (`GetUsersInRoleAsync("Admin")` + la liste des utilisateurs) au lieu d'un `GetRolesAsync` par utilisateur (N+1).

**Tests attendus (anonyme / client / admin) :**

| # | Profil | Action | Résultat attendu |
|---|---|---|---|
| 1 | anonyme | `/Movie` | liste affichée, sans boutons Nouveau / Modifier / Supprimer |
| 2 | anonyme | `/Genre/Create` | redirection vers `/Identity/Account/Login?ReturnUrl=%2FGenre%2FCreate` |
| 3 | client (`test2@mail.com`) | `/Genre/Create` | redirection vers `/Identity/Account/AccessDenied?ReturnUrl=%2FGenre%2FCreate` |
| 4 | client | `/UserManagement` | page « Access denied » |
| 5 | admin | `/Genre/Create`, création de « Drame » | genre créé (scénario III-7) |
| 6 | admin | menu Utilisateurs | e-mails, villes et rôles affichés (scénario III-8) |

**Résultats :**

Anonyme : liste des films sans aucun bouton d'administration ni lien « Mes locations » (test 1).

![Anonyme : liste en lecture seule](screenshots/iii1-anonyme-films.png)

Admin : la même page affiche « Nouveau film », « Modifier | Supprimer » et les liens « Clients » / « Utilisateurs » (test 5).

![Admin : actions d'administration visibles](screenshots/ii4-admin-films-boutons.png)

Tests 2 à 4 : voir les captures de Q9 ci-dessous ; test 6 : voir III-8.

## Q9 – Non connecté vs connecté sans le bon rôle

Même action `[Authorize(Roles = "Admin")]` (`/Genre/Create`), deux visiteurs ; observé dans l'onglet *Réseau* des outils de développement (F12, « Preserve log ») :

| Visiteur | Problème | Réponse HTTP observée | Sens HTTP |
|---|---|---|---|
| Non connecté | non **authentifié** : « qui êtes-vous ? » | **302 Found**, `Location: /Identity/Account/Login?ReturnUrl=%2FGenre%2FCreate` | **401 Unauthorized** (challenge) |
| Connecté sans le rôle Admin | non **autorisé** : « je sais qui vous êtes, mais vous n'avez pas le droit » | **302 Found**, `Location: /Identity/Account/AccessDenied?ReturnUrl=%2FGenre%2FCreate` | **403 Forbidden** (forbid) |

Le middleware d'autorisation appelle `ChallengeAsync` dans le premier cas et `ForbidAsync` dans le second. Le schéma d'authentification par **cookie** d'Identity transforme ces deux résultats en **redirections** (302) vers `LoginPath` et `AccessDeniedPath`, car un navigateur est mieux servi par une page que par un code d'erreur brut. Le `ReturnUrl` permet de revenir à la page demandée après connexion ; il n'a pas d'utilité pour l'accès refusé, puisque se reconnecter avec le même compte ne changerait rien. Une API authentifiée par jeton (JWT) renverrait directement **401** et **403**.

**Observé :**

1. Anonyme → `/Genre/Create` : la requête `Create` répond **302**, suivie de `Login?ReturnUrl=%2FGenre%2FCreate` en 200 (challenge).

![Anonyme : 302 vers Login](screenshots/iii2-q9-anonyme-302-login.png)

2. Connecté en client (test2) → `/UserManagement` (même règle `Admin`) : la requête répond **302**, suivie de `AccessDenied?ReturnUrl=%2FUserManagement` en 200 et de la page « Access denied » (forbid). L'utilisateur reste connecté (« Bonjour test2@mail.com »).

![Client : 302 vers AccessDenied](screenshots/iii6-q9-client-302-accessdenied.png)

## II.5 – Louer un film et « Mes locations »

`RentalController` (`[Authorize]`, aucun DbContext) : il récupère l'utilisateur via `UserManager.GetUserId(User)`, garantit son `Customer` (`EnsureCustomerAsync`, création paresseuse de Q8) et délègue à `IRentalService`.

- `POST /Rental/Louer/{movieId}` (`[ValidateAntiForgeryToken]`) : en cas de succès, redirection vers *Mes locations* ; en cas d'échec, retour sur la fiche du film avec le message métier (« Vous louez déjà ce film. », « Ce film est déjà loué par un autre client. »).
- `GET /Rental/MesLocations` : l'identifiant du client vient du cookie, **jamais** de l'URL, donc on ne voit que ses propres locations.
- Fiche film : bouton « Louer ce film » si connecté et disponible, lien « Connectez-vous pour louer » sinon ; lien « Mes locations » dans le menu dès qu'on est connecté.

**Tests réalisés (scénarios III-4 et III-5) :**

1. Un client connecté loue « 500 days of summer » : redirection vers *Mes locations* avec le message de succès ; seule sa location apparaît.

![Première location](screenshots/ii5-1-premiere-location.png)

2. Il loue ensuite « how to lose a guy in 10 days » : la liste contient ses deux locations, triées de la plus récente à la plus ancienne.

![Deuxième location](screenshots/ii5-3-deuxieme-location.png)

3. Un autre client (test2) ouvre ce même film : il est marqué « Non (loué) », le bouton *Louer* est remplacé par le badge « Indisponible », et la liste des loueurs n'est pas visible (réservée à l'admin).

![Film indisponible pour un autre client](screenshots/ii5-2-film-indisponible.png)

## Q10 – Deux clients louent le même film en même temps

**Le problème.** Sans protection, les deux requêtes lisent `IsAvailable = true`, passent toutes les deux la vérification, puis écrivent chacune une location : le film est loué deux fois (condition de course *check-then-act*).

**La solution retenue.** `Movie.IsAvailable` porte `[ConcurrencyCheck]`. Le service **réserve d'abord le film** dans CinemaDb, puis crée la location dans CinemaRentalDb :

```sql
UPDATE `Movies` SET `IsAvailable` = 0
WHERE `Id` = @p0 AND `IsAvailable` = 1;   -- la valeur lue sert de jeton
```

La première requête met la ligne à jour (1 ligne affectée). La seconde trouve `IsAvailable = 0`, donc **0 ligne affectée** : EF Core lève `DbUpdateConcurrencyException`, que le service traduit en « Ce film vient d'être loué par un autre client ». Aucune location n'est écrite pour le perdant.

**Pourquoi réserver d'abord ?** Les deux bases n'ont pas de transaction commune. Si l'on écrivait d'abord la location, le perdant aurait déjà une ligne dans `Rentals` qu'il faudrait supprimer (compensation), avec un risque de rester incohérent si la suppression échoue. En réservant d'abord, c'est la base qui tranche de façon atomique ; si l'écriture de la location échoue ensuite, on remet simplement `IsAvailable = true`.

**Test.** On élargit la fenêtre entre la lecture et l'écriture :

```
dotnet user-secrets set "Tp4:DelaiLocationMs" "5000"
```

Deux navigateurs (ou une fenêtre normale + une privée) connectés avec deux comptes clients différents, même film disponible, clic sur « Louer » dans les deux en moins de 5 s. Attendu : le premier arrive sur *Mes locations*, le second revient sur la fiche avec le message de concurrence ; une seule ligne dans `Rentals`. Ensuite : `dotnet user-secrets remove "Tp4:DelaiLocationMs"`.

**Résultat obtenu.** Avec `Tp4:DelaiLocationMs = 5000`, deux clients (fenêtre normale et fenêtre privée, test2) ouvrent le film « test1 » (Id 11), affiché **disponible** des deux côtés, et cliquent sur *Louer* à quelques secondes d'intervalle :

![Deux clients, même film disponible](screenshots/q10-1-deux-onglets.png)

Le premier obtient sa location (n° 8 dans *Mes locations*) ; le second, qui avait pourtant passé la vérification de disponibilité, revient sur la fiche avec « Ce film vient d'être loué par un autre client » : son `UPDATE ... WHERE IsAvailable = 1` a affecté 0 ligne, d'où la `DbUpdateConcurrencyException`. Aucune location n'a été créée pour lui.

![Le second client reçoit le message de concurrence](screenshots/q10-2-concurrence.png)

## Q11 – Changer l'identifiant dans l'URL : `/Rental/Details/{id}`

**La faille (IDOR, *Insecure Direct Object Reference*, catégorie OWASP « Broken Access Control »).** La version naïve charge la location par son seul identifiant :

```csharp
var rental = await _rentalService.GetRentalUnsafeAsync(id);   // WHERE Id = @id
```

Être connecté suffit alors : un client qui remplace `/Rental/Details/12` par `/Rental/Details/11` lit la location d'un autre client. `[Authorize]` vérifie *qui* on est, pas *à qui* appartient la ressource.

**La correction.** Le contrôle de propriété est fait dans la requête du service :

```csharp
_rentals.Query().Where(r => r.Id == rentalId && r.CustomerId == customerId)
```

avec un `customerId` issu de l'utilisateur connecté (cookie), jamais d'un paramètre. Si rien n'est trouvé, le contrôleur renvoie **404** et non 403 : une 403 confirmerait que la location n'existe pas pour nous mais existe bien, et permettrait d'énumérer les identifiants.

**Test.** Location n° 8 = film « test1 », appartenant au client n° 7. On se connecte avec un **autre** compte (test@mail.com) et on tape directement `/Rental/Details/8`.

1. Version vulnérable (`GetRentalUnsafeAsync`) : la location d'un autre client s'affiche, numéro de client compris.

![IDOR : lecture de la location d'un autre client](screenshots/q11-1-idor-vulnerable.png)

2. Version corrigée (`GetRentalForCustomerAsync`) : même URL, même utilisateur → **HTTP 404**. Le propriétaire, lui, voit toujours sa location depuis *Mes locations*.

![Correction : 404](screenshots/q11-2-corrige-404.png)

La version vulnérable n'a servi qu'à la démonstration et n'a jamais été commitée : le dépôt contient uniquement la version avec contrôle de propriété.

## Partie III – Scénario de bout en bout

Application lancée telle qu'elle est livrée (aucun code de test actif, `Tp4:DelaiLocationMs` et `Tp4:SimulerEchecCreationClient` désactivés).

| # | Profil | Action | Résultat attendu | Obtenu |
|---|---|---|---|---|
| III-1 | anonyme | ouvrir `/Movie`, puis la fiche d'un film | liste visible ; pas de Nouveau / Modifier / Supprimer ; pas de lien « Mes locations » ; « Connectez-vous pour louer ce film » | ✅ |
| III-2 | anonyme | cliquer « Connectez-vous pour louer », ou taper `/Rental/MesLocations` | redirection vers la page de connexion avec `ReturnUrl` | ✅ (302 → Login) |
| III-3 | nouveau visiteur | s'inscrire avec une ville | compte créé, rôle Customer, `Customer` créé et `CustomerId` renseigné (voir Q8) | ✅ voir II.2 |
| III-4 | client | louer un film disponible | redirection vers « Mes locations », la location y figure | ✅ voir II.5 |
| III-5 | autre client | ouvrir / louer le même film | « Indisponible » ; en cas de clic simultané, message de concurrence | ✅ voir II.5 et Q10 |
| III-6 | client | taper `/Genre/Create` et `/UserManagement` | page « Access denied » (302 vers AccessDenied, voir Q9) | ✅ |
| III-7 | admin | créer le genre « Drame » | genre créé, visible dans la liste | ✅ accès admin à la gestion des genres |
| III-8 | admin | menu « Utilisateurs » | e-mails, villes, rôles et n° client de tous les comptes | ✅ |

Captures III-1, III-2 et III-6 : voir II.4 et Q9 ci-dessus.

**III-8 – Liste des utilisateurs (admin)** : 5 comptes ; l'admin n'a ni ville ni client, chaque Customer a son n° client (le compte sans ville a été créé avant l'ajout du champ City en II.1.8). L'adresse personnelle est masquée.

![Utilisateurs](screenshots/iii8-utilisateurs.png)

**III-7 – Gestion des genres (admin)** : connecté en admin, la page Genres affiche le bouton « Nouveau genre » (absent pour un client ou un visiteur), qui mène au formulaire `/Genre/Create` protégé par `[Authorize(Roles = Roles.Admin)]`.

![Genres côté admin](screenshots/iii7-admin-genres.png)

## Ce qui n'a pas marché et comment je l'ai résolu

- **Q2 – `Q2-Film` présent avant le test :** Chrome pré-charge les URL suggérées dans la barre d'adresse et avait appelé `/RepoTest/Save?save=true` en arrière-plan. Résolu en supprimant les lignes de test et en refaisant le test en tapant les URL complètes. Leçon : une action qui modifie des données ne doit jamais être un GET.
- **Q3 – `IActionResult` introuvable dans `MovieRepository.cs` :** l'action de test avait été collée dans le repository au lieu du contrôleur. Un repository ne renvoie jamais de réponse HTTP ; l'action a été déplacée dans `RepoTestController`.
- **Q4 – erreurs de compilation dans `RepoTestController` :** `AsNoTracking`/`ToListAsync` introuvables faute de `using Microsoft.EntityFrameworkCore;` (C# choisissait le mauvais `ToListAsync`, celui d'`AsyncEnumerable`), et champ `_rentalService` non déclaré. Corrigé en ajoutant la directive et le paramètre du constructeur.
- **Q4 – titres `null` / « (film supprimé) » :** les anciennes locations pointaient vers des films supprimés (Id 1 et 8). Sans clé étrangère entre les deux bases, rien n'empêche ces orphelins. Résolu en louant un film existant pour le test.
- **I.5 – un film créé aujourd'hui apparaît « loué hier » :** la location n°3 (`MovieId = 8`, 23/11) concernait un ancien film supprimé depuis (affiché « (film supprimé) » en Q4). Le nouveau film « how to lose a guy in 10 days » a reçu **le même Id 8** : selon la version de MySQL/MariaDB, le compteur `AUTO_INCREMENT` est recalculé à `MAX(Id) + 1` au redémarrage du serveur, donc un Id libéré par une suppression peut être réattribué. Comme il n'y a **aucune clé étrangère entre CinemaRentalDb et CinemaDb**, rien n'empêche la suppression d'un film loué, et l'ancienne location se retrouve silencieusement rattachée au nouveau film. C'est pire qu'une référence orpheline : la donnée est fausse sans erreur visible. Protections possibles : interdire dans le service la suppression d'un film ayant des locations (règle métier vérifiée sur les deux bases), suppression logique (`IsDeleted`) au lieu de `DELETE`, identifiants `Guid` jamais réutilisés, ou copie du titre dans `Rental` au moment de la location.

  **Solution implémentée :** `MovieService.CanDeleteMovieAsync` vérifie dans CinemaRentalDb (`Any` → `EXISTS`) qu'aucune location ne référence le film, et `DeleteMovieAsync` refuse la suppression sinon. Le contrôleur n'appelle plus le `DbContext` ; la page de confirmation affiche un avertissement et désactive le bouton. La vraie protection reste côté service (un POST envoyé sans passer par la page est aussi refusé).

  ![Suppression d'un film loué refusée](screenshots/integrite-suppression-film-loue.png)

- **II.1 – migration Identity impossible (`Unable to resolve IReviewRepository` / `DbContextOptions<AppIdentityDbContext>`) :** le `Program.cs` local, modifié pour les expériences de Q5, n'avait pas été mis à jour par `git pull`. Résolu en annulant les modifications locales (`git checkout -- Program.cs`) puis en récupérant la version du dépôt.
- **II.1 – `Access denied for user 'root'@'localhost' (using password: NO)` :** la nouvelle chaîne `IdentityConnection` ne contenait pas le mot de passe MySQL. Résolu en plaçant les chaînes de connexion complètes dans les **User Secrets** (`dotnet user-secrets set "ConnectionStrings:IdentityConnection" ...`), stockés hors du dépôt, plutôt que dans `appsettings.json` versionné.
- **II.1 – avertissement NU1902 :** `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.13 présentait une vulnérabilité connue (GHSA-47j5-f64q-w7xc). Mise à jour en 10.0.16, avec les paquets EF Core alignés sur la même version.
- **Q11 – erreur de compilation pendant la démonstration :** en décommentant la ligne vulnérable sans commenter la ligne corrigée, la variable `rental` était déclarée deux fois (CS0128). Il faut garder une seule des deux lignes actives ; seule la version corrigée est commitée.
- **Q8 – `NullReferenceException` sur `_userManager` dans le contrôleur de test :** les paramètres du constructeur portaient le même nom que les champs (`_userManager = _userManager;`), si bien que le paramètre était affecté à lui-même et que le champ restait `null`. Corrigé en nommant les paramètres sans soulignement (`_userManager = userManager;`).
