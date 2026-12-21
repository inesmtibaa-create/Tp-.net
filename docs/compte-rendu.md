# TP4 – Compte rendu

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

## Ce qui n'a pas marché et comment je l'ai résolu

- **Q2 – `Q2-Film` présent avant le test :** Chrome pré-charge les URL suggérées dans la barre d'adresse et avait appelé `/RepoTest/Save?save=true` en arrière-plan. Résolu en supprimant les lignes de test et en refaisant le test en tapant les URL complètes. Leçon : une action qui modifie des données ne doit jamais être un GET.
- **Q3 – `IActionResult` introuvable dans `MovieRepository.cs` :** l'action de test avait été collée dans le repository au lieu du contrôleur. Un repository ne renvoie jamais de réponse HTTP ; l'action a été déplacée dans `RepoTestController`.
- **Q4 – erreurs de compilation dans `RepoTestController` :** `AsNoTracking`/`ToListAsync` introuvables faute de `using Microsoft.EntityFrameworkCore;` (C# choisissait le mauvais `ToListAsync`, celui d'`AsyncEnumerable`), et champ `_rentalService` non déclaré. Corrigé en ajoutant la directive et le paramètre du constructeur.
- **Q4 – titres `null` / « (film supprimé) » :** les anciennes locations pointaient vers des films supprimés (Id 1 et 8). Sans clé étrangère entre les deux bases, rien n'empêche ces orphelins. Résolu en louant un film existant pour le test.
