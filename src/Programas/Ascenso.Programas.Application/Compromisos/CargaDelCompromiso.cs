using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Compromisos;

// ── Puertos ────────────────────────────────────────────────────────────────────

/// <summary>Estado de la beca (es del Área 5): ¿sigue Otorgada? (HU-37 precondición, HU-38 FA-3).</summary>
public interface IConsultaEstadoBeca
{
    Task<bool> EstaOtorgadaAsync(Guid becaId, CancellationToken ct = default);
}

/// <summary>HU-37 paso 2: contenido del documento del compromiso para descargar.</summary>
public sealed record DatosDelDocumentoDelCompromiso(
    string TextoDeObligaciones,
    string Identificacion,
    string Programa,
    decimal MontoPorPeriodo,
    int DuracionEnPeriodos,
    DateTimeOffset FechaLimiteDeEntrega);

public interface IGeneradorDeDocumentoDelCompromiso
{
    byte[] Generar(DatosDelDocumentoDelCompromiso datos);
}

/// <summary>Ubica el compromiso de la beca y verifica que sea del becario del token; null si no existe o es ajeno.</summary>
internal static class CompromisoDelBecarioActual
{
    public static async Task<(CompromisoDelBecario Compromiso, Guid BecarioId)?> BuscarAsync(ICompromisoRepository compromisos,
        IBecarioRepository becarios, IUsuarioActual actual, Guid becaId, CancellationToken ct)
    {
        var compromiso = await compromisos.ObtenerPorBecaAsync(becaId, ct);
        if (compromiso is null) return null;
        var becario = await becarios.ObtenerPorUsuarioAsync(actual.UsuarioId, ct);
        return becario is null || becario.Id != compromiso.BecarioId ? null : (compromiso, becario.Id);
    }
}

// ── Cargar (pasos 3–5, FA-1, FA-4) ─────────────────────────────────────────────

public sealed record CargaDelCompromisoDto(Guid CompromisoId, int NumeroDeVersion, string Estado);

[RequiereTipoDeUsuario(TiposDeUsuario.Becario, Requiere2FA = false)]
public sealed record CargarCompromisoCommand(Guid BecaId, byte[] Contenido, string TipoMime) : IRequest<Result<CargaDelCompromisoDto>>, ICommand;

public sealed class CargarCompromisoHandler : IRequestHandler<CargarCompromisoCommand, Result<CargaDelCompromisoDto>>
{
    private readonly ICompromisoRepository _compromisos;
    private readonly IBecarioRepository _becarios;
    private readonly IConsultaEstadoBeca _becas;
    private readonly IAlmacenDeDocumentos _almacen;
    private readonly ICompensaciones _compensaciones;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public CargarCompromisoHandler(ICompromisoRepository compromisos, IBecarioRepository becarios, IConsultaEstadoBeca becas,
        IAlmacenDeDocumentos almacen, ICompensaciones compensaciones, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _compromisos = compromisos;
        _becarios = becarios;
        _becas = becas;
        _almacen = almacen;
        _compensaciones = compensaciones;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<CargaDelCompromisoDto>> Handle(CargarCompromisoCommand cmd, CancellationToken ct)
    {
        var encontrado = await CompromisoDelBecarioActual.BuscarAsync(_compromisos, _becarios, _actual, cmd.BecaId, ct);
        if (encontrado is not { } e) return Fallo(CompromisoErrors.NoEncontrado);                       // CA-37.5 o ajeno
        var (compromiso, becarioId) = e;

        // Antes de subir nada: estado (FA-4), archivo (FA-1, RD-01) y beca Otorgada.
        var puede = compromiso.PuedeCargar(becarioId);
        if (puede.EsFallo) return Fallo(puede.Error);
        if (!FirmaCoincide(cmd.Contenido, cmd.TipoMime)
            || ArchivoFirmado.Crear("validacion", cmd.TipoMime, cmd.Contenido?.LongLength ?? 0).EsFallo)
            return Fallo(CompromisoErrors.ArchivoInvalido);
        if (!await _becas.EstaOtorgadaAsync(cmd.BecaId, ct)) return Fallo(CompromisoErrors.BecaNoOtorgada);

        // Paso 5: Firebase, asociado a la beca; si la transacción falla, el archivo se borra.
        var numero = compromiso.Versiones.Count + 1;
        var ruta = $"compromisos/{cmd.BecaId}/v{numero}-{Guid.NewGuid():N}.{ArchivoFirmado.ExtensionDe(cmd.TipoMime)}";
        try
        {
            await _almacen.GuardarAsync(cmd.Contenido!, ruta, cmd.TipoMime, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Fallo(CompromisoErrors.ArchivoNoGuardado);
        }
        _compensaciones.Agregar(token => _almacen.EliminarAsync(ruta, token));

        var cargado = compromiso.Cargar(becarioId, ArchivoFirmado.Crear(ruta, cmd.TipoMime, cmd.Contenido!.LongLength).Valor, _reloj.Ahora);
        if (cargado.EsFallo) return Fallo(cargado.Error);

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, compromiso, "Carga del compromiso firmado (HU-37).", ct);
        return Result.Success(new CargaDelCompromisoDto(compromiso.Id, numero, compromiso.Estado.ToString()));
    }

    /// <summary>RD-01: el contenido debe ser del tipo que declara (firma de PDF, PNG o JPG).</summary>
    internal static bool FirmaCoincide(byte[]? contenido, string? tipoMime) => contenido is { Length: >= 4 } c && tipoMime switch
    {
        "application/pdf" => c[0] == 0x25 && c[1] == 0x50 && c[2] == 0x44 && c[3] == 0x46,
        "image/png" => c[0] == 0x89 && c[1] == 0x50 && c[2] == 0x4E && c[3] == 0x47,
        "image/jpeg" => c[0] == 0xFF && c[1] == 0xD8 && c[2] == 0xFF,
        _ => false
    };

    private static Result<CargaDelCompromisoDto> Fallo(Error error) => Result.Failure<CargaDelCompromisoDto>(error);
}

// ── Mi compromiso (pasos 1 y FA-2) y documento (paso 2) ────────────────────────

public sealed record VersionDelCompromisoDto(int Numero, DateTimeOffset CargadaEn, string? Resultado, string? MotivoDeRechazo);

public sealed record MiCompromisoDto(
    Guid CompromisoId,
    Guid BecaId,
    string Estado,
    DateTimeOffset FechaLimiteDeEntrega,
    string? MotivoDelUltimoRechazo,
    bool HabilitaDesembolsos,
    IReadOnlyList<VersionDelCompromisoDto> Versiones);

[RequiereTipoDeUsuario(TiposDeUsuario.Becario, Requiere2FA = false)]
public sealed record MiCompromisoQuery(Guid BecaId) : IRequest<Result<MiCompromisoDto>>;

public sealed class MiCompromisoHandler : IRequestHandler<MiCompromisoQuery, Result<MiCompromisoDto>>
{
    private readonly ICompromisoRepository _compromisos;
    private readonly IBecarioRepository _becarios;
    private readonly IUsuarioActual _actual;

