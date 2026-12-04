using Ascenso.Desembolsos.Application.Abstracciones;

namespace Ascenso.Desembolsos.Infrastructure.Tiempo;

/// <summary>UTC recortado a microsegundos (10 ticks), para que coincida con timestamptz de PostgreSQL.</summary>
public sealed class RelojDelSistema : IReloj
{
    public DateTimeOffset Ahora
    {
        get
        {
            var utc = DateTimeOffset.UtcNow;
            return new DateTimeOffset(utc.Ticks - utc.Ticks % 10, TimeSpan.Zero);
        }
    }
}
