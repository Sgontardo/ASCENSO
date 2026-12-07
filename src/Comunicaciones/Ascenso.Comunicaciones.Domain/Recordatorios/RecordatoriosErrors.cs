using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Recordatorios;

public static class RecordatoriosErrors
{
    public static readonly Error CantidadDeAntelacionesInvalida = Error.Validacion(
        $"Indique entre 1 y {Antelaciones.Maximo} días de antelación.");

    public static readonly Error AntelacionFueraDeRango = Error.Validacion(
        $"Cada antelación debe estar entre 1 y {Antelaciones.DiasMaximos} días.");

    public static readonly Error AntelacionRepetida = Error.Validacion("No repita días de antelación.");

    public static readonly Error ReferenciaRequerida = Error.Validacion("El plazo necesita a quién y a qué se refiere.");

    public static readonly Error PlazoNoEncontrado = new("Recordatorios.PlazoNoEncontrado", "El plazo no existe.");
}
