using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Domain.Historial;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Historial;

// ── Modelo de lectura (CQRS) ───────────────────────────────────────────────────

/// <summary>HU-39: postulación en el historial, con el estado del PRD y su motivo (No elegible, Rechazada o Retirada).</summary>
public sealed record PostulacionHistorica(
    Guid PostulacionId,
    Guid PostulanteId,
    string Identificacion,
    Guid ProgramaId,
    Guid CicloId,
    Guid? PeriodoAcademicoId,
    string Estado,
    string? Motivo,
    DateTimeOffset RecibidaEn);

public sealed record CumplimientoPorPeriodo(Guid PeriodoAcademicoId, string Resultado, DateTimeOffset RegistradoEn);

/// <summary>HU-39: beca en el historial (montos, total desembolsado, cumplimiento y motivo de finalización).</summary>
public sealed record BecaHistorica(
    Guid BecaId,
    Guid PostulanteId,
    string Identificacion,
    Guid ProgramaId,
    Guid PeriodoAcademicoId,
    string Cobertura,
    bool EsCompleta,
    string Estado,
    decimal MontoPorPeriodo,
    decimal TotalDesembolsado,
    string? Motivo,
    DateTimeOffset OtorgadaEn,
    IReadOnlyList<CumplimientoPorPeriodo> Cumplimiento);

public sealed record HistorialEncontrado(IReadOnlyList<PostulacionHistorica> Postulaciones, IReadOnlyList<BecaHistorica> Becas);

/// <summary>HU-39: puerto del modelo de lectura <c>historial_de_becas</c>.</summary>
public interface IHistorialDeBecas
{
    /// <summary>Inserta la postulación o actualiza su estado y motivo (conserva la fecha de recepción).</summary>
    Task ProyectarPostulacionAsync(PostulacionHistorica postulacion, CancellationToken ct = default);

    /// <summary>Inserta la beca o actualiza su estado (conserva montos acumulados y cumplimiento).</summary>
    Task ProyectarBecaAsync(BecaHistorica beca, CancellationToken ct = default);

    /// <summary>Criterios combinados con Y; los nulos no filtran.</summary>
    Task<HistorialEncontrado> BuscarAsync(string? identificacion, Guid? programaId, Guid? periodoAcademicoId, CancellationToken ct = default);
}

// ── Consulta (pasos 1–4, FA-1 a FA-4) ──────────────────────────────────────────

public sealed record ElementoDelHistorialDto(
    string Tipo,
    Guid Id,
    Guid ProgramaId,
    Guid? CicloId,
    Guid? PeriodoAcademicoId,
    string Estado,
    string? Cobertura,
    string? Motivo,
    decimal? MontoPorPeriodo,
    decimal? TotalDesembolsado,
    IReadOnlyList<CumplimientoPorPeriodo>? Cumplimiento,
    DateTimeOffset Fecha,
    bool DetalleLimitado);

/// <summary>Paso 4 (CA-39.3): ¿tiene hoy una beca vigente? ¿alguna de cobertura completa? (insumo de la HU-02).</summary>
public sealed record BecaVigenteDto(bool TieneBecaVigente, bool DeCoberturaCompleta, IReadOnlyList<string> Coberturas);

public sealed record HistorialDeBecasDto(IReadOnlyList<ElementoDelHistorialDto> Elementos, BecaVigenteDto? BecaVigente);

