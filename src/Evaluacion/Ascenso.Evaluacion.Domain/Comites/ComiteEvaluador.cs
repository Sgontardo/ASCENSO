using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Comites;

/// <summary>
/// Comité evaluador de un programa (HU-14, RF-06). Agregado de soporte identificado por el programa:
/// hay un único comité por programa.
/// <para>Invariantes: una sola jefatura; la jefatura es un miembro activo; sin miembros duplicados.</para>
/// </summary>
public sealed class ComiteEvaluador : RaizDeAgregado
{
    /// <summary>Mínimo de miembros activos para cumplir las dos evaluaciones independientes (RN-07).</summary>
    public const int MinimoDeMiembrosActivos = 2;

    private readonly List<MiembroDelComite> _miembros = new();

    private ComiteEvaluador() { } // EF Core

    private ComiteEvaluador(ProgramaId programaId) => ProgramaId = programaId;

    public ProgramaId ProgramaId { get; private set; }
    public UsuarioId? JefaturaId { get; private set; }
    public IReadOnlyList<MiembroDelComite> Miembros => _miembros.AsReadOnly();

    /// <summary>
    /// Advertencia (no bloqueo) de HU-14 FA-1: el comité necesita al menos dos miembros activos.
    /// </summary>
    public bool CumpleMinimoDeMiembros => _miembros.Count(m => m.EstaActivo) >= MinimoDeMiembrosActivos;

    /// <summary>Fábrica: el comité nace sin miembros cuando el programa aún no tiene uno.</summary>
    public static ComiteEvaluador Conformar(ProgramaId programaId) => new(programaId);

    /// <summary>
    /// Incorpora un miembro activo. Si ya está activo no hace nada; si estaba inactivo lo reactiva
    /// conservando su historial (RD-37).
    /// </summary>
    public Result AgregarMiembro(MiembroCandidato candidato, DateTimeOffset ahora)
    {
        var existente = Buscar(candidato.UsuarioId);

        if (existente is { EstaActivo: true })
            return Result.Exito();

        if (existente is null)
            _miembros.Add(new MiembroDelComite(candidato, ahora));
        else
            existente.Reactivar(candidato);

        Registrar(new MiembroAgregadoAlComite(
            ProgramaId, candidato.UsuarioId, candidato.Tipo, EsReincorporacion: existente is not null, ahora));

        return Result.Exito();
    }

    /// <summary>
    /// Desactiva a un miembro conservando su historial. Si era la jefatura, el comité queda sin jefatura (RD-38).
    /// Sus evaluaciones se anulan por consistencia eventual al procesar el evento (RD-39).
    /// </summary>
    public Result DesactivarMiembro(UsuarioId usuarioId, DateTimeOffset ahora)
    {
        var miembro = Buscar(usuarioId);
        if (miembro is null)
            return ComiteErrors.MiembroNoEncontrado;

        if (!miembro.EstaActivo)
            return Result.Exito();

        var eraJefatura = JefaturaId == usuarioId;
        miembro.Desactivar(ahora);
        if (eraJefatura)
            JefaturaId = null;

        Registrar(new MiembroDesactivadoDelComite(ProgramaId, usuarioId, eraJefatura, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// Designa la jefatura del comité. Solo puede ser un miembro activo; la nueva designación reemplaza
    /// a la anterior, de modo que hay una sola jefatura a la vez (HU-14 FA-4, CA-14.3).
    /// </summary>
    public Result DesignarJefatura(UsuarioId usuarioId, DateTimeOffset ahora)
    {
        if (!EsMiembroActivo(usuarioId))
            return ComiteErrors.MiembroNoActivo;

        if (JefaturaId == usuarioId)
            return Result.Exito();

        var anterior = JefaturaId;
        JefaturaId = usuarioId;

        Registrar(new JefaturaDelComiteDesignada(ProgramaId, usuarioId, anterior, ahora));
        return Result.Exito();
    }

    public bool EsMiembroActivo(UsuarioId usuarioId) => Buscar(usuarioId) is { EstaActivo: true };

    public bool EsJefatura(UsuarioId usuarioId) => JefaturaId == usuarioId;

    private MiembroDelComite? Buscar(UsuarioId usuarioId) =>
        _miembros.SingleOrDefault(m => m.UsuarioId == usuarioId);
}
