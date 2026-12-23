using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace PromptToInvoice.Infrastructure.Persistence;

/// <summary>Recognizes the database errors that mean a business rule was broken by a request at the same moment.</summary>
internal static class SqlErrors
{
    public static bool IsDuplicate(this DbUpdateException ex) => ex.InnerException is SqlException { Number: 2601 or 2627 };

    public static bool IsForeignKey(this DbUpdateException ex) => ex.InnerException is SqlException { Number: 547 };
}
