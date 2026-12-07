using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Cirrova.Infrastructure.Data;

/// <summary>
/// Stores every <see cref="DateTime"/> as UTC. Npgsql maps <see cref="DateTime"/> to
/// <c>timestamp with time zone</c> and refuses values whose kind is not
/// <see cref="DateTimeKind.Utc"/>. Cirrova treats all timestamps as UTC, so an
/// <see cref="DateTimeKind.Unspecified"/> value is taken to be UTC already and a
/// <see cref="DateTimeKind.Local"/> one is converted. Values read back are marked UTC.
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => ToUtc(v),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
{
    internal static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };
}
