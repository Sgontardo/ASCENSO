using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Application.Institucional;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Indicadores;
using Ascenso.Reporteria.Domain.Institucional;
using MediatR;

namespace Ascenso.Reporteria.Application.Indicadores;

// Panel de indicadores (HU-80). Solo consultas, con el permiso VerPanelDeIndicadores del Área 7 (por defecto, la
// Dirección con verificación en dos pasos). Lee el modelo de lectura de Reportería, nunca las bases de las otras áreas.

/// <summary>Hechos del panel desde las proyecciones (CA-80.5).</summary>
public interface IConsultaDelPanel
{
    Task<HechosDelPanel> HechosAsync(Guid? programaId, CancellationToken ct = default);
}

public sealed record ConsultaDelPanel(string? Periodo, Guid? ProgramaId, Guid? UniversidadId);

public sealed record ConsultarPanelDeIndicadores(ConsultaDelPanel Consulta) : IRequest<Result<PanelDto>>, IConsulta;

public sealed record VerDetalleDeIndicador(string Indicador, ConsultaDelPanel Consulta) : IRequest<Result<DetalleDeIndicadorDto>>, IConsulta;

public sealed record CicloDto(Guid? CicloId, Guid ProgramaId, string Programa, int Activos);

public sealed record TasaDto(int Otorgadas, int ConDecisionFinal, decimal? Porcentaje);

public sealed record PresupuestoDto(Guid ProgramaId, string Programa, decimal Total, decimal Comprometido, decimal Desembolsado, decimal Disponible);

public sealed record PanelDto(
    string Periodo, DateOnly Desde, DateOnly Hasta, Guid? ProgramaId, Guid? UniversidadId, DateTimeOffset? ActualizadoEn,
    int PostulantesActivos, IReadOnlyList<CicloDto> ActivosPorCiclo, TasaDto TasaDeAprobacion, IReadOnlyList<PresupuestoDto> Presupuesto,
    int BecariosEnRiesgo, string? Aviso);

/// <summary>Una fila del detalle. Reportería no guarda datos socioeconómicos, así que nunca aparecen aquí (RD-25).</summary>
public sealed record ElementoDelDetalleDto(
    Guid Id, Guid ProgramaId, string Programa, Guid? UniversidadId, string? Universidad, string Estado, DateOnly? Fecha,
    IReadOnlyList<string> Motivos, PresupuestoDto? Presupuesto);

public sealed record DetalleDeIndicadorDto(string Indicador, string Periodo, IReadOnlyList<ElementoDelDetalleDto> Elementos);

public static class PanelErrors
{
    public static readonly Error IndicadorInvalido = new("Validacion.IndicadorDelPanel",
        "El indicador debe ser postulantes-activos, tasa-de-aprobacion, presupuesto o becarios-en-riesgo.");
    public static readonly Error FiltrosInvalidos = new("Validacion.FiltrosDelPanel", "Revise el periodo, el programa y la universidad.");
}

