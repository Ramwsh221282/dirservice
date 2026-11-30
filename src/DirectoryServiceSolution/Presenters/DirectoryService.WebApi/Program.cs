using DirectoryService.Infrastructure.PostgreSQL.Migrations;
using DirectoryService.Infrastructure.PostgreSQL.Seeding;
using DirectoryService.WebApi.Configurations;
using DirectoryService.WebApi.DependencyInjection;
using DirectoryService.WebApi.Middlewares;
using DirectoryService.WebApi.Seeding;
using Serilog;

Serilog.ILogger logger = new LoggerConfiguration()
    .WriteTo
    .Console()
    .WriteTo
    .Debug()
    .CreateLogger();


logger.Information("Application is starting...");
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

logger.Information("Resolving `ASPNETCORE_ENVIRONMENT` environment variable");

string? environment = null;

try
{
    environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
    environment = environment == null ? null : environment.Trim().ToLower();
}
catch
{
    logger.Fatal("Failed to read `ASPNETCORE_ENVIRONMENT` variable. Either .env file is not specified or option `ASPNETCORE_ENVIRONMENT` is not set or valid");
}

if (string.IsNullOrWhiteSpace(environment))
{
    string errorMessage =
    """
    ASPNETCORE_ENVIRONMENT environment variable is not set.
    Please specify.
    `ASPNETCORE_ENVIRONMENT=development`
        or
    `ASPNETCORE_ENVIRONMENT=production`
    """;

    logger.Fatal(errorMessage);

    throw new ApplicationException(
        """        
        Unable to run project. Error is described above.
        """);
}

ApplicationConfig config;

logger.Information("Resolved {0} `ASPNETCORE_ENVIRONMENT` environment variable", environment);

switch (environment)
{
    case "development":
        config = ApplicationConfig.CreateForDevelopment(".env", ref logger!);
        break;
    case "production":
        config = ApplicationConfig.CreateFromEnvironment(path: null, ref logger!);
        break;
    default:
        string warningMessage = string.Format("""
        `ASPNETCORE_ENVIRONMENT` environment variable was not specified.
        Using `development` mode.
        Consider having `.env` file near `DirectoryService.WebApi.csproj` file.
        """);
        logger.Warning(warningMessage);
        config = ApplicationConfig.CreateForDevelopment(".env", ref logger!);
        break;
}

builder.Services.AddSingleton<DatabaseConfig>(config.Database);
builder.Services.AddSingleton<SeqConfig>(config.Seq);

builder.AddSeqLogging(config);
builder.InjectInfrastructureLayers(config);
builder.InjectUseCaseLayer();
builder.AddIdentity(config);
builder.AddMigrations(config);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.AddConfiguredSwagger();

builder.Services.AddScoped<ISeeder, LocationsSeeder>();
builder.Services.AddScoped<ISeeder, DepartmentsSeeder>();
builder.Services.AddScoped<ISeeder, PositionsSeeder>();
builder.Services.AddScoped<ISeeder, UsersSeeder>();

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        CorsConfig.PolicyName,
        policy =>
        {
            if (config.Cors.AllowedOrigins.Count == 0)
            {
                return;
            }

            policy
                .WithOrigins([.. config.Cors.AllowedOrigins])
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    );
});

logger.Information("Services are configured", environment);

Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;
WebApplication app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "DirectoryService API v1");
    options.DocumentTitle = "DirectoryService API";
});
app.MapOpenApi();

logger.Information("Applying database migrations");
app.Services.ApplySqlFileMigrations();
logger.Information("Database migrations are applied");

if (config.Seed.UseSeed)
{
    logger.Information("Seeding is required. Starting up database seeding");
    await app.Services.RunSeeders();
}
else
{
    logger.Information("Seeding is not required. Skipping database seeding");
}

app.UseExceptionHandleMiddleware();
app.UseRouting();
app.UseCors(CorsConfig.PolicyName);
app.UseAuthenticationMiddleware();
app.MapControllers();
app.MapSwagger();

logger.Information("Starting up");
app.Run();

namespace DirectoryService.WebApi
{
    public partial class Program;
}
