namespace Promo.Publisher.WhatsApp.Application.Features._Shared.Queries;

public abstract record BasePaginationQueryRequest(int PageNumber = 1, int PageSize = 10);
