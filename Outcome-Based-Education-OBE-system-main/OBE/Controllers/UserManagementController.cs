using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.UI;

namespace OBE.Controllers
{
    // Users & roles: read-only list for administrators. Role changes use the existing POST /User/SetRole
    // (AdminOnly, rejects invalid roles and self-change); nothing here writes data.
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public class UserManagementController : Controller
    {
        private readonly AppDbContext _db;

        public UserManagementController(AppDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var users = _db.Users.AsNoTracking()
                .OrderBy(u => u.NameEn)
                .Select(u => new UserRow
                {
                    Id = u.Id,
                    NameEn = u.NameEn,
                    NameAr = u.NameAr,
                    Email = u.Email,
                    Role = u.Role,
                    IsActive = u.IsActive != false,
                    ProgramCode = u.Program != null ? u.Program.Code : null,
                    CreatedAt = u.CreatedAt
                })
                .ToList()
                // Same mapping as sign-in: unknown or empty roles are treated as Instructor.
                .Select(u => new UserRow
                {
                    Id = u.Id, NameEn = u.NameEn, NameAr = u.NameAr, Email = u.Email,
                    Role = AppRoles.Normalize(u.Role), IsActive = u.IsActive,
                    ProgramCode = u.ProgramCode, CreatedAt = u.CreatedAt
                })
                .ToList();
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId);
            return View(new UserManagementViewModel { Users = users, CurrentUserId = currentUserId });
        }
    }
}
