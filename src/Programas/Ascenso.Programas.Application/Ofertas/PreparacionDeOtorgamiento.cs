using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Ofertas;

public static class ErroresDePreparacion
{
    public static readonly Error NoEncontrado = new("Otorgamiento.NoEncontrado", "No se encontró la información de la oferta.");
    public static readonly Error NoDisponible = new("Otorgamiento.NoDisponible", "La selección no está disponible.");
    public static readonly Error DobleBeneficio = new("NoDobleBeneficio", "El postulante ya recibe un beneficio incompatible.");
    public static readonly Error SinCosto = new("CostoDeMatriculaFaltante", "Falta el costo del periodo.");
}

public sealed record CartaDeSeleccion(string NombreDelPostulante, string Identificacion, string Programa,
    string Universidad, string Carrera, string Cobertura, string[] Condiciones);

public sealed record PreparacionDeEmision(Guid CicloId, Guid PostulanteId, Guid UniversidadId, Guid CarreraId,
    Guid PeriodoAcademicoId, string Origen, string TipoDeCobertura, decimal Monto, decimal? CostoDeReferencia,
    bool PermiteAcumulacion, int DiasParaResponder, int DuracionEnPeriodos, bool ExigeCompromiso, CartaDeSeleccion Carta);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record PrepararEmision(Guid ProgramaId, Guid PostulacionId, Guid ActorId, string Rol)
    : IRequest<Result<PreparacionDeEmision>>;

public sealed class PrepararEmisionHandler(IPostulacionesSeleccionadasReader seleccionadas,
    IProgramaRepository programas, IBecasVigentesReader becas, IUniversidadAliadaRepository universidades)
    : IRequestHandler<PrepararEmision, Result<PreparacionDeEmision>>
{
    public async Task<Result<PreparacionDeEmision>> Handle(PrepararEmision actor, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(actor.ProgramaId, ct);
        if (programa is null) return Result.Failure<PreparacionDeEmision>(ErroresDePreparacion.NoEncontrado);
        if (actor.ActorId == Guid.Empty || (actor.Rol != TiposDeUsuario.Direccion
            && (actor.Rol != TiposDeUsuario.Coordinador || !programa.EsResponsable(actor.ActorId))))
            return Result.Failure<PreparacionDeEmision>(ProgramaErrors.AccesoDenegado);

        var seleccion = await seleccionadas.ObtenerAsync(actor.PostulacionId, ct);
        if (seleccion is null || seleccion.ProgramaId != actor.ProgramaId)
            return Result.Failure<PreparacionDeEmision>(ErroresDePreparacion.NoEncontrado);
        if (seleccion.TieneDiscrepancia || programa.Estado != EstadoPrograma.Vigente
            || programa.Configuracion?.Plazos?.DiasParaResponderOferta is not { } dias)
            return Result.Failure<PreparacionDeEmision>(ErroresDePreparacion.NoDisponible);

        var vigentes = await becas.DelPostulanteAsync(seleccion.PostulanteId, null, ct);
        if (ServicioDeNoDobleBeneficio.Verificar(vigentes, programa.Cobertura is CoberturaTotal,
            programa.PermiteAcumulacion, seleccion.PeriodoAcademicoId).Impide)
            return Result.Failure<PreparacionDeEmision>(ErroresDePreparacion.DobleBeneficio);

        var universidad = await universidades.ObtenerPorIdAsync(seleccion.UniversidadId, ct);
        if (universidad is null) return Result.Failure<PreparacionDeEmision>(ErroresDePreparacion.NoEncontrado);
        var costo = universidad.ObtenerCosto(seleccion.CarreraId, seleccion.PeriodoAcademicoId)?.Monto;
        var monto = CalculadoraDeMontoDeOferta.Calcular(programa.Cobertura, costo);
        if (monto.EsFallo) return Result.Failure<PreparacionDeEmision>(ErroresDePreparacion.SinCosto);

        var carta = new CartaDeSeleccion(seleccion.NombreDelPostulante, seleccion.Identificacion, programa.Nombre.Valor,
            universidad.Nombre.Valor, universidad.Carreras.FirstOrDefault(c => c.Id == seleccion.CarreraId)?.Nombre.Valor ?? "—",
            TextosDeLaCarta.TextoDeCobertura(programa.Cobertura),
            programa.Configuracion.Condiciones.Select(TextosDeLaCarta.TextoDeCondicion).ToArray());
        return Result.Success(new PreparacionDeEmision(seleccion.CicloId, seleccion.PostulanteId, seleccion.UniversidadId,
            seleccion.CarreraId, seleccion.PeriodoAcademicoId, seleccion.Origen.ToString(), programa.Cobertura.Tipo.ToString(),
            monto.Valor.Valor, costo?.Valor, programa.PermiteAcumulacion, dias, programa.Duracion.Valor, programa.ExigeCompromiso, carta));
    }
}

