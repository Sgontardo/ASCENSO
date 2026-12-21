using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Institucional;
using MediatR;

namespace Ascenso.Reporteria.Application.Institucional;

// Consolidado institucional (HU-69). Solo con el permiso VerConsolidadoInstitucional del Área 7 (por defecto, la
// Dirección con verificación en dos pasos). La consulta no se registra; las exportaciones sí.

/// <summary>Lee los hechos del modelo de lectura (nunca las bases de las Áreas 1 a 5, CA-69.3).</summary>
public interface IConsultaInstitucional
{
    Task<HechosInstitucionales> HechosAsync(Guid? programaId, CancellationToken ct = default);

    /// <summary>Hora del último evento aplicado a las proyecciones (CA-69.4).</summary>
    Task<DateTimeOffset?> ActualizadoEnAsync(CancellationToken ct = default);

    /// <summary>Nombres conocidos de programas, universidades y carreras, por id.</summary>
    Task<IReadOnlyDictionary<string, string>> NombresAsync(IEnumerable<string> claves, CancellationToken ct = default);
}

public interface IExportacionesDeReporteRepository
{
    void Agregar(ExportacionDeReporte exportacion);
    Task<ExportacionDeReporte?> ObtenerAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> PendientesAsync(int maximo, CancellationToken ct = default);
}

public interface IArchivosInstitucionales
{
    Task<Result> GuardarAsync(Guid exportacionId, byte[] contenido, string tipoDeContenido, CancellationToken ct = default);
    Task<Result<byte[]?>> LeerAsync(Guid exportacionId, CancellationToken ct = default);
}

public interface IGeneradorDeArchivoInstitucional
{
    byte[] Generar(ConsolidadoDto consolidado, FormatoDeReporte formato);
}

public sealed record ConsultaDelConsolidado(string? Periodo, Guid? ProgramaId, Guid? UniversidadId, Guid? CarreraId, string? Agrupar);

public sealed record ConsultarConsolidadoInstitucional(ConsultaDelConsolidado Consulta) : IRequest<Result<ConsolidadoDto>>, IConsulta;

public sealed record ExportarConsolidadoInstitucional(ConsultaDelConsolidado Consulta, string? Formato)
    : IRequest<Result<ExportacionDeReporteDto>>, IComando;

public sealed record ObtenerExportacionDeReporte(Guid ExportacionId) : IRequest<Result<ExportacionDeReporteDto>>, IConsulta;

public sealed record DescargarExportacionDeReporte(Guid ExportacionId) : IRequest<Result<ArchivoInstitucional>>, IConsulta;

/// <summary>Segundo plano (FA-1): calcula y arma el archivo de una exportación pendiente.</summary>
public sealed record GenerarExportacionDeReporte(Guid ExportacionId) : IRequest<Result>, IComando;

public sealed record FallarExportacionDeReporte(Guid ExportacionId, string Motivo) : IRequest<Result>, IComando;

/// <summary>Los filtros tal como se aplicaron (se conservan aunque no haya datos, FA-2).</summary>
public sealed record FiltrosDto(string Periodo, Guid? ProgramaId, Guid? UniversidadId, Guid? CarreraId, string Agrupar);

public sealed record TotalesDto(
    IReadOnlyDictionary<string, int> PostulacionesPorEstado, int Postulaciones, int BecariosActivos, decimal? PresupuestoGestionado,
    decimal PresupuestoDesembolsado);

public sealed record FilaDto(string Clave, string Nombre, TotalesDto Totales);

public sealed record ConsolidadoDto(
    FiltrosDto Filtros, DateOnly? Desde, DateOnly? Hasta, DateTimeOffset? ActualizadoEn, TotalesDto Totales, IReadOnlyList<FilaDto> Filas,
    string? Aviso);

public sealed record ExportacionDeReporteDto(
    Guid Id, string Estado, string Formato, bool EnSegundoPlano, FiltrosDto Filtros, DateTimeOffset SolicitadaEn, DateTimeOffset? TerminadaEn,
    string? Motivo);

public sealed record ArchivoInstitucional(string Nombre, string TipoDeContenido, byte[] Contenido);

