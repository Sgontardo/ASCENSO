using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Renovaciones;

public sealed record RegistrarVentanaDeRenovacion(Guid EventoId, Guid ProgramaId, Guid PeriodoAcademicoId,
    string Periodo, DateTimeOffset Desde, DateTimeOffset Hasta, long Version = 1) : IRequest<Result>;

public interface IVentanasDeRenovacion
{
    Task<bool> GuardarAsync(RegistrarVentanaDeRenovacion evento, CancellationToken ct);
}

public sealed class RegistrarVentanaHandler(IVentanasDeRenovacion repo) : IRequestHandler<RegistrarVentanaDeRenovacion, Result>
{
    public async Task<Result> Handle(RegistrarVentanaDeRenovacion e, CancellationToken ct)
    {
        if (e.EventoId == Guid.Empty || e.ProgramaId == Guid.Empty || e.PeriodoAcademicoId == Guid.Empty ||
            e.Version <= 0 || e.Desde == default || e.Desde >= e.Hasta || PeriodoAcademico.Crear(e.Periodo).EsFallo)
            return Error.Validacion("Ventana de renovación inválida.");
        return await repo.GuardarAsync(e, ct) ? Result.Exito() : Error.Conflicto("La ventana contradice la versión registrada.");
    }
}
