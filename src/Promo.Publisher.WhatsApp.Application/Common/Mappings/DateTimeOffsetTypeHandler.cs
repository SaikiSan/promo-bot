using System.Data;
using Dapper;

namespace Promo.Publisher.WhatsApp.Application.Common.Mappings;

/// <summary>Npgsql returns timestamptz as UTC DateTime; Dapper needs this to fill DateTimeOffset properties.</summary>
internal sealed class DateTimeOffsetTypeHandler : SqlMapper.TypeHandler<DateTimeOffset>
{
    public override void SetValue(IDbDataParameter parameter, DateTimeOffset value) => parameter.Value = value;

    public override DateTimeOffset Parse(object value) => value switch
    {
        DateTimeOffset dto => dto,
        DateTime dt => new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc)),
        _ => throw new DataException($"Cannot convert {value.GetType()} to DateTimeOffset")
    };
}
