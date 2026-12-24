using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;

namespace OBE.Validation
{
    /// <summary>
    /// Answers 409 with <paramref name="message"/> when SQL Server chose the action's transaction as a deadlock victim, at
    /// any point from its first query to its commit. The action has already left its using block, so the transaction is
    /// closed, and SQL Server has undone all of it. No retry: the administrator decides after reloading.
    /// Any other failure passes through unchanged. In particular a connection lost during the commit is never a 409,
    /// because nobody knows then whether the change was saved.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class DeadlockConflictAttribute(string message) : ExceptionFilterAttribute
    {
        private const int DeadlockVictim = 1205;

        public override void OnException(ExceptionContext context)
        {
            if (!IsDeadlock(context.Exception))
            {
                return;
            }
            context.HttpContext.RequestServices.GetRequiredService<ILogger<DeadlockConflictAttribute>>()
                .LogWarning(context.Exception, "Deadlock victim in {Action}; nothing was saved.", context.ActionDescriptor.DisplayName);
            context.Result = new ConflictObjectResult(message);
        }

        /// <summary>EF Core wraps the SQL error differently for queries and saves, so the whole chain is searched.</summary>
        internal static bool IsDeadlock(Exception? exception)
        {
            for (; exception != null; exception = exception.InnerException)
            {
                if (exception is SqlException sql && sql.Errors.Cast<SqlError>().Any(e => e.Number == DeadlockVictim))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
