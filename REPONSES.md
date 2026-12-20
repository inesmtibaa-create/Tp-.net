# Réponses TP1 – ASP.NET Core MVC et routage

## Q1 – Route `Movie/released/2020/03`

Le routage conventionnel est déclaré dans `Program.cs` avant la route `default`.

```csharp
app.MapControllerRoute(
    name: "byRelease",
    pattern: "Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}",
    defaults: new { controller = "Movie", action = "ByRelease" });
```

Le routage par attributs est déclaré directement sur l'action :

```csharp
[HttpGet("Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}")]
public IActionResult ByRelease(int year, int? month)
```

## Q2 – Mois optionnel

`/Movie/released/2020` correspond à la route avec `{month?}`. Le mois vaut `null` dans l'action.
Sans `?`, le segment est obligatoire et la requête retourne 404.

## Q3 – Contraintes

`year` doit être un entier de quatre chiffres avec `int:length(4)`.
`month` doit être un entier compris entre 1 et 12 avec `int:range(1,12)`.

## Q4 – Routage par attributs

`app.MapControllers()` inscrit les routes définies par attributs.
`app.MapControllerRoute()` inscrit la route conventionnelle et peut aussi faire fonctionner les routes par attributs dans une application MVC.

- Attributs : meilleure granularité, URL proche de l'action, pratique pour les API.
- Conventionnel : règle centralisée, lisible pour un site MVC, mais moins flexible pour des cas particuliers.

## Q5 – ViewModel

Une vue Razor ne possède qu'un seul `@model`. On ne peut pas déclarer simultanément
`@model Movie` et `@model List<Customer>`.
`MovieCustomerViewModel` regroupe les deux objets dans un seul modèle fortement typé.

## Q6 – Recherche d'un client

`CustomerDetails(int id)` recherche le client dans la liste statique.
L'identifiant 2 retourne `Bob`; un identifiant absent retourne `Client introuvable`.

## Q7 – Interfaces Razor

`Views/Movie/Index.cshtml` affiche la liste centrée dans un tableau.
`Views/Movie/Details.cshtml` affiche les informations du film et les clients dans une mise en page alignée.
