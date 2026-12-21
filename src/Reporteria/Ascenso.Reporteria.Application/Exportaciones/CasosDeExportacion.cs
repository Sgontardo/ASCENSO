using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Exportaciones;
using MediatR;

namespace Ascenso.Reporteria.Application.Exportaciones;

// Exportación para auditoría externa (HU-72). Solo el Administrador financiero y la Dirección (permiso
// ExportarParaAuditoria del Área 7) con verificación en dos pasos.

/// <summary>Programa (vacío = todos) y periodo o rango de fechas, tal como los elige la persona.</summary>
public sealed record SolicitudDeAuditoria(Guid? ProgramaId, string? Periodo, DateOnly? Desde, DateOnly? Hasta);

/// <summary>Paso 2: qué incluirá el paquete y cuántos documentos, sin generar nada.</summary>
public sealed record EstimarPaqueteDeAuditoria(SolicitudDeAuditoria Solicitud) : IRequest<Result<VistaPreviaDeAuditoriaDto>>, IConsulta;

/// <summary>Paso 3: confirmada la vista previa, la exportación queda en cola y la respuesta es inmediata.</summary>
public sealed record SolicitarExportacionParaAuditoria(SolicitudDeAuditoria Solicitud) : IRequest<Result<ExportacionDto>>, IComando;

/// <summary>FA-4: con el enlace vencido, una exportación nueva con los mismos filtros.</summary>
public sealed record RegenerarExportacionParaAuditoria(Guid ExportacionId) : IRequest<Result<ExportacionDto>>, IComando;

public sealed record ObtenerExportacionParaAuditoria(Guid ExportacionId) : IRequest<Result<ExportacionDto>>, IConsulta;

public sealed record ListarMisExportacionesParaAuditoria : IRequest<Result<IReadOnlyList<ExportacionDto>>>, IConsulta;

public sealed record DescargarPaqueteDeAuditoria(Guid ExportacionId) : IRequest<Result<PaqueteParaDescargar>>, IConsulta;

/// <summary>Segundo plano: arma el paquete leyendo datos y documentos, fuera de una transacción.</summary>
public sealed record ArmarPaqueteDeAuditoria(Guid ExportacionId) : IRequest<Result<PaqueteArmado>>, IConsulta;

/// <summary>Segundo plano: guarda el paquete armado (o marca sin datos) y deja el aviso y la bitácora.</summary>
public sealed record CompletarExportacionParaAuditoria(Guid ExportacionId, PaqueteArmado Paquete) : IRequest<Result>, IComando;

public sealed record FallarExportacionParaAuditoria(Guid ExportacionId, string Motivo) : IRequest<Result>, IComando;

public sealed record VistaPreviaDeAuditoriaDto(
    Guid? ProgramaId, string? Periodo, DateOnly Desde, DateOnly Hasta, IReadOnlyList<string> Secciones, int Desembolsos, int Aportes,
    int DocumentosEstimados, IReadOnlyDictionary<string, int> DocumentosPorTipo, bool SinDatos, string? Aviso);

public sealed record ExportacionDto(
    Guid Id, string Estado, Guid? ProgramaId, string? Periodo, DateOnly Desde, DateOnly Hasta, DateTimeOffset SolicitadaEn,
    DateTimeOffset? TerminadaEn, DateTimeOffset? VenceEn, bool EnlaceVigente, int Desembolsos, int Aportes, int Documentos,
    IReadOnlyList<DocumentoFaltante> Faltantes, string? Motivo, Guid? RegeneradaDe);

public sealed record PaqueteParaDescargar(string Nombre, byte[] Contenido);

/// <summary>Sin movimientos no hay contenido (I-E2).</summary>
public sealed record PaqueteArmado(byte[]? Contenido, ManifiestoDeAuditoria? Manifiesto)
{
    public static PaqueteArmado SinDatos { get; } = new(null, null);
}

