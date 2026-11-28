using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Application.Postulantes;

public sealed record PerfilDto(
    Guid Id,
    string CuentaId,
    string TipoIdentificacion,
    string NumeroIdentificacion,
    string Correo,
    string Telefono,
    string Direccion,
    Guid UniversidadId,
    Guid CarreraId,
    string PeriodoAcademico,
    string CondicionAcademica,
    decimal? IngresoFamiliar,
    int? Integrantes,
    DateTimeOffset CreadoEn,
    DateTimeOffset ActualizadoEn)
{
    public static PerfilDto Desde(Postulante postulante, bool incluirSocioeconomicos) => new(
        postulante.Id.Valor,
        postulante.CuentaId.Valor,
        postulante.Identificacion.Tipo.ToString(),
        postulante.Identificacion.NumeroNormalizado,
        postulante.Contacto.Correo,
        postulante.Contacto.Telefono,
        postulante.Contacto.Direccion,
        postulante.Academicos.UniversidadId.Valor,
        postulante.Academicos.CarreraId.Valor,
        postulante.Academicos.PeriodoAcademico,
        postulante.Academicos.CondicionAcademica.ToString(),
        incluirSocioeconomicos ? postulante.Socioeconomicos.IngresoFamiliar : null,
        incluirSocioeconomicos ? postulante.Socioeconomicos.Integrantes : null,
        postulante.CreadoEn,
        postulante.ActualizadoEn);
}
