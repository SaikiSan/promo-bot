namespace Promo.Publisher.WhatsApp.Application.Configurations;

public sealed class RabbitMqSettings
{
    public const string SectionName = "RabbitMq";

    public string Host { get; set; } = "";
    public ushort Port { get; set; } = 5672;
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
}