internal sealed class CasosDeExportacion :
    IRequestHandler<EstimarPaqueteDeAuditoria, Result<VistaPreviaDeAuditoriaDto>>,
    IRequestHandler<SolicitarExportacionParaAuditoria, Result<ExportacionDto>>,
    IRequestHandler<RegenerarExportacionParaAuditoria, Result<ExportacionDto>>,
    IRequestHandler<ObtenerExportacionParaAuditoria, Result<ExportacionDto>>,
    IRequestHandler<ListarMisExportacionesParaAuditoria, Result<IReadOnlyList<ExportacionDto>>>,
    IRequestHandler<DescargarPaqueteDeAuditoria, Result<PaqueteParaDescargar>>
{
    public static readonly IReadOnlyList<string> Secciones = new[]
    {
        "Resumen financiero (CSV y PDF)", "Desembolsos", "Aportes por donante", "Comprobantes de desembolso",
        "Cartas de otorgamiento", "Convenios con universidades", "Actas y casos límite del comité"
    };

    private readonly IExportacionesRepository _exportaciones;
    private readonly IDatosDeAuditoria _datos;
    private readonly ICalendarioAcademico _calendario;
    private readonly IAlmacenDePaquetes _almacen;
    private readonly IAutorizacion _autorizacion;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public CasosDeExportacion(IExportacionesRepository exportaciones, IDatosDeAuditoria datos, ICalendarioAcademico calendario,
        IAlmacenDePaquetes almacen, IAutorizacion autorizacion, IUsuarioActual usuario, IReloj reloj)
    {
        _exportaciones = exportaciones;
        _datos = datos;
        _calendario = calendario;
        _almacen = almacen;
        _autorizacion = autorizacion;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<VistaPreviaDeAuditoriaDto>> Handle(EstimarPaqueteDeAuditoria consulta, CancellationToken ct)
    {
        var filtros = await Preparar(consulta.Solicitud, ct);
        if (filtros.EsFallo) return filtros.Error;
        var f = filtros.Valor;
        var conteos = await _datos.ContarAsync(f, ct);
        return new VistaPreviaDeAuditoriaDto(f.ProgramaId, f.Periodo, f.Desde, f.Hasta, Secciones, conteos.Desembolsos, conteos.Aportes,
            conteos.Documentos, conteos.DocumentosPorTipo, !conteos.TieneMovimientos,
            conteos.TieneMovimientos ? null : ExportacionErrors.SinDatos.Descripcion);
    }

    public async Task<Result<ExportacionDto>> Handle(SolicitarExportacionParaAuditoria comando, CancellationToken ct)
    {
        var filtros = await Preparar(comando.Solicitud, ct);
        if (filtros.EsFallo) return filtros.Error;
        if (!(await _datos.ContarAsync(filtros.Valor, ct)).TieneMovimientos)
            return ExportacionErrors.SinDatos;

        var exportacion = ExportacionParaAuditoria.Solicitar(filtros.Valor, _usuario.Id, _usuario.Rol, _reloj.Ahora);
        _exportaciones.Agregar(exportacion);
        return ADto(exportacion);
    }

    public async Task<Result<ExportacionDto>> Handle(RegenerarExportacionParaAuditoria comando, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        if (await _exportaciones.ObtenerAsync(comando.ExportacionId, ct) is not { } vieja)
            return ExportacionErrors.NoEncontrada;

        var nueva = vieja.Regenerar(_usuario.Id, _usuario.Rol, _reloj.Ahora);
        if (nueva.EsFallo) return nueva.Error;
        _exportaciones.Agregar(nueva.Valor);
        return ADto(nueva.Valor);
    }

    public async Task<Result<ExportacionDto>> Handle(ObtenerExportacionParaAuditoria consulta, CancellationToken ct)
    {
        var propia = await Propia(consulta.ExportacionId, ct);
        return propia.EsFallo ? propia.Error : ADto(propia.Valor);
    }

    public async Task<Result<IReadOnlyList<ExportacionDto>>> Handle(ListarMisExportacionesParaAuditoria consulta, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        var lista = await _exportaciones.DeAsync(_usuario.Id, 50, ct);
        return lista.Select(ADto).ToList();
    }

    public async Task<Result<PaqueteParaDescargar>> Handle(DescargarPaqueteDeAuditoria consulta, CancellationToken ct)
    {
        var propia = await Propia(consulta.ExportacionId, ct);
        if (propia.EsFallo) return propia.Error;
        var exportacion = propia.Valor;
        if (exportacion.Estado != EstadoDeExportacion.Generada) return ExportacionErrors.NoGenerada;
        if (!exportacion.EnlaceVigente(_reloj.Ahora)) return ExportacionErrors.EnlaceVencido;
        var leido = await _almacen.ObtenerAsync(exportacion.Id, ct);
        if (leido.EsFallo) return leido.Error;
        if (leido.Valor is not { } contenido) return ExportacionErrors.EnlaceVencido;
        return new PaqueteParaDescargar($"auditoria-{exportacion.Desde:yyyyMMdd}-{exportacion.Hasta:yyyyMMdd}-{exportacion.Id.ToString("N")[..8]}.zip",
            contenido);
    }

    /// <summary>Solo quien la pidió la ve o la descarga; para los demás no existe.</summary>
    private async Task<Result<ExportacionParaAuditoria>> Propia(Guid id, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        return await _exportaciones.ObtenerAsync(id, ct) is { } e && e.SolicitanteId == _usuario.Id
            ? e : ExportacionErrors.NoEncontrada;
    }

    private async Task<Result> Permitido(CancellationToken ct)
    {
        var contexto = await _autorizacion.ObtenerAsync(_usuario.Id, _usuario.Rol, ct);
        if (contexto.EsFallo) return contexto.Error;
        return contexto.Valor.Tiene(PermisosDeReporteria.ExportarParaAuditoria) ? Result.Exito() : Error.AccesoDenegado;
    }

    private async Task<Result<FiltrosDeAuditoria>> Preparar(SolicitudDeAuditoria s, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;

        var conPeriodo = !string.IsNullOrWhiteSpace(s.Periodo);
        var conRango = s.Desde is not null || s.Hasta is not null;
        if (conPeriodo == conRango) return ExportacionErrors.FiltrosInvalidos;
        if (conRango)
            return s.Desde is { } desde && s.Hasta is { } hasta
                ? FiltrosDeAuditoria.PorRango(s.ProgramaId, desde, hasta)
                : ExportacionErrors.FiltrosInvalidos;

        var periodo = await _calendario.PeriodoAsync(s.Periodo!.Trim(), ct);
        if (periodo.EsFallo) return periodo.Error;
        return FiltrosDeAuditoria.PorPeriodo(s.ProgramaId, periodo.Valor.Codigo, periodo.Valor.Inicio, periodo.Valor.Fin);
    }

    private ExportacionDto ADto(ExportacionParaAuditoria e) => new(
        e.Id, e.Estado.ToString(), e.ProgramaId, e.Periodo, e.Desde, e.Hasta, e.SolicitadaEn, e.TerminadaEn, e.VenceEn,
        e.EnlaceVigente(_reloj.Ahora), e.Desembolsos, e.Aportes,
        e.DocumentosIncluidos, e.Faltantes, e.Motivo, e.RegeneradaDe);
}

/// <summary>El trabajo en segundo plano: armar fuera de la transacción, guardar dentro.</summary>
internal sealed class GeneracionDePaquetes :
    IRequestHandler<ArmarPaqueteDeAuditoria, Result<PaqueteArmado>>,
    IRequestHandler<CompletarExportacionParaAuditoria, Result>,
    IRequestHandler<FallarExportacionParaAuditoria, Result>
{
    private readonly IExportacionesRepository _exportaciones;
    private readonly IDatosDeAuditoria _datos;
    private readonly IRecuperadorDeDocumentos _documentos;
    private readonly IGeneradorDePaqueteDeAuditoria _generador;
    private readonly IAlmacenDePaquetes _almacen;
    private readonly IPoliticaDeExportacion _politica;
    private readonly IReloj _reloj;

    public GeneracionDePaquetes(IExportacionesRepository exportaciones, IDatosDeAuditoria datos, IRecuperadorDeDocumentos documentos,
        IGeneradorDePaqueteDeAuditoria generador, IAlmacenDePaquetes almacen, IPoliticaDeExportacion politica, IReloj reloj)
    {
        _exportaciones = exportaciones;
        _datos = datos;
        _documentos = documentos;
        _generador = generador;
        _almacen = almacen;
        _politica = politica;
        _reloj = reloj;
    }

    public async Task<Result<PaqueteArmado>> Handle(ArmarPaqueteDeAuditoria consulta, CancellationToken ct)
    {
        if (await _exportaciones.ObtenerAsync(consulta.ExportacionId, ct) is not { } exportacion)
            return ExportacionErrors.NoEncontrada;
        if (exportacion.Estado != EstadoDeExportacion.Solicitada)
            return ExportacionErrors.YaTerminada;

        var datos = await _datos.LeerAsync(exportacion.Filtros, ct);
        if (datos.Desembolsos.Count == 0 && datos.Aportes.Count == 0)
            return PaqueteArmado.SinDatos;

        var archivos = new List<(DocumentoDeSoporte, ArchivoDeDocumento)>();
        var faltantes = new List<DocumentoFaltante>();
        foreach (var documento in datos.Documentos)
        {
            var archivo = await _documentos.ObtenerAsync(documento, ct);
            if (archivo.EsExito)
                archivos.Add((documento, archivo.Valor));
            else
                faltantes.Add(new DocumentoFaltante(documento.Tipo, documento.ReferenciaId.ToString(), archivo.Error.Descripcion));
        }

        var contenido = _generador.Generar(new ContenidoDelPaquete(exportacion.Id, exportacion.Filtros, _reloj.Ahora, datos, archivos, faltantes));
        return new PaqueteArmado(contenido,
            new ManifiestoDeAuditoria(datos.Desembolsos.Count, datos.Aportes.Count, archivos.Count, faltantes, contenido.LongLength));
    }

    public async Task<Result> Handle(CompletarExportacionParaAuditoria comando, CancellationToken ct)
    {
        if (await _exportaciones.ObtenerAsync(comando.ExportacionId, ct) is not { } exportacion)
            return ExportacionErrors.NoEncontrada;
        if (comando.Paquete is not { Contenido: { } contenido, Manifiesto: { } manifiesto })
            return exportacion.MarcarSinDatos(_reloj.Ahora);
        if (exportacion.Estado != EstadoDeExportacion.Solicitada) return ExportacionErrors.YaTerminada;

        var guardado = await _almacen.GuardarAsync(exportacion.Id, contenido, ct);
        if (guardado.EsFallo) return guardado.Error;
        var completada = exportacion.Completar(manifiesto, _reloj.Ahora, _politica.VigenciaDelEnlace);
        return completada.EsFallo ? completada : Result.Exito();
    }

    public async Task<Result> Handle(FallarExportacionParaAuditoria comando, CancellationToken ct) =>
        await _exportaciones.ObtenerAsync(comando.ExportacionId, ct) is { } exportacion
            ? exportacion.Fallar(comando.Motivo, _reloj.Ahora)
            : ExportacionErrors.NoEncontrada;
}
