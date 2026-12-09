using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Security;
using OBE.Services.CurriculumImport;

namespace OBE.Controllers
{
    // Stage 2 (IP9): Admin-only import of Dataset V1.5 into program SE. Both actions are POST (antiforgery is validated
    // globally, OBE-11). Disabled unless CurriculumImport:Enabled = true is supplied for the run: then every action is 404.
    // Validate never writes to the database. Execute writes only with the plan hash returned by Validate (Admin approval).
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public class CurriculumImportController : Controller
    {
        private static readonly Regex PlanHashFormat = new("^[0-9A-Fa-f]{64}$");
        private readonly CurriculumImportService _import;

        public CurriculumImportController(CurriculumImportService import)
        {
            _import = import;
        }

        [HttpPost]
        public IActionResult Validate()
        {
            if (!_import.Enabled)
            {
                return NotFound();
            }
            var problem = _import.ConfigurationProblem();
            if (problem != null)
            {
                return Conflict(problem);
            }
            var (plan, reportFile) = _import.Validate(AdminUserId());
            return Ok(new
            {
                valid = plan.IsValid,
                plan.PlanHash,
                plan.ProgramAction,
                plan.ExistingProgramId,
                sourceRows = plan.SourceRows,
                accepted = plan.Accepted.Count,
                excluded = plan.Excluded.Select(e => e.Code),
                errors = plan.Issues.Where(i => i.Severity == ImportSeverity.Error),
                warnings = plan.Issues.Count(i => i.Severity == ImportSeverity.Warning),
                reportFile
            });
        }

        [HttpPost]
        public IActionResult Execute(string? planHash)
        {
            if (!_import.Enabled)
            {
                return NotFound();
            }
            if (string.IsNullOrWhiteSpace(planHash) || !PlanHashFormat.IsMatch(planHash.Trim()))
            {
                return BadRequest("planHash (64 hexadecimal characters, from Validate) is required.");
            }
            var problem = _import.ConfigurationProblem();
            if (problem != null)
            {
                return Conflict(problem);
            }
            var result = _import.Execute(planHash, AdminUserId());
            return result.Outcome switch
            {
                "Committed" => Ok(result),
                "Refused" => Conflict(result),
                _ => StatusCode(StatusCodes.Status500InternalServerError, result)
            };
        }

        private int AdminUserId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    }
}