public sealed record PreparacionDeAceptacion(Guid? BecarioId, Guid CoordinadorId, string? Obligaciones, int? DiasParaEntregar);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record PrepararAceptacionDeOferta(Guid ProgramaId, Guid OfertaId, Guid PostulanteId,
    Guid PeriodoAcademicoId, bool CoberturaTotal) : IRequest<Result<PreparacionDeAceptacion>>;

public sealed class PrepararAceptacionDeOfertaHandler(IProgramaRepository programas, IBecasVigentesReader becas,
    IBecarioRepository becarios) : IRequestHandler<PrepararAceptacionDeOferta, Result<PreparacionDeAceptacion>>
{
    public async Task<Result<PreparacionDeAceptacion>> Handle(PrepararAceptacionDeOferta oferta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(oferta.ProgramaId, ct);
        if (programa is null) return Result.Failure<PreparacionDeAceptacion>(ErroresDePreparacion.NoEncontrado);
        var vigentes = await becas.DelPostulanteAsync(oferta.PostulanteId, oferta.OfertaId, ct);
        if (ServicioDeNoDobleBeneficio.Verificar(vigentes, oferta.CoberturaTotal, true, oferta.PeriodoAcademicoId).Impide)
            return Result.Failure<PreparacionDeAceptacion>(ErroresDePreparacion.DobleBeneficio);

        var becario = await becarios.ObtenerPorPostulanteAsync(oferta.PostulanteId, ct);
        return Result.Success(new PreparacionDeAceptacion(becario?.Id, programa.CoordinadorId,
            programa.Configuracion?.TextoDelCompromiso, programa.Configuracion?.Plazos?.DiasParaEntregarCompromiso));
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ValidarRevisionDeGestion(Guid ProgramaId, Guid ActorId, Guid PostulanteId) : IRequest<Result>;

public sealed class ValidarRevisionDeGestionHandler(IProgramaRepository programas, IConflictosDeInteres conflictos)
    : IRequestHandler<ValidarRevisionDeGestion, Result>
{
    public async Task<Result> Handle(ValidarRevisionDeGestion revision, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(revision.ProgramaId, ct);
        if (programa is null) return Result.Failure(ErroresDePreparacion.NoEncontrado);
        if (!programa.EsResponsable(revision.ActorId)
            || await conflictos.TieneConflictoAsync(revision.ActorId, revision.PostulanteId, ct))
            return Result.Failure(ProgramaErrors.AccesoDenegado);
        return Result.Success();
    }
}

public sealed record TitularDeCompromiso(string Programa, string Identificacion);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarTitularDeCompromiso(Guid ProgramaId, Guid PostulacionId, Guid PostulanteId)
    : IRequest<Result<TitularDeCompromiso>>;

public sealed class ConsultarTitularDeCompromisoHandler(IProgramaRepository programas, IBecarioRepository becarios,
    IPostulacionesSeleccionadasReader seleccionadas) : IRequestHandler<ConsultarTitularDeCompromiso, Result<TitularDeCompromiso>>
{
    public async Task<Result<TitularDeCompromiso>> Handle(ConsultarTitularDeCompromiso datos, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(datos.ProgramaId, ct);
        if (programa is null) return Result.Failure<TitularDeCompromiso>(ErroresDePreparacion.NoEncontrado);
        var becario = await becarios.ObtenerPorPostulanteAsync(datos.PostulanteId, ct);
        var identificacion = becario?.Identificacion ?? await seleccionadas.IdentificacionDelTitularAsync(
            datos.PostulacionId, datos.ProgramaId, datos.PostulanteId, ct);
        return Result.Success(new TitularDeCompromiso(programa.Nombre.Valor, identificacion ?? "—"));
    }
}
