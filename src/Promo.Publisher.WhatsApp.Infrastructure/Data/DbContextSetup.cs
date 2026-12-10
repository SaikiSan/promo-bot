using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Promo.Publisher.WhatsApp.Infrastructure.Data;

/// <summary>Single place for the Npgsql/EF setup, shared by DI and the design-time factory.</summary>
internal static class DbContextSetup
{
    public static NpgsqlDataSource BuildDataSource(string connectionString)
    {
        var builder = new NpgsqlDataSourceBuilder(connectionString);
        // Unqualified SQL (Dapper queries) resolves to this service's schema.
        builder.ConnectionStringBuilder.SearchPath = PublisherDbContext.Schema;
        return builder.Build();
    }

    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, NpgsqlDataSource dataSource)
        => options
            .UseNpgsql(dataSource, npgsql => npgsql
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, PublisherDbContext.Schema))
            .UseSnakeCaseNamingConvention();
}
