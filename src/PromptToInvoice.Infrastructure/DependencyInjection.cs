using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PromptToInvoice.Application.Abstractions;
using PromptToInvoice.Application.Clients;
using PromptToInvoice.Application.Profiles;
using PromptToInvoice.Infrastructure.Clients;
using PromptToInvoice.Infrastructure.Email;
using PromptToInvoice.Infrastructure.Persistence;
using PromptToInvoice.Infrastructure.Profiles;

namespace PromptToInvoice.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Registers the database, ASP.NET Core Identity and email.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' is missing.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)));

        // AUTH-01..06: email + password accounts; Identity's default password rules (AUTH-06).
        services
            .AddIdentity<IdentityUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // The user name is the email, so allow every character an email can have (e.g. o'brien@...).
                options.User.AllowedUserNameCharacters += "!#$%&'*/=?^`{|}~";
                options.SignIn.RequireConfirmedEmail = true; // AUTH-02
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.AddTransient<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueue>());
        services.AddHostedService(sp => sp.GetRequiredService<EmailQueue>());

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ICurrencyService, CurrencyService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IClientService, ClientService>();

        return services;
    }
}
