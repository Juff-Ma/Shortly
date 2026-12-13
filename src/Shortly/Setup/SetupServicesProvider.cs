using System.Text.Json;
using JasperFx;
using JasperFx.CodeGeneration;
using Shortly.Models;
using Shortly.Models.Settings;
using Shortly.Services.Logging;
using Wolverine;
using Wolverine.MySql;
using Wolverine.Postgresql;
using Wolverine.Sqlite;

namespace Shortly.Setup;

public static class SetupServicesProvider
{
    public static void ConfigureServices(HostBuilderContext context, IServiceCollection services)
    {
        var databaseSettings = context.Configuration.GetSection("Database").Get<DatabaseSettings>();
        var eventSettings = context.Configuration.GetSection("Events").Get<EventSettings>();

        if (databaseSettings is { Engine: DatabaseSettings.DatabaseType.Sqlite, DataSource: null })
        {
            string dbPath = Path.Combine(context.HostingEnvironment.ContentRootPath, "shortly.db");

            databaseSettings.DataSource = context.HostingEnvironment.IsDevelopment()
                ? "Data Source=ShortlyInMemory;Mode=Memory;Cache=Shared"
                : "Data Source=" + dbPath;
        }

#if DEBUG
        if (context.HostingEnvironment.IsDevelopment() &&
            databaseSettings?.Engine == DatabaseSettings.DatabaseType.Sqlite)
        {
            services.AddSQLiteAnchor(databaseSettings);
        }
#endif

        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppSerializerContext.Default);
        });

        services.AddCritterStack();

        services.AddRoutingCore();

        services.AddSingleton<LogMonitorService>();

        services.AddShortlyLogging(context.Configuration);

        if (databaseSettings is null or { DataSource: null })
        {
            throw new InvalidOperationException("Database settings are not configured in the 'Database' section.");
        }

        if (eventSettings is null)
        {
            throw new InvalidOperationException("Event settings are not configured in the 'Events' section.");
        }

        services.AddWolverine(databaseSettings, eventSettings);
    }

    private static void AddCritterStack(this IServiceCollection services)
        => services.CritterStackDefaults(opts =>
    {
        opts.Development.GeneratedCodeMode = TypeLoadMode.Dynamic;
        opts.Development.ResourceAutoCreate = AutoCreate.CreateOrUpdate;

        opts.Production.GeneratedCodeMode = TypeLoadMode.Static;
        opts.Production.ResourceAutoCreate = AutoCreate.None;
        opts.Production.AssertAllPreGeneratedTypesExist = true;

        opts.ApplicationAssembly = CommonConstants.MainAssembly;
    });

    private static void AddWolverine(this IServiceCollection services,
        DatabaseSettings databaseSettings,
        EventSettings eventSettings)
        => services.AddWolverine(opts =>
    {
        opts.CodeGeneration.UseRuntimeAsync = true;

        if (eventSettings.Type != EventSettings.EventStoreType.Local)
            switch (databaseSettings.Engine)
        {
            case DatabaseSettings.DatabaseType.Sqlite:
                opts.PersistMessagesWithSqlite(databaseSettings.DataSource!);
                break;
            case DatabaseSettings.DatabaseType.Postgres:
                opts.PersistMessagesWithPostgresql(databaseSettings.DataSource!);
                break;
            case DatabaseSettings.DatabaseType.MySql:
                opts.PersistMessagesWithMySql(databaseSettings.DataSource!);
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(databaseSettings.Engine),
                    databaseSettings.Engine,
                   "Unsupported database engine.");
        }
    });

    /// <summary>
    /// This builds a single connection that is kept open the entire lifetime of the application.
    /// This is required for Sqlite in-memory databases to work. We don't want to do this in production.
    /// </summary>
    private static void AddSQLiteAnchor(this IServiceCollection services, DatabaseSettings databaseSettings)
    {
        Microsoft.Data.Sqlite.SqliteConnection anchor = new(databaseSettings.DataSource);
        anchor.Open();
        services.AddSingleton(anchor);
    }
}
