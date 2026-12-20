using aspcoreFirstApp.Models;
using aspcoreFirstApp.Models.VM;
using Microsoft.AspNetCore.Mvc;

namespace aspcoreFirstApp.Controllers;

public class MovieController : Controller
{
    private static readonly List<Movie> Movies =
    [
        new() { Id = 1, Name = "Movie 1" },
        new() { Id = 2, Name = "Movie 2" },
        new() { Id = 3, Name = "Movie 3" },
        new() { Id = 4, Name = "Movie 4" }
    ];

    private static readonly List<Customer> Customers =
    [
        new() { Id = 1, Name = "Alice" },
        new() { Id = 2, Name = "Bob" },
        new() { Id = 3, Name = "Charlie" }
    ];

    [HttpGet("Movie")]
    [HttpGet("Movie/Index")]
    public IActionResult Index() => View(Movies);

    [HttpGet("Movie/Edit/{id:int}")]
    public IActionResult Edit(int id) => Content($"Test Id {id}");

    [HttpGet("Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}")]
    public IActionResult ByRelease(int year, int? month)
    {
        return month is null
            ? Content($"Films sortis en {year}")
            : Content($"Films sortis le {month:D2}/{year}");
    }

    [HttpGet("Movie/CustomerDetails/{id:int}")]
    public IActionResult CustomerDetails(int id)
    {
        var customer = Customers.FirstOrDefault(c => c.Id == id);
        return Content(customer?.Name ?? "Client introuvable");
    }

    [HttpGet("Movie/Details/{id:int}")]
    public IActionResult Details(int id)
    {
        var movie = Movies.FirstOrDefault(m => m.Id == id);
        if (movie is null)
            return NotFound();

        return View(new MovieCustomerViewModel
        {
            Movie = movie,
            Customers = Customers
        });
    }
}
