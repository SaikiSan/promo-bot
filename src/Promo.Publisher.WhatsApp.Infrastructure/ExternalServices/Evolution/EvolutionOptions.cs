namespace Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;

/// <summary>Section "Evolution" (Evolution API v2, WhatsApp via Baileys).</summary>
public sealed class EvolutionOptions
{
    public const string SectionName = "Evolution";

    public string BaseUrl { get; init; } = "http://localhost:8080/";
    /// <summary>Global API key (AUTHENTICATION_API_KEY of the Evolution container). Secret: comes from .env.</summary>
    public string ApiKey { get; init; } = "";
    /// <summary>Name of the Evolution instance (one WhatsApp session).</summary>
    public string Instance { get; init; } = "promo-bot";
    /// <summary>Target group JID, e.g. 120363000000000000@g.us. List them with GET /whatsapp/groups.</summary>
    public string GroupJid { get; init; } = "";
    public int TimeoutSeconds { get; init; } = 60;
}