    public MiCompromisoHandler(ICompromisoRepository compromisos, IBecarioRepository becarios, IUsuarioActual actual)
    {
        _compromisos = compromisos;
        _becarios = becarios;
        _actual = actual;
    }

    public async Task<Result<MiCompromisoDto>> Handle(MiCompromisoQuery query, CancellationToken ct)
    {
        if (await CompromisoDelBecarioActual.BuscarAsync(_compromisos, _becarios, _actual, query.BecaId, ct) is not { } e)
            return Result.Failure<MiCompromisoDto>(CompromisoErrors.NoEncontrado);
        var c = e.Compromiso;
        return Result.Success(new MiCompromisoDto(c.Id, c.BecaId, c.Estado.ToString(), c.FechaLimiteDeEntrega, c.MotivoDelUltimoRechazo,
            c.HabilitaDesembolsos, c.Versiones.Select(v => new VersionDelCompromisoDto(v.Numero, v.CargadaEn, v.Resultado?.ToString(), v.MotivoDeRechazo)).ToList()));
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Becario, Requiere2FA = false)]
public sealed record DocumentoDelCompromisoQuery(Guid BecaId) : IRequest<Result<byte[]>>;

public sealed class DocumentoDelCompromisoHandler : IRequestHandler<DocumentoDelCompromisoQuery, Result<byte[]>>
{
    private readonly ICompromisoRepository _compromisos;
    private readonly IBecarioRepository _becarios;
    private readonly IOfertaRepository _ofertas;
    private readonly IProgramaRepository _programas;
    private readonly IGeneradorDeDocumentoDelCompromiso _documentos;
    private readonly IUsuarioActual _actual;

    public DocumentoDelCompromisoHandler(ICompromisoRepository compromisos, IBecarioRepository becarios, IOfertaRepository ofertas,
        IProgramaRepository programas, IGeneradorDeDocumentoDelCompromiso documentos, IUsuarioActual actual)
    {
        _compromisos = compromisos;
        _becarios = becarios;
        _ofertas = ofertas;
        _programas = programas;
        _documentos = documentos;
        _actual = actual;
    }

