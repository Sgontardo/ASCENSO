using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Domain.Bitacora;

public static class BitacoraErrors
{
    public static readonly Error ActorSinIdentificar =
        new("Validacion.ActorSinIdentificar", "El registro debe indicar qué usuario actuó.");

    public static readonly Error ActorSinRol =
        new("Validacion.ActorSinRol", "El registro debe indicar el rol del usuario en ese momento.");

    public static readonly Error ProcesoSinNombre =
        new("Validacion.ProcesoSinNombre", "Una acción del sistema debe indicar el nombre del proceso.");

    public static readonly Error EntidadSinIdentificar =
        new("Validacion.EntidadSinIdentificar", "El registro debe indicar el tipo y el identificador de lo afectado.");

    public static readonly Error AccionSinNombre =
        new("Validacion.AccionSinNombre", "El registro debe indicar la acción.");

    public static readonly Error ClaveSinValor =
        new("Validacion.ClaveDeIdempotenciaVacia", "El registro debe traer su identificador de origen.");

    public static Error JustificacionObligatoria(string accion) =>
        new("Bitacora.JustificacionObligatoria", $"La acción {accion} exige una justificación.");

    public static readonly Error Inmutable =
        new("Bitacora.Inmutable", "La bitácora de auditoría no se puede editar ni borrar.");
}
