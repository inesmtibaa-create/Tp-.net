using aspcoreFirstApp.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Controllers
{
    public class GenreController : Controller
    {
        private readonly ApplicationDbContext _db;

        // Le contexte est injecté explicitement par le conteneur de services
        public GenreController(ApplicationDbContext db) => _db = db;

        public async Task<IActionResult> Index()
            => View(await _db.Genres.AsNoTracking().ToListAsync());

        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]             
        public async Task<IActionResult> Create([Bind("Name")] Genre genre) // [Bind] : anti sur-postage
        {
            if (!ModelState.IsValid) return View(genre);

            _db.Genres.Add(genre);
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
    }
}
