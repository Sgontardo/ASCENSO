using Ascenso.Postulaciones.Application.Abstracciones;

namespace Ascenso.Postulaciones.Infrastructure.Contexto;

public sealed class RelojSistema : IReloj
{
    public DateTimeOffset AhoraUtc
    {
        get
        {
            var ahora = DateTimeOffset.UtcNow;
            var ticks = ahora.Ticks - (ahora.Ticks % 10);
            return new DateTimeOffset(ticks, TimeSpan.Zero);
        }
    }
}

public sealed class ContextoDeUsuario : IContextoDeUsuario
{
    public string? CuentaId { get; set; }
    public bool CorreoVerificado { get; set; }
    public bool EsPostulante { get; set; }
    public bool EsCoordinador { get; set; }
    public IReadOnlyCollection<Guid> ProgramasAutorizados { get; set; } = Array.Empty<Guid>();
    public IReadOnlyCollection<string> Roles { get; set; } = Array.Empty<string>();
    public bool TieneSegundoFactor { get; set; }
}
