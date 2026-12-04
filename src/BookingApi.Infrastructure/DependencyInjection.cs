using BookingApi.Application.Abstractions;
using BookingApi.Infrastructure.Persistence;
using BookingApi.Infrastructure.Persistence.Queries;
using BookingApi.Infrastructure.Persistence.Repositories;
using BookingApi.Infrastructure.Security;
using BookingApi.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingApi.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "BookingDb";

    /// <summary>Registers EF Core, repositories, queries, JWT issuing, password hashing and the clock.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<BookingDbContext>((provider, options) =>
        {
            // Read lazily so tests and hosts can override the connection string after registration.
            var connectionString = provider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

            // Azure SQL (especially the serverless free tier, which pauses) can drop the first
            // connection, so retry transient failures.
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorNumbersToAdd: null));
        });

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IServiceOfferingRepository, ServiceOfferingRepository>();
        services.AddScoped<IAvailabilityRepository, AvailabilityRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<ISlotAvailabilityQuery, SlotAvailabilityQuery>();
        services.AddScoped<IReportingQueries, ReportingQueries>();
        services.AddScoped<DatabaseInitialiser>();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddOptions<BusinessOptions>().Bind(configuration.GetSection(BusinessOptions.SectionName));
        services.AddOptions<AdminOptions>().Bind(configuration.GetSection(AdminOptions.SectionName));

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IClock, BusinessClock>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();

        return services;
    }
}
