using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Promo.Collectors.Core.Domain.Promotions;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data;

/// <summary>Single place for the Npgsql/EF setup, shared by DI and the design-time factory.</summary>
internal static class DbContextSetup
{
    public const string DiscountTypeEnumName = "discount_type";

    public static NpgsqlDataSource BuildDataSource(string connectionString)
    {
        var builder = new NpgsqlDataSourceBuilder(connectionString);
        // Unqualified SQL (Dapper queries shared by all collectors) resolves to this collector's schema.
        builder.ConnectionStringBuilder.SearchPath = MercadoLivreDbContext.Schema;
        builder.MapEnum<DiscountType>($"{MercadoLivreDbContext.Schema}.{DiscountTypeEnumName}");
        return builder.Build();
    }

    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, NpgsqlDataSource dataSource)
        => options
            .UseNpgsql(dataSource, npgsql => npgsql
                .MigrationsHistoryTable(HistoryRepository.DefaultTableName, MercadoLivreDbContext.Schema)
                .MapEnum<DiscountType>(DiscountTypeEnumName, MercadoLivreDbContext.Schema))
            .UseSnakeCaseNamingConvention();
}
