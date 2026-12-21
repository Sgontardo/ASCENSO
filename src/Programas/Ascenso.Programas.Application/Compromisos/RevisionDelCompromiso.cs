using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Compromisos;

/// <summary>RN-02: conflictos de interés declarados (Área 7, HU-79): declarante y persona.</summary>
public interface IConflictosDeInteres
{
    Task<bool> TieneConflictoAsync(Guid usuarioId, Guid personaId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> PersonasConConflictoAsync(Guid usuarioId, CancellationToken ct = default);
}

/// <summary>Carga el compromiso y verifica el alcance del Coordinador y el conflicto de interés (RN-02).</summary>
internal static class RevisionAutorizada
{
    public static async Task<Result<CompromisoDelBecario>> ObtenerAsync(Guid compromisoId, ICompromisoRepository compromisos,
        IProgramaRepository programas, IBecarioRepository becarios, IConflictosDeInteres conflictos, IUsuarioActual actual, CancellationToken ct)
    {
        var compromiso = await compromisos.ObtenerPorIdAsync(compromisoId, ct);
        if (compromiso is null) return Result.Failure<CompromisoDelBecario>(CompromisoErrors.NoEncontrado);

        var programa = await programas.ObtenerPorIdAsync(compromiso.ProgramaId, ct);
        if (programa is null) return Result.Failure<CompromisoDelBecario>(ProgramaErrors.NoEncontrado);
        if (!programa.EsResponsable(actual.UsuarioId)) return Result.Failure<CompromisoDelBecario>(ProgramaErrors.AccesoDenegado);

        var becario = await becarios.ObtenerPorIdAsync(compromiso.BecarioId, ct);
        if (becario is not null && await conflictos.TieneConflictoAsync(actual.UsuarioId, becario.PostulanteId, ct))
            return Result.Failure<CompromisoDelBecario>(CompromisoErrors.ConflictoDeInteres);

        return Result.Success(compromiso);
    }
}

public sealed record ArchivoParaRevisionDto(byte[] Contenido, string TipoMime, string Nombre);

[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RevisarCompromisos)]
public sealed record ArchivoParaRevisionQuery(Guid CompromisoId, int Numero) : IRequest<Result<ArchivoParaRevisionDto>>;

public sealed class ArchivoParaRevisionHandler(ICompromisoRepository compromisos, IProgramaRepository programas,
    IBecarioRepository becarios, IConflictosDeInteres conflictos, IUsuarioActual actual, IAlmacenDeDocumentos almacen)
    : IRequestHandler<ArchivoParaRevisionQuery, Result<ArchivoParaRevisionDto>>
{
    public async Task<Result<ArchivoParaRevisionDto>> Handle(ArchivoParaRevisionQuery query, CancellationToken ct)
    {
        var autorizado = await RevisionAutorizada.ObtenerAsync(query.CompromisoId, compromisos, programas, becarios, conflictos, actual, ct);
        if (autorizado.EsFallo) return Result.Failure<ArchivoParaRevisionDto>(autorizado.Error);

        var compromiso = autorizado.Valor;
        if (compromiso.Estado != EstadoCompromiso.EnRevision)
            return Result.Failure<ArchivoParaRevisionDto>(CompromisoErrors.NoEstaEnRevision);

        var version = compromiso.Versiones.LastOrDefault();
        if (version is null || version.Numero != query.Numero)
            return Result.Failure<ArchivoParaRevisionDto>(CompromisoErrors.NoEncontrado);

        var contenido = await almacen.LeerAsync(version.Archivo.Ruta, ct);
        if (contenido is null) return Result.Failure<ArchivoParaRevisionDto>(CompromisoErrors.NoEncontrado);

        var tipoMime = version.Archivo.TipoMime;
        var nombre = $"compromiso-v{version.Numero}.{ArchivoFirmado.ExtensionDe(tipoMime)}";
        return Result.Success(new ArchivoParaRevisionDto(contenido, tipoMime, nombre));
    }
}

// ── Aprobar (pasos 3–6, FA-3) ──────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RevisarCompromisos)]
public sealed record AprobarCompromisoCommand(Guid CompromisoId) : IRequest<Result>, ICommand;

public sealed class AprobarCompromisoHandler : IRequestHandler<AprobarCompromisoCommand, Result>
{
    private readonly ICompromisoRepository _compromisos;
    private readonly IProgramaRepository _programas;
    private readonly IBecarioRepository _becarios;
    private readonly IConflictosDeInteres _conflictos;
    private readonly IConsultaEstadoBeca _becas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public AprobarCompromisoHandler(ICompromisoRepository compromisos, IProgramaRepository programas, IBecarioRepository becarios,
        IConflictosDeInteres conflictos, IConsultaEstadoBeca becas, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _compromisos = compromisos;
        _programas = programas;
        _becarios = becarios;
        _conflictos = conflictos;
        _becas = becas;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(AprobarCompromisoCommand cmd, CancellationToken ct)
    {
        var autorizado = await RevisionAutorizada.ObtenerAsync(cmd.CompromisoId, _compromisos, _programas, _becarios, _conflictos, _actual, ct);
        if (autorizado.EsFallo) return Result.Failure(autorizado.Error);
        var compromiso = autorizado.Valor;

        if (compromiso.Estado != EstadoCompromiso.EnRevision) return Result.Failure(CompromisoErrors.NoEstaEnRevision);   // CA-38.5
        if (!await _becas.EstaOtorgadaAsync(compromiso.BecaId, ct)) return Result.Failure(CompromisoErrors.BecaNoOtorgada);   // FA-3

        var aprobado = compromiso.Aprobar(_actual.UsuarioId, _reloj.Ahora);
        if (aprobado.EsFallo) return aprobado;

        // D-A3-03: CompromisoAprobado sale por outbox en esta transacción; el Área 5 activa la beca.
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, compromiso, "Aprobación del compromiso del becario (HU-38).", ct);
        return Result.Success();
    }
}

