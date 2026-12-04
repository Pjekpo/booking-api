using System.Text.Json.Serialization;
using BookingApi.Api.Extensions;
using BookingApi.Application;
using BookingApi.Infrastructure;
using BookingApi.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Composition root: every interface is bound to its implementation here (dependency injection).
builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddJwtAuthentication()
    .AddAuthRateLimiting()
    .AddSwaggerWithJwt();

builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddHealthChecks().AddDbContextCheck<BookingDbContext>("database");

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

await InitialiseDatabaseAsync(app);

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Configuration.GetValue("Swagger:Enabled", true))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Booking API v1");
        options.DocumentTitle = "Booking API";
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

await app.RunAsync();

static async Task InitialiseDatabaseAsync(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var initialiser = scope.ServiceProvider.GetRequiredService<DatabaseInitialiser>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        // Local and test runs migrate on startup. In Azure the pipeline applies migrations
        // before deploying, so the app never needs schema-change rights.
        if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            await initialiser.MigrateAsync();
        }

        await initialiser.SeedAdminAsync();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database initialisation failed. The API will start, but requests that need the database will fail.");
        if (app.Environment.IsDevelopment())
        {
            throw;
        }
    }
}

/// <summary>Exposed so the integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program;