    public async Task<Result<byte[]>> Handle(DocumentoDelCompromisoQuery query, CancellationToken ct)
    {
        if (await CompromisoDelBecarioActual.BuscarAsync(_compromisos, _becarios, _actual, query.BecaId, ct) is not { } e)
            return Result.Failure<byte[]>(CompromisoErrors.NoEncontrado);
        var c = e.Compromiso;
        var becario = await _becarios.ObtenerPorUsuarioAsync(_actual.UsuarioId, ct);
        var oferta = await _ofertas.ObtenerPorIdAsync(c.OfertaId, ct);
        var programa = await _programas.ObtenerPorIdAsync(c.ProgramaId, ct);

        return Result.Success(_documentos.Generar(new DatosDelDocumentoDelCompromiso(c.TextoDeObligaciones, becario!.Identificacion,
            programa?.Nombre.Valor ?? "—", oferta?.MontoPorPeriodo.Valor ?? 0m, oferta?.DuracionEnPeriodos ?? 0, c.FechaLimiteDeEntrega)));
    }
}

// ── Desembolsos (RN-17, CA-37.3) ───────────────────────────────────────────────

public sealed record HabilitaDesembolsosDto(Guid BecaId, bool HabilitaDesembolsos, string? EstadoDelCompromiso);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion, TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RevisarCompromisos, PermisosDeProgramas.VerConsolidadoInstitucional,
    PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record HabilitaDesembolsosQuery(Guid BecaId) : IRequest<Result<HabilitaDesembolsosDto>>;

public sealed class HabilitaDesembolsosHandler : IRequestHandler<HabilitaDesembolsosQuery, Result<HabilitaDesembolsosDto>>
{
    private readonly IOfertaRepository _ofertas;
    private readonly ICompromisoRepository _compromisos;

    public HabilitaDesembolsosHandler(IOfertaRepository ofertas, ICompromisoRepository compromisos)
    {
        _ofertas = ofertas;
        _compromisos = compromisos;
    }

    public async Task<Result<HabilitaDesembolsosDto>> Handle(HabilitaDesembolsosQuery query, CancellationToken ct)
    {
        var exigeCompromiso = await _ofertas.ObtenerExigenciaDeCompromisoAsync(query.BecaId, ct);
        if (exigeCompromiso is null)
            return Result.Failure<HabilitaDesembolsosDto>(CompromisoErrors.BecaNoEncontrada);
        if (exigeCompromiso == false)
            return Result.Success(new HabilitaDesembolsosDto(query.BecaId, true, null));

        var compromiso = await _compromisos.ObtenerPorBecaAsync(query.BecaId, ct);
        return Result.Success(new HabilitaDesembolsosDto(query.BecaId,
            compromiso?.HabilitaDesembolsos == true, compromiso?.Estado.ToString()));
    }
}

// ── Alerta diaria (FA-3, CA-37.4) ──────────────────────────────────────────────

/// <summary>HU-37 FA-3 (actor Sistema): alerta una sola vez cada compromiso vencido sin entregar; una transacción por compromiso.</summary>
public sealed class AlertaDeCompromisosVencidos
{
    private readonly ICompromisoRepository _compromisos;
    private readonly IUnitOfWork _uow;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    private readonly IConsultaEstadoBeca _estado;

    public AlertaDeCompromisosVencidos(ICompromisoRepository compromisos, IUnitOfWork uow, IReloj reloj,
        IPublisher publisher, IConsultaEstadoBeca estado)
    {
        _estado = estado;
        _compromisos = compromisos;
        _uow = uow;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<int> AlertarAsync(CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        var alertados = 0;
        foreach (var id in await _compromisos.ObtenerIdsPorAlertarAsync(ahora, ct))
        {
            await using var tx = await _uow.BeginAsync(ct);
            var compromiso = await _compromisos.ObtenerPorIdAsync(id, ct);
            if (compromiso is null || !await _estado.EstaOtorgadaAsync(compromiso.BecaId, ct)
                || !compromiso.AlertarVencimiento(ahora)) continue;

            await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, UsuarioSistema.Instancia, compromiso,
                "Compromiso no entregado a tiempo (HU-37 FA-3).", ct);
            await _uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            alertados++;
        }

        return alertados;
    }
}

// ── Bitácora (RN-03) ───────────────────────────────────────────────────────────

public sealed class CompromisoCargadoBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<CompromisoCargado>>
{
    public Task Handle(DomainEventNotification<CompromisoCargado> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(CompromisoCargado), n.ActorId, n.ActorRol, e.OcurridoEn, e.CompromisoId, n.Justificacion,
            new { e.BecaId, e.BecarioId, e.ProgramaId, e.NumeroDeVersion, e.Archivo }), ct);
    }
}

public sealed class CompromisoNoEntregadoATiempoBitacoraHandler(IBitacora bitacora)
    : INotificationHandler<DomainEventNotification<CompromisoNoEntregadoATiempo>>
{
    public Task Handle(DomainEventNotification<CompromisoNoEntregadoATiempo> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(CompromisoNoEntregadoATiempo), n.ActorId, n.ActorRol, e.OcurridoEn, e.CompromisoId,
            n.Justificacion, new { e.BecaId, e.BecarioId, e.ProgramaId, e.FechaLimiteDeEntrega }), ct);
    }
}