internal sealed class CasosInstitucionales :
    IRequestHandler<ConsultarConsolidadoInstitucional, Result<ConsolidadoDto>>,
    IRequestHandler<ExportarConsolidadoInstitucional, Result<ExportacionDeReporteDto>>,
    IRequestHandler<ObtenerExportacionDeReporte, Result<ExportacionDeReporteDto>>,
    IRequestHandler<DescargarExportacionDeReporte, Result<ArchivoInstitucional>>,
    IRequestHandler<GenerarExportacionDeReporte, Result>,
    IRequestHandler<FallarExportacionDeReporte, Result>
{
    public const string AvisoSinDatos = "No hay datos para los filtros elegidos: los totales están en cero.";
    public const string AvisoGestionado =
        "El presupuesto gestionado es la suma de aportes, que son por programa: no se reparte por universidad ni carrera.";

    private readonly IConsultaInstitucional _consulta;
    private readonly IExportacionesDeReporteRepository _exportaciones;
    private readonly IArchivosInstitucionales _archivos;
    private readonly IGeneradorDeArchivoInstitucional _generador;
    private readonly ICalendarioAcademico _calendario;
    private readonly IAutorizacion _autorizacion;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public CasosInstitucionales(IConsultaInstitucional consulta, IExportacionesDeReporteRepository exportaciones,
        IArchivosInstitucionales archivos, IGeneradorDeArchivoInstitucional generador, ICalendarioAcademico calendario,
        IAutorizacion autorizacion, IUsuarioActual usuario, IReloj reloj)
    {
        _consulta = consulta;
        _exportaciones = exportaciones;
        _archivos = archivos;
        _generador = generador;
        _calendario = calendario;
        _autorizacion = autorizacion;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<ConsolidadoDto>> Handle(ConsultarConsolidadoInstitucional consulta, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        var filtros = await Filtros(consulta.Consulta, ct);
        return filtros.EsFallo ? filtros.Error : await Calcular(filtros.Valor, ct);
    }

    public async Task<Result<ExportacionDeReporteDto>> Handle(ExportarConsolidadoInstitucional comando, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        if (!Enum.TryParse<FormatoDeReporte>(comando.Formato, ignoreCase: true, out var formato) || !Enum.IsDefined(formato))
            return InstitucionalErrors.FormatoInvalido;
        var filtros = await Filtros(comando.Consulta, ct);
        if (filtros.EsFallo) return filtros.Error;

        var exportacion = ExportacionDeReporte.Solicitar(filtros.Valor, formato, _usuario.Id, filtros.Valor.EsConsultaGrande, _reloj.Ahora);
        _exportaciones.Agregar(exportacion);
        if (!exportacion.EnSegundoPlano)
        {
            var armado = await Armar(exportacion, ct);
            if (armado.EsFallo) return armado.Error;
        }
        return ADto(exportacion);
    }

    public async Task<Result<ExportacionDeReporteDto>> Handle(ObtenerExportacionDeReporte consulta, CancellationToken ct)
    {
        var propia = await Propia(consulta.ExportacionId, ct);
        return propia.EsFallo ? propia.Error : ADto(propia.Valor);
    }

    public async Task<Result<ArchivoInstitucional>> Handle(DescargarExportacionDeReporte consulta, CancellationToken ct)
    {
        var propia = await Propia(consulta.ExportacionId, ct);
        if (propia.EsFallo) return propia.Error;
        var exportacion = propia.Valor;
        if (exportacion.Estado != EstadoDeExportacionDeReporte.Lista) return InstitucionalErrors.NoLista;
        var leido = await _archivos.LeerAsync(exportacion.Id, ct);
        if (leido.EsFallo) return leido.Error;
        return leido.Valor is { } contenido
            ? new ArchivoInstitucional(exportacion.NombreDelArchivo,
                exportacion.Formato == FormatoDeReporte.Csv ? "text/csv" : "application/pdf", contenido)
            : InstitucionalErrors.NoEncontrada;
    }

    public async Task<Result> Handle(GenerarExportacionDeReporte comando, CancellationToken ct)
    {
        if (await _exportaciones.ObtenerAsync(comando.ExportacionId, ct) is not { } exportacion) return InstitucionalErrors.NoEncontrada;
        if (exportacion.Estado != EstadoDeExportacionDeReporte.EnProceso) return Result.Exito();
        return await Armar(exportacion, ct);
    }

    public async Task<Result> Handle(FallarExportacionDeReporte comando, CancellationToken ct) =>
        await _exportaciones.ObtenerAsync(comando.ExportacionId, ct) is { } exportacion
            ? exportacion.Fallar(comando.Motivo, _reloj.Ahora)
            : InstitucionalErrors.NoEncontrada;

    private async Task<Result> Armar(ExportacionDeReporte exportacion, CancellationToken ct)
    {
        var consolidado = await Calcular(exportacion.Filtros, ct);
        if (consolidado.EsFallo) return consolidado.Error;
        var tipoDeContenido = exportacion.Formato == FormatoDeReporte.Csv ? "text/csv" : "application/pdf";
        var guardado = await _archivos.GuardarAsync(exportacion.Id,
            _generador.Generar(consolidado.Valor, exportacion.Formato), tipoDeContenido, ct);
        if (guardado.EsFallo) return guardado.Error;
        return exportacion.Completar(_reloj.Ahora);
    }

    private async Task<Result<ConsolidadoDto>> Calcular(FiltrosInstitucionales filtros, CancellationToken ct)
    {
        PeriodoInstitucional? periodo = null;
        IReadOnlyList<PeriodoInstitucional> periodos = Array.Empty<PeriodoInstitucional>();
        if (!filtros.TodosLosPeriodosElegidos)
        {
            var rango = await _calendario.PeriodoAsync(filtros.Periodo, ct);
            if (rango.EsFallo) return rango.Error;
            periodo = new PeriodoInstitucional(rango.Valor.Codigo, rango.Valor.Inicio, rango.Valor.Fin, rango.Valor.Id);
        }
        else if (filtros.Agrupar == Agrupacion.Periodo)
        {
            var todos = await _calendario.PeriodosAsync(ct);
            if (todos.EsFallo) return todos.Error;
            periodos = todos.Valor.Select(r => new PeriodoInstitucional(r.Codigo, r.Inicio, r.Fin, r.Id)).ToList();
        }

        var hechos = await _consulta.HechosAsync(filtros.ProgramaId, ct);
        var resultado = CalculadoraInstitucional.Calcular(hechos, filtros, periodo, periodos);
        var nombres = await _consulta.NombresAsync(resultado.Filas.Select(f => f.Clave), ct);
        var sinDatos = resultado.Totales.Postulaciones == 0 && resultado.Totales.BecariosActivos == 0
                       && (resultado.Totales.PresupuestoGestionado ?? 0) == 0 && resultado.Totales.PresupuestoDesembolsado == 0;

        return new ConsolidadoDto(
            new FiltrosDto(filtros.Periodo, filtros.ProgramaId, filtros.UniversidadId, filtros.CarreraId, filtros.Agrupar.ToString()),
            periodo?.Inicio, periodo?.Fin, await _consulta.ActualizadoEnAsync(ct), ADto(resultado.Totales),
            resultado.Filas.Select(f => new FilaDto(f.Clave, nombres.GetValueOrDefault(f.Clave) ?? f.Clave, ADto(f.Totales))).ToList(),
            sinDatos ? AvisoSinDatos : resultado.Totales.PresupuestoGestionado is null ? AvisoGestionado : null);
    }

    /// <summary>Sin periodo, el actual (CA-69.1).</summary>
    private async Task<Result<FiltrosInstitucionales>> Filtros(ConsultaDelConsolidado c, CancellationToken ct)
    {
        var agrupar = Agrupacion.Ninguna;
        if (!string.IsNullOrWhiteSpace(c.Agrupar) && (!Enum.TryParse(c.Agrupar, ignoreCase: true, out agrupar) || !Enum.IsDefined(agrupar)))
            return InstitucionalErrors.FiltrosInvalidos;
        var periodo = c.Periodo;
        if (string.IsNullOrWhiteSpace(periodo))
        {
            var actual = await _calendario.PeriodoActualAsync(ct);
            if (actual.EsFallo) return actual.Error;
            periodo = actual.Valor.Codigo;
        }
        return FiltrosInstitucionales.Crear(periodo, c.ProgramaId, c.UniversidadId, c.CarreraId, agrupar);
    }

    /// <summary>Solo quien la pidió la ve o la descarga.</summary>
    private async Task<Result<ExportacionDeReporte>> Propia(Guid id, CancellationToken ct)
    {
        var acceso = await Permitido(ct);
        if (acceso.EsFallo) return acceso.Error;
        return await _exportaciones.ObtenerAsync(id, ct) is { } e && e.SolicitanteId == _usuario.Id ? e : InstitucionalErrors.NoEncontrada;
    }

    private async Task<Result> Permitido(CancellationToken ct)
    {
        var contexto = await _autorizacion.ObtenerAsync(_usuario.Id, _usuario.Rol, ct);
        if (contexto.EsFallo) return contexto.Error;
        return contexto.Valor.Tiene(PermisosDeReporteria.VerConsolidadoInstitucional) ? Result.Exito() : Error.AccesoDenegado;
    }

    private static TotalesDto ADto(TotalesInstitucionales t) =>
        new(t.PostulacionesPorEstado, t.Postulaciones, t.BecariosActivos, t.PresupuestoGestionado, t.PresupuestoDesembolsado);

    private static ExportacionDeReporteDto ADto(ExportacionDeReporte e) => new(
        e.Id, e.Estado.ToString(), e.Formato.ToString(), e.EnSegundoPlano,
        new FiltrosDto(e.Periodo, e.ProgramaId, e.UniversidadId, e.CarreraId, e.Agrupar.ToString()), e.SolicitadaEn, e.TerminadaEn, e.Motivo);
}
