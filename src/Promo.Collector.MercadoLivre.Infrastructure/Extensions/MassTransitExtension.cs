using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Promo.Collectors.Core.Application.Configurations;

namespace Promo.Collector.MercadoLivre.Infrastructure.Extensions;

public static class MassTransitExtension
{
    public static void AddCustomMassTransit(this IServiceCollection services, IConfiguration configuration)
    {
        var rabbitMqSettings = new RabbitMqSettings();
        configuration.GetSection(RabbitMqSettings.SectionName).Bind(rabbitMqSettings);

        if (string.IsNullOrWhiteSpace(rabbitMqSettings.Host))
            throw new ArgumentException("RabbitMQ Host configuration is missing.");

        services.Configure<MassTransitHostOptions>(options =>
        {
            options.WaitUntilStarted = true;
            options.StartTimeout = TimeSpan.FromMinutes(2);
            options.StopTimeout = TimeSpan.FromMinutes(1);
        });

        services.AddMassTransit(x =>
        {
            x.SetKebabCaseEndpointNameFormatter();
            x.AddConsumers(typeof(MassTransitExtension).Assembly);

            x.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(rabbitMqSettings.Host, rabbitMqSettings.Port, "/", h =>
                {
                    h.Username(rabbitMqSettings.Username);
                    h.Password(rabbitMqSettings.Password);
                });

                cfg.ConfigureEndpoints(context);
            });
        });
    }
}
