using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// HU-28 (design decisión 3): otra operación modificó el mismo agregado entre la lectura y el guardado
/// (por ejemplo, dos decisiones simultáneas de la Dirección). Infraestructura la lanza al detectar el conflicto
/// del token de concurrencia; <c>TransaccionBehavior</c> la traduce en <see cref="Conflicto"/>.
/// </summary>
public sealed class ConflictoDeConcurrenciaException : Exception
{
    public static readonly Error Conflicto = new("Concurrencia.Conflicto",
        "Otra operación modificó el programa al mismo tiempo. Recargue y vuelva a intentarlo.");

    public ConflictoDeConcurrenciaException(string mensaje, Exception? causa = null) : base(mensaje, causa) { }
}
