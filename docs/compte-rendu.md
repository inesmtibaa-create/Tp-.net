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

## Ce qui n'a pas marché et comment je l'ai résolu

- **Q2 – `Q2-Film` présent avant le test :** Chrome pré-charge les URL suggérées dans la barre d'adresse et avait appelé `/RepoTest/Save?save=true` en arrière-plan. Résolu en supprimant les lignes de test et en refaisant le test en tapant les URL complètes. Leçon : une action qui modifie des données ne doit jamais être un GET.
