using System.Reflection;
using LinqToDB;
using LinqToDB.DataProvider.PostgreSQL;
using LinqToDB.EntityFrameworkCore;
using LinqToDB.Mapping;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Shared.Infrastructure.Diagnostics;
using Shared.Infrastructure.Interfaces;
using Shared.Infrastructure.Persistence;

namespace Shared.Infrastructure.Extensions;

public static partial class ServiceCollectionExtensions
{
    private static void RegisterDbContext<TDbContext, TDbOptions>(this IServiceCollection services,
        string schemaName,
        bool writeable,
        bool enableRepositoryCallDiagnostics,
        bool useEnumCheckConstraints,
        MappingSchema mappingSchema
    )
        where TDbContext : DbContext
        where TDbOptions : class, IDbOptions
    {
        services.TryAddKeyedSingleton<NpgsqlDataSource>(typeof(TDbContext), (provider, _) =>
        {
            var dbOptions = provider.GetRequiredService<IOptions<TDbOptions>>().Value;
            var connectionString = writeable ? dbOptions.WritableConnectionString : dbOptions.ReadonlyConnectionString;
            return NpgsqlDataSource.Create(connectionString);
        });

        services.AddDbContextPool<TDbContext>((provider, options) =>
        {
            var dataSource = provider.GetRequiredKeyedService<NpgsqlDataSource>(typeof(TDbContext));
            var loggerFactory = provider.GetRequiredService<ILoggerFactory>();
            var linqToDbRepositoryCallInterceptor = enableRepositoryCallDiagnostics
                ? provider.GetRequiredService<LinqToDbRepositoryCallCommandInterceptor>()
                : null;
            options
                .UseNpgsql(dataSource,
                    builder => builder
                        .SetPostgresVersion(18, 3)
                        .MigrationsHistoryTable("migrations_history", schemaName)
                )
                .UseLinqToDB(builder =>
                {
                    builder.AddMappingSchema(mappingSchema);
                    builder.AddCustomOptions(dataOptions =>
                    {
                        var configuredOptions = dataOptions.UseConnectionFactory(
                            PostgreSQLTools.GetDataProvider(PostgreSQLVersion.v18),
                            _ => dataSource.CreateConnection());

                        return linqToDbRepositoryCallInterceptor is null
                            ? configuredOptions
                            : configuredOptions.UseInterceptor(linqToDbRepositoryCallInterceptor);
                    });
                })
                .UseLoggerFactory(loggerFactory)
                .UseSnakeCaseNamingConvention()
                .UseDiscriminatorCheckConstraints();

            if (enableRepositoryCallDiagnostics)
            {
                options.EnableSensitiveDataLogging()
                    .AddInterceptors(EfRepositoryCallQueryInterceptor.Instance);
            }

            if (!writeable)
            {
                options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
            }

            if (useEnumCheckConstraints)
            {
                options.UseEnumCheckConstraints();
            }
        });
    }

    public static IServiceCollection RegisterDbContexts<TReadonlyDbContext, TWritableDbContext, TDbOptions>(
        this IServiceCollection services,
        string schemaName,
        bool enableRepositoryCallDiagnostics,
        bool useEnumCheckConstraints = true,
        Action<MappingSchema>? configureLinqToDbMappings = null,
        params Assembly[] valueObjectAssemblies
    )
        where TReadonlyDbContext : DbContext, IReadDbContext
        where TWritableDbContext : DbContext, IWriteDbContext
        where TDbOptions : class, IDbOptions
    {
        var mappingSchema = ValueObjectConversions.CreateLinqToDbMappingSchema(valueObjectAssemblies);
        configureLinqToDbMappings?.Invoke(mappingSchema);

        if (enableRepositoryCallDiagnostics)
        {
            services.TryAddSingleton<RepositoryCallContextAccessor>();
            services.TryAddSingleton<LinqToDbRepositoryCallCommandInterceptor>();
        }
        else
        {
            services.AddLogging(builder => builder
                .AddFilter(DbLoggerCategory.Database.Command.Name, LogLevel.Warning)
                .AddFilter("LinqToDB", LogLevel.Warning));
        }

        services.RegisterDbContext<TReadonlyDbContext, TDbOptions>(schemaName, false,
            enableRepositoryCallDiagnostics,
            useEnumCheckConstraints, mappingSchema);
        services.RegisterDbContext<TWritableDbContext, TDbOptions>(schemaName, true,
            enableRepositoryCallDiagnostics,
            useEnumCheckConstraints, mappingSchema);

        VogenLinqToDbIntegration.Initialize();

        return services;
    }
}
