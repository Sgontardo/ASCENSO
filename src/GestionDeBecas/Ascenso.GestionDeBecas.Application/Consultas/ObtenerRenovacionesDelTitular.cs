using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Consultas;

public sealed record RenovacionDto(Guid Id, Guid PeriodoAcademicoId, string Periodo, decimal? Monto,
    string? Moneda, string Estado, string ResultadoDeReserva)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool EnCurso { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public decimal? Disponible { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Duplicada { get; init; }
}

public sealed record VentanaDeRenovacionDto(DateTimeOffset Desde, DateTimeOffset Hasta, bool Abierta);

public sealed record RenovacionesDeBecaDto(Guid BecaId, string EstadoDeBeca, int PeriodosRestantes,
    IReadOnlyList<RenovacionDto> Solicitudes)
{
    public bool PuedeSolicitar => MotivoNoElegibilidad == null;
    public string? MotivoNoElegibilidad { get; init; }
    public string? PeriodoSiguiente { get; init; }
    public Guid? PeriodoAcademicoId { get; init; }
    public decimal? MontoEstimado { get; init; }
    public string? Moneda { get; init; }
    public VentanaDeRenovacionDto? Ventana { get; init; }
    public RenovacionDto? SolicitudExistente => Solicitudes.FirstOrDefault(r => r.PeriodoAcademicoId == PeriodoAcademicoId);
}

public sealed record ObtenerRenovacionesDelTitular(Guid BecaId, Guid Titular) : IConsulta<RenovacionesDeBecaDto>;

public sealed class ObtenerRenovacionesDelTitularHandler(IBecasQueries consultas)
    : IRequestHandler<ObtenerRenovacionesDelTitular, Result<RenovacionesDeBecaDto>>
{
    public async Task<Result<RenovacionesDeBecaDto>> Handle(ObtenerRenovacionesDelTitular request, CancellationToken ct)
    {
        if (request.BecaId == Guid.Empty || request.Titular == Guid.Empty)
            return Error.Validacion("El identificador de beca y el titular son obligatorios.");

        var renovaciones = await consultas.ObtenerRenovacionesDelTitularAsync(new BecaId(request.BecaId),
            new PersonaId(request.Titular), ct);
        return renovaciones is null
            ? Error.NoEncontrado("No existe la beca para el titular autenticado.")
            : Result.Exito(renovaciones);
    }
}
