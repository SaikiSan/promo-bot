using System.Data;

namespace Promo.Collectors.Core.Application.Common.Interfaces;

public interface ISqlConnectionFactory
{
    Task<IDbConnection> CreateConnectionAsync(CancellationToken cancellationToken = default);
}
