using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Promo.Publisher.WhatsApp.Application.Configurations;
using Promo.Publisher.WhatsApp.Infrastructure.Messaging.Consumers;

namespace Promo.Publisher.WhatsApp.Infrastructure.Extensions;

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
            // Explicit: assembly scanning skips internal consumers.
            x.AddConsumer<PromotionFoundConsumer, PromotionFoundConsumerDefinition>();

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
