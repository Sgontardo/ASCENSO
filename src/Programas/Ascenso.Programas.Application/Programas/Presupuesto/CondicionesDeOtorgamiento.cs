using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Presupuesto;

public sealed record CicloParaOtorgamiento(Guid Id, Guid ProgramaId, Guid PeriodoAcademicoId, int Cupo);
public sealed record PostulacionParaOtorgamiento(Guid Id, Guid CicloId, Guid ProgramaId, Guid UniversidadId, Guid CarreraId);
public sealed record DatosParaOtorgamiento(CicloParaOtorgamiento Ciclo, IReadOnlyList<PostulacionParaOtorgamiento> Postulaciones);

public interface IPostulacionesParaOtorgamiento
{
    Task<Result<DatosParaOtorgamiento>> ObtenerAsync(Guid cicloId, CancellationToken ct);
}

public sealed record MontoEstimadoPorPostulacion(Guid PostulacionId, decimal MontoEstimado);
public sealed record CondicionesDeOtorgamientoDto(int CupoDelCiclo, decimal PresupuestoDisponible,
    IReadOnlyList<MontoEstimadoPorPostulacion> MontosEstimados);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarCondicionesDeOtorgamiento(Guid ProgramaId, Guid CicloId, IReadOnlyList<Guid>? PostulacionIds)
    : IRequest<Result<CondicionesDeOtorgamientoDto>>;

public sealed class ConsultarCondicionesDeOtorgamientoValidator : AbstractValidator<ConsultarCondicionesDeOtorgamiento>
{
    public ConsultarCondicionesDeOtorgamientoValidator()
    {
        RuleFor(consulta => consulta.ProgramaId).NotEmpty();
        RuleFor(consulta => consulta.CicloId).NotEmpty();
        RuleFor(consulta => consulta.PostulacionIds).NotNull();
        RuleForEach(consulta => consulta.PostulacionIds).NotEmpty();
    }
}

public sealed class ConsultarCondicionesDeOtorgamientoHandler(IProgramaDeBecaRepository programas,
    IPostulacionesParaOtorgamiento postulaciones, IUniversidadAliadaRepository universidades)
    : IRequestHandler<ConsultarCondicionesDeOtorgamiento, Result<CondicionesDeOtorgamientoDto>>
{
    public async Task<Result<CondicionesDeOtorgamientoDto>> Handle(ConsultarCondicionesDeOtorgamiento consulta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(consulta.ProgramaId, ct);
        if (programa is null) return Fallo(ProgramaErrors.NoEncontrado);
        if (programa.Estado != EstadoPrograma.Vigente) return Fallo(ProgramaErrors.NoVigente);

        var datos = await postulaciones.ObtenerAsync(consulta.CicloId, ct);
        if (datos.EsFallo) return Fallo(datos.Error);

        var ciclo = datos.Valor.Ciclo;
        if (ciclo.Id != consulta.CicloId || ciclo.ProgramaId != programa.Id)
            return Fallo(new Error("Otorgamiento.CicloNoEncontrado", "El ciclo no pertenece al programa solicitado."));

        var candidaturas = datos.Valor.Postulaciones
            .Where(p => p.CicloId == ciclo.Id && p.ProgramaId == programa.Id)
            .ToLookup(p => p.Id);
        var montos = new List<MontoEstimadoPorPostulacion>();
        var universidadesPorId = new Dictionary<Guid, UniversidadAliada>();
        foreach (var id in consulta.PostulacionIds!.Distinct())
        {
            var coincidencias = candidaturas[id];
            if (coincidencias.Count() != 1)
                return Fallo(new Error("Otorgamiento.PostulacionNoDisponible",
                    "La postulación no está disponible en el catálogo de evaluación del ciclo.",
                    [new("postulacionId", id.ToString())]));

            var postulacion = coincidencias.Single();
            Dinero? costo = null;
            if (programa.Cobertura is not CoberturaMontoFijo)
            {
                if (!universidadesPorId.TryGetValue(postulacion.UniversidadId, out var universidad))
                {
                    universidad = await universidades.ObtenerPorIdAsync(postulacion.UniversidadId, ct);
                    if (universidad is null) return Fallo(UniversidadErrors.NoEncontrada);
                    universidadesPorId.Add(postulacion.UniversidadId, universidad);
                }
                costo = universidad.ObtenerCosto(postulacion.CarreraId, ciclo.PeriodoAcademicoId)?.Monto;
            }

            var monto = CalculadoraDeMontoDeOferta.Calcular(programa.Cobertura, costo);
            if (monto.EsFallo)
                return Fallo(monto.Error with { Detalles = [new("postulacionId", id.ToString())] });

            montos.Add(new MontoEstimadoPorPostulacion(id, monto.Valor.Valor));
        }

        return Result.Success(new CondicionesDeOtorgamientoDto(
            Math.Min(ciclo.Cupo, programa.CupoDisponible), programa.Disponible.Valor, montos));
    }

    private static Result<CondicionesDeOtorgamientoDto> Fallo(Error error) =>
        Result.Failure<CondicionesDeOtorgamientoDto>(error);
}