// ── Rechazar (FA-1, FA-2) ──────────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RevisarCompromisos)]
public sealed record RechazarCompromisoCommand(Guid CompromisoId, string? Motivo) : IRequest<Result>, ICommand;

public sealed class RechazarCompromisoHandler : IRequestHandler<RechazarCompromisoCommand, Result>
{
    private readonly ICompromisoRepository _compromisos;
    private readonly IProgramaRepository _programas;
    private readonly IBecarioRepository _becarios;
    private readonly IConflictosDeInteres _conflictos;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RechazarCompromisoHandler(ICompromisoRepository compromisos, IProgramaRepository programas, IBecarioRepository becarios,
        IConflictosDeInteres conflictos, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _compromisos = compromisos;
        _programas = programas;
        _becarios = becarios;
        _conflictos = conflictos;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(RechazarCompromisoCommand cmd, CancellationToken ct)
    {
        var autorizado = await RevisionAutorizada.ObtenerAsync(cmd.CompromisoId, _compromisos, _programas, _becarios, _conflictos, _actual, ct);
        if (autorizado.EsFallo) return Result.Failure(autorizado.Error);
        var compromiso = autorizado.Valor;

        var rechazado = compromiso.Rechazar(_actual.UsuarioId, cmd.Motivo, _reloj.Ahora);
        if (rechazado.EsFallo) return rechazado;

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, compromiso, cmd.Motivo!.Trim(), ct);
        return Result.Success();
    }
}

// ── Bandeja (pasos 1–2) ────────────────────────────────────────────────────────

public sealed record CompromisoPorRevisarDto(
    Guid CompromisoId,
    Guid BecaId,
    Guid BecarioId,
    string Identificacion,
    Guid ProgramaId,
    string Programa,
    int NumeroDeVersion,
    string Archivo,
    DateTimeOffset CargadaEn);

[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RevisarCompromisos)]
public sealed record CompromisosPorRevisarQuery : IRequest<Result<IReadOnlyList<CompromisoPorRevisarDto>>>;

public sealed class CompromisosPorRevisarHandler : IRequestHandler<CompromisosPorRevisarQuery, Result<IReadOnlyList<CompromisoPorRevisarDto>>>
{
    private readonly IVistaDePresupuesto _vista;
    private readonly ICompromisoRepository _compromisos;
    private readonly IBecarioRepository _becarios;
    private readonly IConflictosDeInteres _conflictos;
    private readonly IUsuarioActual _actual;

    public CompromisosPorRevisarHandler(IVistaDePresupuesto vista, ICompromisoRepository compromisos, IBecarioRepository becarios,
        IConflictosDeInteres conflictos, IUsuarioActual actual)
    {
        _vista = vista;
        _compromisos = compromisos;
        _becarios = becarios;
        _conflictos = conflictos;
        _actual = actual;
    }

    public async Task<Result<IReadOnlyList<CompromisoPorRevisarDto>>> Handle(CompromisosPorRevisarQuery query, CancellationToken ct)
    {
        var programas = (await _vista.ListarAsync(_actual.UsuarioId, ct)).ToDictionary(p => p.ProgramaId, p => p.Nombre);
        var compromisos = await _compromisos.EnRevisionDeProgramasAsync(programas.Keys, ct);
        var becarios = (await _becarios.ObtenerPorIdsAsync(compromisos.Select(c => c.BecarioId).Distinct().ToList(), ct)).ToDictionary(b => b.Id);
        var conConflicto = (await _conflictos.PersonasConConflictoAsync(_actual.UsuarioId, ct)).ToHashSet();

        var bandeja = compromisos
            .Where(c => !(becarios.TryGetValue(c.BecarioId, out var b) && conConflicto.Contains(b.PostulanteId)))         // RN-02
            .Select(c =>
            {
                var ultima = c.Versiones.Last();
                return new CompromisoPorRevisarDto(c.Id, c.BecaId, c.BecarioId,
                    becarios.TryGetValue(c.BecarioId, out var b) ? b.Identificacion : "—", c.ProgramaId,
                    programas.GetValueOrDefault(c.ProgramaId, "—"), ultima.Numero, ultima.Archivo.Ruta, ultima.CargadaEn);
            })
            .OrderBy(c => c.CargadaEn)
            .ToList();
        return Result.Success<IReadOnlyList<CompromisoPorRevisarDto>>(bandeja);
    }
}

// ── Bitácora (RN-03) ───────────────────────────────────────────────────────────

public sealed class CompromisoAprobadoBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<CompromisoAprobado>>
{
    public Task Handle(DomainEventNotification<CompromisoAprobado> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(CompromisoAprobado), n.ActorId, n.ActorRol, e.OcurridoEn, e.CompromisoId, n.Justificacion,
            new { e.BecaId, e.BecarioId, e.ProgramaId }), ct);
    }
}

public sealed class CompromisoRechazadoBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<CompromisoRechazado>>
{
    public Task Handle(DomainEventNotification<CompromisoRechazado> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(CompromisoRechazado), n.ActorId, n.ActorRol, e.OcurridoEn, e.CompromisoId, e.Motivo,
            new { e.BecaId, e.BecarioId, e.ProgramaId, e.FechaLimiteDeEntrega }), ct);
    }
}
