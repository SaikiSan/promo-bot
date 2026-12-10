using Microsoft.AspNetCore.Builder;
using Serilog;

namespace Promo.Collector.MercadoLivre.Infrastructure.Extensions;

public static class SerilogExtensions
{
    public static void AddSerilogConfiguration(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, loggerConfiguration) =>
            loggerConfiguration.ReadFrom.Configuration(context.Configuration));
    }
}