internal sealed class CasosDelPanel :
    IRequestHandler<ConsultarPanelDeIndicadores, Result<PanelDto>>,
    IRequestHandler<VerDetalleDeIndicador, Result<DetalleDeIndicadorDto>>
{
    public const string SinDatos = "Sin datos para este filtro";

    private readonly IConsultaDelPanel _panel;
    private readonly IConsultaInstitucional _lectura;
    private readonly ICalendarioAcademico _calendario;
    private readonly IAutorizacion _autorizacion;
    private readonly IUsuarioActual _usuario;

    public CasosDelPanel(IConsultaDelPanel panel, IConsultaInstitucional lectura, ICalendarioAcademico calendario, IAutorizacion autorizacion,
        IUsuarioActual usuario)
    {
        _panel = panel;
        _lectura = lectura;
        _calendario = calendario;
        _autorizacion = autorizacion;
        _usuario = usuario;
    }

    public async Task<Result<PanelDto>> Handle(ConsultarPanelDeIndicadores consulta, CancellationToken ct)
    {
        var calculo = await Calcular(consulta.Consulta, ct);
        if (calculo.EsFallo) return calculo.Error;
        var (periodo, panel) = calculo.Valor;
        var nombres = await _lectura.NombresAsync(
            panel.ActivosPorCiclo.Select(c => c.ProgramaId.ToString()).Concat(panel.Presupuesto.Select(p => p.ProgramaId.ToString())), ct);

        return new PanelDto(periodo.Codigo, periodo.Inicio, periodo.Fin, consulta.Consulta.ProgramaId, consulta.Consulta.UniversidadId,
            await _lectura.ActualizadoEnAsync(ct), panel.PostulantesActivos,
            panel.ActivosPorCiclo.Select(c => new CicloDto(c.CicloId, c.ProgramaId, Nombre(nombres, c.ProgramaId), c.Activos)).ToList(),
            new TasaDto(panel.Tasa.Otorgadas, panel.Tasa.ConDecisionFinal, panel.Tasa.Porcentaje),
            panel.Presupuesto.Select(p => ADto(p, nombres)).ToList(), panel.BecariosEnRiesgo.Count,
            panel.SinDatos ? SinDatos : null);
    }

    public async Task<Result<DetalleDeIndicadorDto>> Handle(VerDetalleDeIndicador consulta, CancellationToken ct)
    {
        if (!Enum.TryParse<IndicadorDelPanel>(consulta.Indicador?.Replace("-", string.Empty), ignoreCase: true, out var indicador)
            || !Enum.IsDefined(indicador))
            return PanelErrors.IndicadorInvalido;
        var calculo = await Calcular(consulta.Consulta, ct);
        if (calculo.EsFallo) return calculo.Error;
        var (periodo, panel) = calculo.Valor;

        var ids = panel.PostulacionesActivas.Concat(panel.Decisiones).SelectMany(p => new[] { p.ProgramaId.ToString(), p.UniversidadId?.ToString() })
            .Concat(panel.BecariosEnRiesgo.SelectMany(b => new[] { b.ProgramaId.ToString(), b.UniversidadId?.ToString() }))
            .Concat(panel.Presupuesto.Select(p => p.ProgramaId.ToString())).OfType<string>();
        var nombres = await _lectura.NombresAsync(ids, ct);
        string? Universidad(Guid? id) => id is { } u ? nombres.GetValueOrDefault(u.ToString()) ?? u.ToString() : null;
        ElementoDelDetalleDto DePostulacion(PostulacionDelPanel p) => new(p.PostulacionId, p.ProgramaId, Nombre(nombres, p.ProgramaId),
            p.UniversidadId, Universidad(p.UniversidadId), p.Estado, p.Fecha, Array.Empty<string>(), null);

        var elementos = indicador switch
        {
            IndicadorDelPanel.PostulantesActivos => panel.PostulacionesActivas.OrderBy(p => p.Fecha).Select(DePostulacion).ToList(),
            IndicadorDelPanel.TasaDeAprobacion => panel.Decisiones.OrderBy(p => p.Fecha).Select(DePostulacion).ToList(),
            IndicadorDelPanel.Presupuesto => panel.Presupuesto.Select(p => new ElementoDelDetalleDto(p.ProgramaId, p.ProgramaId,
                Nombre(nombres, p.ProgramaId), null, null, "Programa", null, Array.Empty<string>(), ADto(p, nombres))).ToList(),
            _ => panel.BecariosEnRiesgo.Select(b => new ElementoDelDetalleDto(b.BecaId, b.ProgramaId, Nombre(nombres, b.ProgramaId),
                b.UniversidadId, Universidad(b.UniversidadId), b.Estado, null, b.Motivos, null)).ToList()
        };
        return new DetalleDeIndicadorDto(Kebab(indicador), periodo.Codigo, elementos);
    }

    private async Task<Result<(PeriodoInstitucional Periodo, PanelDeIndicadores Panel)>> Calcular(ConsultaDelPanel c, CancellationToken ct)
    {
        var contexto = await _autorizacion.ObtenerAsync(_usuario.Id, _usuario.Rol, ct);
        if (contexto.EsFallo) return contexto.Error;
        if (!contexto.Valor.Tiene(PermisosDeReporteria.VerPanelDeIndicadores)) return Error.AccesoDenegado;
        if (c.ProgramaId == Guid.Empty || c.UniversidadId == Guid.Empty) return PanelErrors.FiltrosInvalidos;

        var rango = string.IsNullOrWhiteSpace(c.Periodo)
            ? await _calendario.PeriodoActualAsync(ct)
            : await _calendario.PeriodoAsync(c.Periodo.Trim(), ct);
        if (rango.EsFallo) return rango.Error;
        var periodo = new PeriodoInstitucional(rango.Valor.Codigo, rango.Valor.Inicio, rango.Valor.Fin, rango.Valor.Id);

        var hechos = await _panel.HechosAsync(c.ProgramaId, ct);
        return (periodo, CalculadoraDelPanel.Calcular(hechos, new FiltrosDelPanel(c.ProgramaId, c.UniversidadId), periodo));
    }

    private static string Nombre(IReadOnlyDictionary<string, string> nombres, Guid id) => nombres.GetValueOrDefault(id.ToString()) ?? id.ToString();

    private static PresupuestoDto ADto(PresupuestoDelPrograma p, IReadOnlyDictionary<string, string> nombres) =>
        new(p.ProgramaId, Nombre(nombres, p.ProgramaId), p.Total, p.Comprometido, p.Desembolsado, p.Disponible);

    private static string Kebab(IndicadorDelPanel i) => i switch
    {
        IndicadorDelPanel.PostulantesActivos => "postulantes-activos",
        IndicadorDelPanel.TasaDeAprobacion => "tasa-de-aprobacion",
        IndicadorDelPanel.Presupuesto => "presupuesto",
        _ => "becarios-en-riesgo"
    };
}
