using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulantes;

public sealed record PerfilDePostulanteRegistrado(
    Guid EventoId,
    PostulanteId PostulanteId,
    CuentaId CuentaId,
    string Identificacion,
    DateTimeOffset OcurridoEn) : IEventoDeDominio;

public sealed record PerfilDePostulanteActualizado(
    Guid EventoId,
    PostulanteId PostulanteId,
    CuentaId CuentaId,
    string Identificacion,
    IReadOnlyList<string> CamposCambiados,
    DateTimeOffset OcurridoEn) : IEventoDeDominio;
