using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>HU-44 FA-5: bandeja "Desembolsos por resolver" (Fallidos y Devueltos sin reprogramación ni cancelación).</summary>
public sealed record ObtenerDesembolsosPorResolver(Guid? ProgramaId = null)
    : IConsulta<IReadOnlyList<DesembolsoPorResolverDto>>;

public sealed class ObtenerDesembolsosPorResolverHandler
    : IRequestHandler<ObtenerDesembolsosPorResolver, Result<IReadOnlyList<DesembolsoPorResolverDto>>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IDesembolsosPorResolverQueries _queries;

    public ObtenerDesembolsosPorResolverHandler(IUsuarioActual usuario, IDesembolsosPorResolverQueries queries)
    {
        _usuario = usuario;
        _queries = queries;
    }

    public async Task<Result<IReadOnlyList<DesembolsoPorResolverDto>>> Handle(
        ObtenerDesembolsosPorResolver consulta, CancellationToken ct)
    {
        var acceso = ConfirmacionMapeo.AutorizarAdministradorFinanciero(_usuario);
        if (acceso.EsFallo)
            return Result.Fallo<IReadOnlyList<DesembolsoPorResolverDto>>(acceso.Error);

        if (consulta.ProgramaId == Guid.Empty)
            return Error.Validacion("El identificador del programa no es válido.");

        var pendientes = await _queries.ObtenerPorResolverAsync(consulta.ProgramaId, ct);
        return Result.Exito(pendientes);
    }
}

/// <summary>HU-44 CA-44.6 (INV-CAL-13): consulta del total neto desembolsado (sin contar Fallidos ni lo Devuelto).</summary>
public sealed record ObtenerMontoDesembolsado(Guid? ProgramaId = null, Guid? BecaId = null)
    : IConsulta<MontoDesembolsadoDto>;

public sealed class ObtenerMontoDesembolsadoHandler
    : IRequestHandler<ObtenerMontoDesembolsado, Result<MontoDesembolsadoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IDesembolsosPorResolverQueries _queries;

    public ObtenerMontoDesembolsadoHandler(IUsuarioActual usuario, IDesembolsosPorResolverQueries queries)
    {
        _usuario = usuario;
        _queries = queries;
    }

    public async Task<Result<MontoDesembolsadoDto>> Handle(ObtenerMontoDesembolsado consulta, CancellationToken ct)
    {
        var acceso = ConfirmacionMapeo.AutorizarAdministradorFinanciero(_usuario);
        if (acceso.EsFallo)
            return Result.Fallo<MontoDesembolsadoDto>(acceso.Error);

        if (consulta.ProgramaId == Guid.Empty)
            return Error.Validacion("El identificador del programa no es válido.");
        if (consulta.BecaId == Guid.Empty)
            return Error.Validacion("El identificador de la beca no es válido.");

        var becaId = consulta.BecaId is { } b ? new BecaId(b) : (BecaId?)null;
        return Result.Exito(await _queries.ObtenerTotalDesembolsadoAsync(consulta.ProgramaId, becaId, ct));
    }
}

/// <summary>Proyección canónica de bandeja y desembolsado neto sobre el modelo de dominio.</summary>
public static class ProyeccionDeDesembolsosPorResolver
{
    public static IReadOnlyList<DesembolsoPorResolverDto> ParaBandeja(
        CalendarioDeDesembolsos calendario, Guid? programaId = null)
    {
        ArgumentNullException.ThrowIfNull(calendario);

        return calendario.PendientesDeResolver()
            .Select(d =>
            {
                var pendiente = d.MontoPendienteDeResolver();
                var fechaEvento = d.Estado == EstadoDesembolso.Fallido
                    ? d.Falla?.Fecha ?? d.FechaProgramada
                    : d.Devolucion?.Fecha ?? d.FechaProgramada;
                var motivo = d.Estado == EstadoDesembolso.Fallido
                    ? d.Falla?.Motivo.Valor ?? string.Empty
                    : d.Devolucion?.Motivo.Valor ?? string.Empty;

                return new DesembolsoPorResolverDto(
                    d.Id.Valor,
                    calendario.BecaId.Valor,
                    calendario.BecarioId.Valor,
                    programaId,
                    d.Estado.ToString(),
                    pendiente.Monto,
                    pendiente.Moneda,
                    d.FechaProgramada,
                    fechaEvento,
                    motivo,
                    d.Devolucion?.Referencia,
                    d.Destinatario.Tipo.ToString(),
                    d.Destinatario.Id);
            })
            .ToList();
    }

    public static MontoDesembolsadoDto TotalDesembolsado(
        IEnumerable<CalendarioDeDesembolsos> calendarios, string monedaPorDefecto = "USD")
    {
        ArgumentNullException.ThrowIfNull(calendarios);
        var lista = calendarios.ToList();
        if (lista.Count == 0)
            return new MontoDesembolsadoDto(0m, monedaPorDefecto);

        var moneda = lista[0].MontoAprobadoDelPeriodo.Moneda;
        var suma = lista.Aggregate(Dinero.Cero(moneda), (acc, c) => acc + c.Desembolsado());
        return new MontoDesembolsadoDto(suma.Monto, suma.Moneda);
    }
}
