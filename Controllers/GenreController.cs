using aspcoreFirstApp.Data;
using aspcoreFirstApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Controllers
{
    // II.4 : création / édition / suppression de genre réservées à l'Admin
    [Authorize(Roles = Roles.Admin)]
    public class GenreController : Controller
    {
        private readonly ApplicationDbContext _db;

        // Le contexte est injecté explicitement par le conteneur de services
        public GenreController(ApplicationDbContext db) => _db = db;

        [AllowAnonymous]   // la liste des genres reste publique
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
