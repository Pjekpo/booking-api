using BookingApi.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace BookingApi.Application;

public static class DependencyInjection
{
    /// <summary>Registers the use-case services. They depend only on interfaces from this project.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IServiceCatalogService, ServiceCatalogService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IReportingService, ReportingService>();
        return services;
    }
}
