using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Application.Programas.Configurar;

// ── DTOs de entrada (HU-27, proposal §4.2). No incluyen el estado del programa. ────────────────

public sealed record UniversidadElegibleDto(Guid UniversidadId, IReadOnlyList<Guid> CarreraIds);

public sealed record CondicionDePermanenciaDto(
    string Nombre,
    TipoDeDato TipoDeDato,
    decimal? Minimo,
    decimal? Maximo,
    bool Obligatoria,
    Consecuencia? Consecuencia,
    bool EsPromedioMinimo);

public sealed record ReglasDeRenovacionDto(
    decimal? PromedioMinimo,
    int? VentanaDeSolicitudEnDias,
    bool ExcepcionAConclusionAutomatica);

public sealed record PlazosDelProgramaDto(
    int? DiasParaResponderOferta,
    int? DiasParaEntregarCompromiso,
    int? DuracionMaximaDePausaEnDias,
    int? DiasParaReporteAcademico,
    int? DiasDeAntelacionDeRecordatorios);

// ── DTO de salida: nunca expone entidades de dominio ───────────────────────────────────────────

public sealed record FaltanteDto(string Codigo, string Elemento);

public sealed record ConfiguracionDelProgramaDto(
    Guid ProgramaId,
    EstadoPrograma Estado,
    bool ExigeCompromiso,
    IReadOnlyList<UniversidadElegibleDto> Universidades,
    IReadOnlyList<CondicionDePermanenciaDto> Condiciones,
    ReglasDeRenovacionDto? Renovacion,
    PlazosDelProgramaDto? Plazos,
    string? TextoDelCompromiso,
    IReadOnlyList<FaltanteDto> Faltantes,
    string? UltimasObservaciones = null)
{
    public static ConfiguracionDelProgramaDto Desde(ProgramaDeBeca programa)
    {
        var c = programa.Configuracion;
        return new ConfiguracionDelProgramaDto(
            programa.Id,
            programa.Estado,
            programa.ExigeCompromiso,
            c?.Universidades.Select(u => new UniversidadElegibleDto(u.UniversidadId, u.CarreraIds)).ToList() ?? [],
            c?.Condiciones.Select(x => new CondicionDePermanenciaDto(
                x.Nombre, x.TipoDeDato, x.Minimo, x.Maximo, x.Obligatoria, x.Consecuencia, x.EsPromedioMinimo)).ToList() ?? [],
            c?.Renovacion is { } r
                ? new ReglasDeRenovacionDto(r.PromedioMinimo, r.VentanaDeSolicitudEnDias, r.ExcepcionAConclusionAutomatica)
                : null,
            c?.Plazos is { } p
                ? new PlazosDelProgramaDto(p.DiasParaResponderOferta, p.DiasParaEntregarCompromiso,
                    p.DuracionMaximaDePausaEnDias, p.DiasParaReporteAcademico, p.DiasDeAntelacionDeRecordatorios)
                : null,
            c?.TextoDelCompromiso,
            programa.VerificarCompletitud().Faltantes.Select(f => new FaltanteDto(f.Codigo, f.Elemento)).ToList(),
            // HU-28 (tarea 5.3): el Coordinador ve por qué la Dirección devolvió el programa.
            programa.UltimasObservaciones?.Valor);
    }
}

/// <summary>
/// Traduce los DTOs a Value Objects del dominio y verifica la elegibilidad contra el catálogo
/// de universidades con convenio Vigente (CA-27.2, CA-27.3). Sin reglas de negocio propias.
/// </summary>
internal static class ConfiguracionMapper
{
    public static Result<BorradorDeConfiguracion> ABorrador(GuardarConfiguracionDelProgramaCommand cmd)
    {
        var universidades = new List<UniversidadElegible>();
        foreach (var u in cmd.Universidades)
        {
            var r = UniversidadElegible.Crear(u.UniversidadId, u.CarreraIds ?? []);
            if (r.EsFallo) return Result.Failure<BorradorDeConfiguracion>(r.Error);
            universidades.Add(r.Valor);
        }

        var condiciones = new List<CondicionDePermanencia>();
        foreach (var c in cmd.Condiciones)
        {
            var r = CondicionDePermanencia.Crear(c.Nombre, c.TipoDeDato, c.Minimo, c.Maximo, c.Obligatoria, c.Consecuencia, c.EsPromedioMinimo);
            if (r.EsFallo) return Result.Failure<BorradorDeConfiguracion>(r.Error);
            condiciones.Add(r.Valor);
        }

        ReglasDeRenovacion? renovacion = null;
        if (cmd.Renovacion is { } rd)
        {
            var r = ReglasDeRenovacion.Crear(rd.PromedioMinimo, rd.VentanaDeSolicitudEnDias, rd.ExcepcionAConclusionAutomatica);
            if (r.EsFallo) return Result.Failure<BorradorDeConfiguracion>(r.Error);
            renovacion = r.Valor;
        }

        PlazosDelPrograma? plazos = null;
        if (cmd.Plazos is { } pd)
        {
            var r = PlazosDelPrograma.Crear(pd.DiasParaResponderOferta, pd.DiasParaEntregarCompromiso,
                pd.DuracionMaximaDePausaEnDias, pd.DiasParaReporteAcademico, pd.DiasDeAntelacionDeRecordatorios);
            if (r.EsFallo) return Result.Failure<BorradorDeConfiguracion>(r.Error);
            plazos = r.Valor;
        }

        return Result.Success(new BorradorDeConfiguracion(universidades, condiciones, renovacion, plazos, cmd.TextoDelCompromiso));
    }

    /// <summary>Faltantes de elegibilidad: universidades sin convenio Vigente y carreras fuera de su convenio.</summary>
    public static IReadOnlyList<(Faltante Faltante, Error Error)> VerificarElegibilidad(
        IEnumerable<UniversidadElegible> universidades,
        IReadOnlyList<UniversidadConConvenioVigenteVista> catalogo)
    {
        var resultado = new List<(Faltante, Error)>();
        foreach (var u in universidades)
        {
            var vigente = catalogo.FirstOrDefault(x => x.UniversidadId == u.UniversidadId);
            if (vigente is null)
            {
                resultado.Add((new Faltante(ConfiguracionErrors.CodigoConvenioNoVigente, u.UniversidadId.ToString()),
                    ConfiguracionErrors.ConvenioNoVigente(u.UniversidadId)));
                continue;
            }

            foreach (var carrera in u.CarreraIds.Where(c => !vigente.CarreraIds.Contains(c)))
                resultado.Add((new Faltante(ConfiguracionErrors.CodigoCarreraFueraDelConvenio, carrera.ToString()),
                    ConfiguracionErrors.CarreraFueraDelConvenio(u.UniversidadId, carrera)));
        }
        return resultado;
    }

    public static IReadOnlyList<UniversidadConConvenioVigenteVista> Vista(IEnumerable<Abstractions.UniversidadConConvenioVigente> catalogo)
        => catalogo.Select(u => new UniversidadConConvenioVigenteVista(u.UniversidadId, u.Carreras.Select(c => c.CarreraId).ToHashSet())).ToList();

    internal sealed record UniversidadConConvenioVigenteVista(Guid UniversidadId, IReadOnlySet<Guid> CarreraIds);
}
