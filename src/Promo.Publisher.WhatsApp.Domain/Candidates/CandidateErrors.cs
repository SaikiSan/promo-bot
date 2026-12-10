namespace Promo.Publisher.WhatsApp.Domain.Candidates;

public static class CandidateErrors
{
    public static readonly Error NotFound = new(
        "Candidate.NotFound",
        "The candidate with the specified identifier was not found");

    public static readonly Error InvalidStore = new(
        "Candidate.InvalidStore",
        $"The store is required and must have at most {Candidate.StoreMaxLength} characters");

    public static readonly Error InvalidPromotionId = new(
        "Candidate.InvalidPromotionId",
        "The promotion id must be greater than zero");

    public static readonly Error InvalidProductExternalId = new(
        "Candidate.InvalidProductExternalId",
        $"The product external id is required and must have at most {Candidate.ProductExternalIdMaxLength} characters");

    public static readonly Error InvalidMessage = new(
        "Candidate.InvalidMessage",
        "The message cannot be empty");

    public static readonly Error InvalidAffiliateLink = new(
        "Candidate.InvalidAffiliateLink",
        "The affiliate link cannot be empty");
}
