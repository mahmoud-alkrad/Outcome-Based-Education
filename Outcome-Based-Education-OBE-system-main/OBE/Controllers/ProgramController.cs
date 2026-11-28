using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Security;
using OBE.Validation;

namespace OBE.Controllers
{
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class ProgramController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<ProgramController> _logger;
        public ProgramController(AppDbContext db, ILogger<ProgramController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // OBE-15: one rule for create and edit. Returns an error response, or null when the input is valid.
        private IActionResult? ValidateProgram(string code, string NameEn, string NameAr, bool? isActive)
        {
            if (InputValidation.AnyBlank(code, NameEn, NameAr) || !isActive.HasValue)
            {
                return BadRequest("Invalid input");
            }
            if (InputValidation.TooLong<OBE.Models.Program>(_db, nameof(OBE.Models.Program.Code), code)
                || InputValidation.TooLong<OBE.Models.Program>(_db, nameof(OBE.Models.Program.NameEn), NameEn)
                || InputValidation.TooLong<OBE.Models.Program>(_db, nameof(OBE.Models.Program.NameAr), NameAr))
            {
                return BadRequest("One or more fields are too long.");
            }
            return null;
        }

        [HttpGet]
        public IActionResult GetProgram()
        {
            var programs = _db.Programs.ToList();
            return View(programs);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult CreateProgram(string code,string NameEn,string NameAr, bool? isActive)
        {
            // OBE-15: whitespace-only values and a missing/invalid isActive are rejected
            // (isActive used to fall back to false silently).
            var invalid = ValidateProgram(code, NameEn, NameAr, isActive);
            if (invalid != null)
            {
                return invalid;
            }
            // OBE-13: programs.code has a unique index; report a duplicate instead of a 500.
            if (_db.Programs.Any(p => p.Code == code))
            {
                return Conflict("A program with this code already exists.");
            }
            // OBE-24: UpdatedAt is set with CreatedAt (UTC), as for Courses and Program Goals; it used to come
            // from the database default getdate() (local time).
            var now = EntityTimestamps.Now();
           var program = new OBE.Models.Program
            {
                Code = code,
                NameEn = NameEn,
                NameAr = NameAr,
               IsActive = isActive,
               CreatedAt = now,
               UpdatedAt = now
            };
            _db.Programs.Add(program);
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(CreateProgram)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok(program);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult EditProgram(int id, string code, string NameEn, string NameAr, bool? isActive)
        {
            // OBE-15: validate before loading, so invalid input can never overwrite the stored program.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var invalid = ValidateProgram(code, NameEn, NameAr, isActive);
            if (invalid != null)
            {
                return invalid;
            }

            var existingProgram = _db.Programs.Find(id);

            if (existingProgram == null)
            {
                return NotFound("Program not found");
            }
            // OBE-13: unique programs.code
            if (_db.Programs.Any(p => p.Code == code && p.Id != id))
            {
                return Conflict("A program with this code already exists.");
            }

            existingProgram.Code = code;
            existingProgram.NameEn = NameEn;
            existingProgram.NameAr = NameAr;
            existingProgram.IsActive = isActive;
            // OBE-24: UpdatedAt only when something really changed; CreatedAt is never touched.
            if (EntityTimestamps.HasChanges(_db, existingProgram))
            {
                existingProgram.UpdatedAt = EntityTimestamps.Now();
            }

            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(EditProgram)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }

            return Ok(existingProgram);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult DeleteProgram(int id)
        {
            // OBE-17: a missing or non-numeric id binds to 0; reject it before querying.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var program = _db.Programs.Find(id);

            if (program != null)
            {
                _db.Programs.Remove(program);
                // OBE-17: users.program_id does not cascade, so deleting a program that still has users
                // used to fail with an unhandled 500. Logged server-side; the client gets a generic message.
                if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteProgram)))
                {
                    return Conflict(InputValidation.DeleteFailedMessage);
                }
                return Ok(new { message = "Deleted" });
            }

            return NotFound();
        }
    }
}
