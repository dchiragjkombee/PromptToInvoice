using System.Reflection;

namespace PromptToInvoice.Infrastructure.Persistence.StoredProcedures;

/// <summary>
/// Reads the embedded stored procedure scripts so migrations can apply them.
/// Rule: a migration that has shipped must keep producing the same SQL. To change a procedure later,
/// add a new script file (e.g. usp_Name.v2.sql) and a new migration that applies it.
/// </summary>
public static class StoredProcedureScripts
{
    public static string Read(string fileName)
    {
        var assembly = typeof(StoredProcedureScripts).Assembly;
        var resource = assembly.GetManifestResourceNames()
            .SingleOrDefault(n => n.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Embedded SQL script '{fileName}' was not found.");

        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
