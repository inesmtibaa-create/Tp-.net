using aspcoreFirstApp.Data;
using aspcoreFirstApp.Models;
using aspcoreFirstApp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace aspcoreFirstApp.Controllers;

// II.4 - Liste des utilisateurs (e-mail, ville) : réservée au rôle Admin
[Authorize(Roles = Roles.Admin)]
public class UserManagementController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;

    public UserManagementController(UserManager<ApplicationUser> userManager) => _userManager = userManager;

    public async Task<IActionResult> Index()
    {
        // Deux requêtes au total (pas de GetRolesAsync par utilisateur = pas de N+1)
        var adminIds = (await _userManager.GetUsersInRoleAsync(Roles.Admin))
            .Select(u => u.Id)
            .ToHashSet();

        var users = await _userManager.Users
            .AsNoTracking()
            .OrderBy(u => u.Email)
            .Select(u => new { u.Id, u.Email, u.City, u.CustomerId })
            .ToListAsync();

        var model = users.Select(u => new UserListItemVm
        {
            Email = u.Email ?? "",
            City = u.City,
            CustomerId = u.CustomerId,
            Role = adminIds.Contains(u.Id) ? Roles.Admin : Roles.Customer
        }).ToList();

        return View(model);
    }
}
