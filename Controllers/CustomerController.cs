using aspcoreFirstApp.Data;
using aspcoreFirstApp.Models;
using aspcoreFirstApp.Models.VM;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Controllers;

// II.4 : la liste des clients (données personnelles) est réservée à l'Admin
[Authorize(Roles = Roles.Admin)]
public class CustomerController : Controller
{
    private readonly RentalDbContext _db;

    public CustomerController(RentalDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var includeQuery = _db.Customers
            .AsNoTracking()
            .Include(c => c.MembershipType)
            .OrderBy(c => c.Name);

        var projectionQuery = _db.Customers
            .AsNoTracking()
            .Select(c => new CustomerIndexViewModel
            {
                Name = c.Name,
                Email = c.Email,
                MembershipTypeName = c.MembershipType!.Name,
                DiscountPercent = c.MembershipType.DiscountPercent
            })
            .OrderBy(c => c.Name);

        ViewBag.SqlInclude = includeQuery.ToQueryString();
        ViewBag.SqlProjection = projectionQuery.ToQueryString();

        return View(await projectionQuery.ToListAsync());
    }

    public IActionResult Create()
    {
        LoadMemberships();
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Customer customer)
    {
        if (!ModelState.IsValid)
        {
            LoadMemberships();
            ViewBag.Errors = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .ToList();
            return View(customer);
        }

        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private void LoadMemberships()
    {
        ViewBag.Memberships = _db.MembershipTypes
            .AsNoTracking()
            .Select(m => new SelectListItem
            {
                Text = m.Name,
                Value = m.Id.ToString()
            })
            .ToList();
    }
}
