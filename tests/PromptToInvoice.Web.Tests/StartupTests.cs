using System.Diagnostics;

namespace PromptToInvoice.Web.Tests;

public sealed class StartupTests
{
    [Fact]
    public async Task A_failed_start_ends_with_an_error_exit_code()
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(typeof(Program).Assembly.Location);
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["ASPNETCORE_URLS"] = "not-a-url";

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill();
            }
        }

        // The app itself reported the failure, so this is not just `dotnet` failing to find it.
        Assert.Contains("PromptToInvoice failed to start", await output + await errors);
        Assert.NotEqual(0, process.ExitCode);
    }
}
