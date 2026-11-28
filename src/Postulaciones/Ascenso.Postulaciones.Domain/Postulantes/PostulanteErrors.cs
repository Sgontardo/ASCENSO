using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulantes;

public static class PostulanteErrors
{
    public static readonly Error NoEncontrado = Error.NoEncontrado(
        "Perfil.NoEncontrado",
        "No se encontró el perfil del postulante.");

    public static readonly Error CuentaYaTienePerfil = Error.Conflicto(
        "Perfil.CuentaYaTienePerfil",
        "La cuenta ya tiene un perfil registrado; debe actualizar el perfil existente.");

    public static readonly Error IdentificacionDuplicada = Error.ReglaDeNegocio(
        "Perfil.IdentificacionDuplicada",
        "Ya existe un perfil registrado con esa identificación.");

    public static readonly Error Concurrencia = Error.Conflicto(
        "Perfil.Concurrencia",
        "El perfil fue modificado por otra solicitud; vuelva a cargarlo e intente de nuevo.");

    public static readonly Error UniversidadOCarreraNoElegible = Error.ReglaDeNegocio(
        "Perfil.UniversidadOCarreraNoElegible",
        "Solo pueden postular estudiantes de universidades aliadas con convenio vigente en carreras de su convenio.");

    public static readonly Error TipoIdentificacionInvalido = Error.Validacion(
        "Perfil.TipoIdentificacionInvalido",
        "El tipo de identificación debe ser V, E o P.");

    public static readonly Error NumeroIdentificacionRequerido = Error.Validacion(
        "Perfil.NumeroIdentificacionRequerido",
        "El número de identificación es obligatorio.");

    public static readonly Error NumeroIdentificacionInvalido = Error.Validacion(
        "Perfil.NumeroIdentificacionInvalido",
        "El número de identificación debe contener solo dígitos para tipos V y E.");

    public static readonly Error CorreoInvalido = Error.Validacion(
        "Perfil.CorreoInvalido",
        "El correo electrónico es obligatorio y debe tener un formato válido.");

    public static readonly Error TelefonoRequerido = Error.Validacion(
        "Perfil.TelefonoRequerido",
        "El teléfono es obligatorio.");

    public static readonly Error DireccionRequerida = Error.Validacion(
        "Perfil.DireccionRequerida",
        "La dirección es obligatoria.");

    public static readonly Error UniversidadRequerida = Error.Validacion(
        "Perfil.UniversidadRequerida",
        "La universidad es obligatoria.");

    public static readonly Error CarreraRequerida = Error.Validacion(
        "Perfil.CarreraRequerida",
        "La carrera es obligatoria.");

    public static readonly Error PeriodoAcademicoRequerido = Error.Validacion(
        "Perfil.PeriodoAcademicoRequerido",
        "El período académico es obligatorio.");

    public static readonly Error CondicionAcademicaInvalida = Error.Validacion(
        "Perfil.CondicionAcademicaInvalida",
        "La condición académica debe ser Matriculado o Admitido.");

    public static readonly Error IngresoNegativo = Error.Validacion(
        "Perfil.IngresoNegativo",
        "El ingreso familiar debe ser mayor o igual a cero.");

    public static readonly Error IntegrantesInvalidos = Error.Validacion(
        "Perfil.IntegrantesInvalidos",
        "La composición familiar debe tener al menos un integrante.");
}
