using aspcoreFirstApp.Data;
using aspcoreFirstApp.Models;
using aspcoreFirstApp.Models.VM;
using aspcoreFirstApp.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Controllers
{
    // II.4 : par défaut, tout le contrôleur est réservé à l'Admin (création, édition, suppression...).
    // Les actions publiques sont ouvertes explicitement avec [AllowAnonymous].
    [Authorize(Roles = Roles.Admin)]
    public class MovieController : Controller
    {
        private readonly ApplicationDbContext _db;      
        private readonly RentalDbContext _rentalDb;     
        private readonly ReviewService _reviews;         
        private readonly IRentalService _rentalService;
        private readonly IMovieService _movieService;
        private readonly IWebHostEnvironment _environment;

        public MovieController(ApplicationDbContext db, RentalDbContext rentalDb,
            ReviewService reviews, IRentalService rentalService,
            IMovieService movieService, IWebHostEnvironment environment)
        {
            _db = db;
            _rentalDb = rentalDb;
            _reviews = reviews;
            _rentalService = rentalService;
            _movieService = movieService;
            _environment = environment;
        }

       
        [AllowAnonymous]   // II.4 : liste des films accessible à tous
        [HttpGet("Movie")]
        [HttpGet("Movie/Index")]
        public async Task<IActionResult> Index(string? sortOrder, int page = 1, int pageSize = 5)
        {
            if (pageSize < 1) pageSize = 5;
            if (page < 1) page = 1;

            // Include : jointure pour charger le genre de chaque film
            IQueryable<Movie> query = _db.Movies.AsNoTracking().Include(m => m.Genre);

            query = sortOrder switch
            {
                "id_desc"    => query.OrderByDescending(m => m.Id),
                "name"       => query.OrderBy(m => m.Name),
                "name_desc"  => query.OrderByDescending(m => m.Name),
                "genre"      => query.OrderBy(m => m.Genre!.Name).ThenBy(m => m.Name),
                "genre_desc" => query.OrderByDescending(m => m.Genre!.Name).ThenBy(m => m.Name),
                _            => query.OrderBy(m => m.Id),
            };

            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
            if (page > totalPages) page = totalPages;

            // Skip/Take sont traduits en LIMIT/OFFSET dans le SQL envoyé
            var movies = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            return View(new MovieIndexViewModel
            {
                Movies = movies,
                SortOrder = sortOrder,
                Page = page,
                PageSize = pageSize,
                TotalCount = total
            });
        }

        
        [AllowAnonymous]   // II.4 : détails accessibles à tous
        public async Task<IActionResult> Details(int id)
        {
            var movie = await _db.Movies.AsNoTracking()
                                        .Include(m => m.Genre)
                                        .FirstOrDefaultAsync(m => m.Id == id);
            if (movie == null)
                return NotFound("Film introuvable.");

            var renters = await _rentalDb.Customers.AsNoTracking()
                                         .Where(c => _rentalDb.Rentals.Any(r => r.MovieId == id && r.CustomerId == c.Id))
                                         .ToListAsync();

            var vm = new MovieDetailsViewModel
            {
                Movie = movie,
                Customers = renters,
                AllCustomers = await _rentalDb.Customers.AsNoTracking().OrderBy(c => c.Name).ToListAsync()
            };

            try
            {
                vm.Reviews = await _reviews.GetByMovieAsync(id);
                vm.AverageRating = await _reviews.GetAverageRatingAsync(id);
            }
            catch (TimeoutException)
            {
                vm.ReviewsAvailable = false; // MongoDB non démarré
            }

            return View(vm);
        }

        // ================= CREATE =================
        public IActionResult Create()
        {
            LoadGenres();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,GenreId")] Movie movie,
            IFormFile? imageFile)
        {
            if (!ModelState.IsValid)
            {
                LoadGenres(movie.GenreId);
                return View(movie);
            }

            if (imageFile is not null && imageFile.Length > 0)
            {
                var extension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();
                var allowedExtensions = new HashSet<string> { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
                var allowedContentTypes = new HashSet<string>
                {
                    "image/jpeg", "image/png", "image/gif", "image/webp"
                };

                if (!allowedExtensions.Contains(extension) ||
                    !allowedContentTypes.Contains(imageFile.ContentType.ToLowerInvariant()) ||
                    imageFile.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError("imageFile",
                        "Choisissez une image JPG, PNG, GIF ou WEBP de 5 Mo maximum.");
                    LoadGenres(movie.GenreId);
                    return View(movie);
                }

                var fileName = $"{Guid.NewGuid()}{extension}";
                var directory = Path.Combine(_environment.WebRootPath, "images", "movies");
                var filePath = Path.Combine(directory, fileName);

                Directory.CreateDirectory(directory);
                await using var stream = new FileStream(filePath, FileMode.Create);
                await imageFile.CopyToAsync(stream);
                movie.ImagePath = $"/images/movies/{fileName}";
            }

            movie.IsAvailable = true;
            _db.Movies.Add(movie);

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                if (movie.ImagePath is not null)
                {
                    var savedPath = Path.Combine(_environment.WebRootPath,
                        movie.ImagePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                    if (System.IO.File.Exists(savedPath))
                        System.IO.File.Delete(savedPath);
                }
                throw;
            }

            return RedirectToAction(nameof(Index));
        }

        
        [HttpGet("Movie/Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var movie = await _db.Movies.FindAsync(id);
            if (movie == null) return NotFound();

            LoadGenres(movie.GenreId);
            return View(movie);
        }

        [HttpPost("Movie/Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,GenreId,IsAvailable")] Movie movie)
        {
            if (id != movie.Id) return NotFound();

            if (!ModelState.IsValid)
            {
                LoadGenres(movie.GenreId);
                return View(movie);
            }

            try
            {
                _db.Update(movie);              // état Modified -> UPDATE
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _db.Movies.AnyAsync(m => m.Id == id)) return NotFound();
                throw;
            }
            return RedirectToAction(nameof(Index));
        }

        // ================= DELETE =================
        // GET : page de confirmation
        public async Task<IActionResult> Delete(int id)
        {
            var movie = await _db.Movies.AsNoTracking()
                                        .Include(m => m.Genre)
                                        .FirstOrDefaultAsync(m => m.Id == id);
            if (movie == null) return NotFound();
            // Prévenir l'utilisateur dès la page de confirmation
            ViewBag.CanDelete = await _movieService.CanDeleteMovieAsync(id);
            return View(movie);
        }

        // POST : suppression effective
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            // La règle "pas de suppression d'un film loué" est appliquée par le service
            // (même si quelqu'un envoie le POST sans passer par la page de confirmation).
            var result = await _movieService.DeleteMovieAsync(id);
            if (!result.Success)
            {
                TempData["DeleteError"] = result.Error;
                return RedirectToAction(nameof(Delete), new { id });
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Rent(int id, int customerId)
        {
            var result = await _rentalService.RentAsync(id, customerId);
            if (!result.Success)
                TempData["RentError"] = result.Error;
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Return(int id)
        {
            var movie = await _db.Movies.FindAsync(id);
            if (movie == null) return NotFound();
            movie.IsAvailable = true;
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // II.4 : un avis nécessite d'être connecté (n'importe quel rôle)
        [Authorize]
        public async Task<IActionResult> AddReview(int id, string author, int? rating,
            string? comment, string? tags, bool? spoiler, string? language)
        {
            if (string.IsNullOrWhiteSpace(author))
                return RedirectToAction(nameof(Details), new { id });

            var review = new Review
            {
                MovieId = id,
                Author = author.Trim(),
                Rating = rating is >= 1 and <= 5 ? rating : null,
                Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
                Tags = string.IsNullOrWhiteSpace(tags)
                    ? null
                    : tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                Spoiler = spoiler,
                Language = string.IsNullOrWhiteSpace(language) ? null : language.Trim()
            };

            await _reviews.CreateAsync(review); 
            return RedirectToAction(nameof(Details), new { id });
        }

        
        [AllowAnonymous]
        [HttpGet("Movie/released/{year:int:length(4)}/{month:int:range(1,12)?}")]
        public IActionResult ByRelease(int year, int? month)
        {
            if (month is null)
                return Content($"Films sortis en {year}");
            return Content($"Films sortis le {month:D2}/{year}");
        }

        // TP1 Q6 : /Movie/CustomerDetails/2 (clients désormais lus dans la base de location)
        public async Task<IActionResult> CustomerDetails(int id)
        {
            var customer = await _rentalDb.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
            if (customer == null)
                return Content("Client introuvable");
            return Content(customer.Name);
        }

        private void LoadGenres(object? selected = null)
        {
            ViewBag.GenreId = new SelectList(_db.Genres.AsNoTracking().OrderBy(g => g.Name).ToList(),
                                             "Id", "Name", selected);
        }
    }
}
