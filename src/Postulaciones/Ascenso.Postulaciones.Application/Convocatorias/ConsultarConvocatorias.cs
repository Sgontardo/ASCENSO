using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Convocatorias;

public sealed record PerfilAcademicoParaConvocatoria(Guid UniversidadId, Guid CarreraId);

public sealed record ConvocatoriaLeida(Guid Id, Guid ProgramaId, string Periodo, DateTimeOffset Apertura,
    DateTimeOffset Cierre, int Cupo, ElegibilidadHeredada Elegibilidad);
public sealed record DetalleConvocatoriaLeido(ConvocatoriaLeida Convocatoria, DateTimeOffset LimiteSubsanacion,
    decimal? PromedioMinimo, decimal? UmbralIngreso, IReadOnlyList<DocumentoRequerido> Documentos);

public interface IConsultaDeConvocatorias
{
    Task<IReadOnlyList<ConvocatoriaLeida>> AbiertasAsync(DateTimeOffset ahora, CancellationToken ct);
    Task<IReadOnlyList<ConvocatoriaLeida>> ProximasAsync(DateTimeOffset ahora, CancellationToken ct);
    Task<DetalleConvocatoriaLeido?> DetalleAsync(Guid id, DateTimeOffset ahora, CancellationToken ct);
    Task<PerfilAcademicoParaConvocatoria?> PerfilAsync(string cuentaId, CancellationToken ct);
}

public sealed record ConvocatoriaResumenDto(Guid Id, Guid ProgramaId, string? Programa, string Periodo,
    DateTimeOffset Apertura, DateTimeOffset Cierre, int Cupo, string Cobertura, int? PorcentajeCobertura,
    decimal? MontoCobertura, IReadOnlyList<UniversidadDelCiclo> Universidades,
    string? Elegibilidad, bool? PuedePostular, bool RequierePerfil, string? MensajeElegibilidad);

public sealed record ConvocatoriaDetalleDto(Guid Id, Guid ProgramaId, string? Programa, string Periodo,
    DateTimeOffset Apertura, DateTimeOffset Cierre, int Cupo, string Cobertura, int? PorcentajeCobertura,
    decimal? MontoCobertura, IReadOnlyList<UniversidadDelCiclo> Universidades,
    string? Elegibilidad, bool? PuedePostular, bool RequierePerfil, string? MensajeElegibilidad,
    DateTimeOffset LimiteSubsanacion, decimal? PromedioMinimo, decimal? UmbralIngreso,
    IReadOnlyList<DocumentoRequerido> Documentos)
{
    internal static ConvocatoriaDetalleDto Desde(ConvocatoriaResumenDto resumen, DetalleConvocatoriaLeido detalle) =>
        new(resumen.Id, resumen.ProgramaId, resumen.Programa, resumen.Periodo, resumen.Apertura, resumen.Cierre,
            resumen.Cupo, resumen.Cobertura, resumen.PorcentajeCobertura, resumen.MontoCobertura,
            resumen.Universidades, resumen.Elegibilidad, resumen.PuedePostular, resumen.RequierePerfil,
            resumen.MensajeElegibilidad, detalle.LimiteSubsanacion, detalle.PromedioMinimo, detalle.UmbralIngreso,
            detalle.Documentos);
}

public sealed record ConvocatoriasDto(IReadOnlyList<ConvocatoriaResumenDto> Abiertas,
    IReadOnlyList<ConvocatoriaResumenDto> Proximas);

public sealed record ListarConvocatoriasQuery : IConsulta<ConvocatoriasDto>;
public sealed record DetalleConvocatoriaQuery(Guid Id) : IConsulta<ConvocatoriaDetalleDto>;

public sealed class ConsultarConvocatorias(IConsultaDeConvocatorias consulta, IContextoDeUsuario usuario, IReloj reloj)
    : IRequestHandler<ListarConvocatoriasQuery, Result<ConvocatoriasDto>>,
      IRequestHandler<DetalleConvocatoriaQuery, Result<ConvocatoriaDetalleDto>>
{
    public async Task<Result<ConvocatoriasDto>> Handle(ListarConvocatoriasQuery request, CancellationToken ct)
    {
        var ahora = reloj.AhoraUtc;
        var abiertas = await consulta.AbiertasAsync(ahora, ct);
        if (abiertas.Count == 0)
        {
            var proximas = await consulta.ProximasAsync(ahora, ct);
            return new ConvocatoriasDto([], proximas.Select(c => Resumen(c, false, null)).ToArray());
        }

        var perfil = await ObtenerPerfilAsync(ct);
        return new ConvocatoriasDto(abiertas.Select(c => Resumen(c, usuario.EsPostulante, perfil)).ToArray(), []);
    }

    public async Task<Result<ConvocatoriaDetalleDto>> Handle(DetalleConvocatoriaQuery request, CancellationToken ct)
    {
        var detalle = await consulta.DetalleAsync(request.Id, reloj.AhoraUtc, ct);
        if (detalle is null)
            return Error.NoEncontrado("Convocatoria.NoDisponible", "La convocatoria no está disponible.");

        return ConvocatoriaDetalleDto.Desde(
            Resumen(detalle.Convocatoria, usuario.EsPostulante, await ObtenerPerfilAsync(ct)), detalle);
    }

    private Task<PerfilAcademicoParaConvocatoria?> ObtenerPerfilAsync(CancellationToken ct) =>
        usuario.EsPostulante && usuario.CuentaId is { Length: > 0 } cuentaId
            ? consulta.PerfilAsync(cuentaId, ct)
            : Task.FromResult<PerfilAcademicoParaConvocatoria?>(null);

    private static ConvocatoriaResumenDto Resumen(ConvocatoriaLeida c, bool esPostulante,
        PerfilAcademicoParaConvocatoria? perfil)
    {
        var copia = c.Elegibilidad;
        var indicador = perfil is null ? (ResultadoDeElegibilidad?)null
            : IndicadorDeElegibilidad.Calcular(copia, perfil.UniversidadId, perfil.CarreraId);
        return new(c.Id, c.ProgramaId, copia.NombrePrograma, c.Periodo, c.Apertura, c.Cierre, c.Cupo,
            copia.Cobertura, copia.PorcentajeCobertura, copia.MontoCobertura,
            copia.Universidades ?? copia.UniversidadesIds.Select(id => new UniversidadDelCiclo(id, [])).ToArray(),
            indicador?.ToString(), esPostulante ? indicador == ResultadoDeElegibilidad.Elegible : null,
            esPostulante && perfil is null, indicador switch
            {
                ResultadoDeElegibilidad.Elegible => "Tu universidad y tu carrera son elegibles.",
                ResultadoDeElegibilidad.UniversidadNoElegible or ResultadoDeElegibilidad.CarreraNoElegible =>
                    "Tu carrera no es elegible en este programa",
                _ => null
            });
    }
}
