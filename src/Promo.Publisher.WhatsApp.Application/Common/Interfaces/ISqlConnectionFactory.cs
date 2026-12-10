using System.Data;

namespace Promo.Publisher.WhatsApp.Application.Common.Interfaces;

public interface ISqlConnectionFactory
{
    Task<IDbConnection> CreateConnectionAsync(CancellationToken cancellationToken = default);
}
