using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Infrastructure;
using PromptToInvoice.Web.Infrastructure;
using Serilog;

// Bootstrap logger catches errors that happen before configuration is loaded (NFR-06).
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.Services.AddControllersWithViews(options =>
    {
        // Every POST must carry the anti-forgery token.
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
        options.Filters.Add<RequireProfileFilter>(); // PROF-06
    });

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddOptions<AppOptions>()
        .BindConfiguration(AppOptions.SectionName)
        .Validate(o => o.IsValid, "App:BaseUrl must be the site's public https address.")
        .ValidateOnStart();

    builder.Services.ConfigureApplicationCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Login";
    });

    // A changed password logs out the user's other devices. They notice at this interval (Identity's default: 30 minutes).
    builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

    // Every page needs a signed-in user unless it is marked [AllowAnonymous].
    builder.Services.AddAuthorizationBuilder()
        .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

    var app = builder.Build();

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Home/Error");
        app.UseHsts();
    }

    // NFR-01: HTTPS only.
    app.UseHttpsRedirection();
    app.UseSerilogRequestLogging();
    app.UseRouting();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapStaticAssets().AllowAnonymous();

    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
        .WithStaticAssets();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "PromptToInvoice failed to start");
    Environment.ExitCode = 1; // otherwise the host or CI sees a normal exit
}
finally
{
    Log.CloseAndFlush();
}