[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador, TiposDeUsuario.Direccion, TiposDeUsuario.AdministradorFinanciero)]
[RequierePermiso(PermisosDeProgramas.ConsultarBitacora, PermisosDeProgramas.VerConsolidadoInstitucional,
    PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record HistorialDeBecasQuery(string? Identificacion, Guid? ProgramaId, Guid? PeriodoAcademicoId) : IRequest<Result<HistorialDeBecasDto>>;

public sealed class HistorialDeBecasValidator : AbstractValidator<HistorialDeBecasQuery>
{
    public HistorialDeBecasValidator()
    {
        RuleFor(q => q).Must(q => !string.IsNullOrWhiteSpace(q.Identificacion) || q.ProgramaId is not null || q.PeriodoAcademicoId is not null)
            .WithName("Criterio").WithMessage("Indique la identificación, el programa o el periodo académico.");
    }
}

public sealed class HistorialDeBecasHandler : IRequestHandler<HistorialDeBecasQuery, Result<HistorialDeBecasDto>>
{
    private readonly IHistorialDeBecas _historial;
    private readonly IVistaDePresupuesto _vista;
    private readonly IUsuarioActual _actual;

    public HistorialDeBecasHandler(IHistorialDeBecas historial, IVistaDePresupuesto vista, IUsuarioActual actual)
    {
        _historial = historial;
        _vista = vista;
        _actual = actual;
    }

    public async Task<Result<HistorialDeBecasDto>> Handle(HistorialDeBecasQuery query, CancellationToken ct)
    {
        var esCoordinador = string.Equals(_actual.Rol, TiposDeUsuario.Coordinador, StringComparison.OrdinalIgnoreCase);
        var propios = esCoordinador ? (await _vista.ListarAsync(_actual.UsuarioId, ct)).Select(p => p.ProgramaId) : [];
        var politica = PoliticaDeVisibilidadDelHistorial.Para(_actual.Rol, propios);

        var identificacion = string.IsNullOrWhiteSpace(query.Identificacion) ? null : query.Identificacion.Trim();
        var encontrado = await _historial.BuscarAsync(identificacion, query.ProgramaId, query.PeriodoAcademicoId, ct);

        var elementos = encontrado.Postulaciones.Select(p =>
            {
                var completa = politica.VisibilidadDe(p.ProgramaId) == VisibilidadDelHistorial.Completa;
                return new ElementoDelHistorialDto("Postulacion", p.PostulacionId, p.ProgramaId, p.CicloId, p.PeriodoAcademicoId, p.Estado, null,
                    completa ? p.Motivo : null, null, null, null, p.RecibidaEn, !completa);
            })
            .Concat(encontrado.Becas.Select(b =>
            {
                var completa = politica.VisibilidadDe(b.ProgramaId) == VisibilidadDelHistorial.Completa;      // FA-2, CA-39.4
                return new ElementoDelHistorialDto("Beca", b.BecaId, b.ProgramaId, null, b.PeriodoAcademicoId, b.Estado, b.Cobertura,
                    completa ? b.Motivo : null, completa ? b.MontoPorPeriodo : null, completa ? b.TotalDesembolsado : null,
                    completa ? b.Cumplimiento : null, b.OtorgadaEn, !completa);
            }))
            .OrderBy(e => e.Fecha)
            .ToList();

        BecaVigenteDto? vigente = null;
        if (identificacion is not null)
        {
            var vigentes = encontrado.Becas.Where(b => EstadosDeBeca.EsVigente(b.Estado)).ToList();
            vigente = new BecaVigenteDto(vigentes.Count > 0, vigentes.Any(b => b.EsCompleta), vigentes.Select(b => b.Cobertura).Distinct().ToList());
        }

        return Result.Success(new HistorialDeBecasDto(elementos, vigente));
    }
}

// ── Proyector de los eventos propios ───────────────────────────────────────────

/// <summary>
/// HU-39: proyecta en el historial, en la misma transacción, las postulaciones Otorgadas (OfertaEmitida), las rechazadas
/// por doble beneficio y las becas Otorgadas (OfertaAceptada). Los eventos de otras áreas los proyecta la infraestructura.
/// </summary>
public sealed class ProyectorDelHistorial :
    INotificationHandler<DomainEventNotification<OfertaEmitida>>,
    INotificationHandler<DomainEventNotification<PostulacionRechazadaPorDobleBeneficio>>,
    INotificationHandler<DomainEventNotification<OfertaAceptada>>
{
    private readonly IHistorialDeBecas _historial;
    private readonly IPostulacionesSeleccionadasReader _seleccionadas;
    private readonly IOfertaRepository _ofertas;

    public ProyectorDelHistorial(IHistorialDeBecas historial, IPostulacionesSeleccionadasReader seleccionadas, IOfertaRepository ofertas)
    {
        _historial = historial;
        _seleccionadas = seleccionadas;
        _ofertas = ofertas;
    }

    public async Task Handle(DomainEventNotification<OfertaEmitida> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        await _historial.ProyectarPostulacionAsync(new PostulacionHistorica(e.PostulacionId, e.PostulanteId, await IdentificacionAsync(e.PostulacionId, ct),
            e.ProgramaId, e.CicloId, e.PeriodoAcademicoId, "Otorgada", null, e.OcurridoEn), ct);
    }

    public async Task Handle(DomainEventNotification<PostulacionRechazadaPorDobleBeneficio> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        await _historial.ProyectarPostulacionAsync(new PostulacionHistorica(e.PostulacionId, e.PostulanteId, await IdentificacionAsync(e.PostulacionId, ct),
            e.ProgramaId, e.CicloId, null, "Rechazada", "no doble beneficio", e.OcurridoEn), ct);
    }

    public async Task Handle(DomainEventNotification<OfertaAceptada> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        var oferta = await _ofertas.ObtenerPorIdAsync(e.OfertaId, ct);
        var cobertura = oferta?.TipoDeCobertura.ToString() ?? "—";
        await _historial.ProyectarBecaAsync(new BecaHistorica(e.BecaId, e.PostulanteId, await IdentificacionAsync(e.PostulacionId, ct), e.ProgramaId,
            e.PeriodoAcademicoId, cobertura, oferta?.TipoDeCobertura == TipoCobertura.Total, EstadosDeBeca.Otorgada, e.MontoPorPeriodo, 0m, null,
            e.OcurridoEn, []), ct);
    }

    private async Task<string> IdentificacionAsync(Guid postulacionId, CancellationToken ct)
        => await _seleccionadas.IdentificacionAsync(postulacionId, ct) ?? string.Empty;
}
