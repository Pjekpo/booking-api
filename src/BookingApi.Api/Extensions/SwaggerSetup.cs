using Microsoft.OpenApi;

namespace BookingApi.Api.Extensions;

public static class SwaggerSetup
{
    private const string BearerScheme = "Bearer";

    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Booking API",
                Version = "v1",
                Description =
                    "Consultation booking API modelled on the Coach4Improvement booking flow. " +
                    "Sign in with POST /api/auth/login, then click Authorize and paste the access token.",
            });

            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Access token from /api/auth/login or /api/auth/register.",
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, document)] = [],
            });

            var xmlFile = Path.Combine(AppContext.BaseDirectory, "BookingApi.Api.xml");
            if (File.Exists(xmlFile))
            {
                options.IncludeXmlComments(xmlFile);
            }
        });

        return services;
    }
}
