using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Programas.Infrastructure.Persistence.Conversiones;

/// <summary>
/// PostgreSQL (timestamptz) solo acepta <see cref="DateTimeOffset"/> con desplazamiento 0: se guardan en UTC y se
/// leen en UTC. El instante es el mismo; solo cambia la zona con que se expresa (design decisión 2).
/// </summary>
public sealed class DateTimeOffsetAUtc : ValueConverter<DateTimeOffset, DateTimeOffset>
{
    public DateTimeOffsetAUtc() : base(v => v.ToUniversalTime(), v => v.ToUniversalTime())
    {
    }
}
