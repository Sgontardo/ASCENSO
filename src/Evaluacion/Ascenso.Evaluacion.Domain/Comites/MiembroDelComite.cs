using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Comites;

/// <summary>
/// Persona interna o externa que integra el comité de un programa. Entidad interna del agregado
/// <see cref="ComiteEvaluador"/>: solo el comité la crea y la modifica.
/// </summary>
public sealed class MiembroDelComite
{
    private MiembroDelComite() { } // EF Core

    internal MiembroDelComite(MiembroCandidato candidato, DateTimeOffset ahora)
    {
        UsuarioId = candidato.UsuarioId;
        Nombre = candidato.Nombre;
        Tipo = candidato.Tipo;
        EstaActivo = true;
        IncorporadoEn = ahora;
    }

    public UsuarioId UsuarioId { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public TipoDeMiembro Tipo { get; private set; }
    public bool EstaActivo { get; private set; }

    /// <summary>Fecha de la primera incorporación; se conserva al reincorporarse (RD-37).</summary>
    public DateTimeOffset IncorporadoEn { get; private set; }

    /// <summary>Fecha de la última desactivación; null mientras está activo.</summary>
    public DateTimeOffset? DesactivadoEn { get; private set; }

    internal void Reactivar(MiembroCandidato candidato)
    {
        Nombre = candidato.Nombre;
        Tipo = candidato.Tipo;
        EstaActivo = true;
        DesactivadoEn = null;
    }

    internal void Desactivar(DateTimeOffset ahora)
    {
        EstaActivo = false;
        DesactivadoEn = ahora;
    }
}
