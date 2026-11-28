using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Patrón State (HU-28, design decisión 1): cada estado del programa decide qué acciones permite, así hay
/// una sola tabla de transiciones. Lo que se persiste sigue siendo el enum <see cref="EstadoPrograma"/>;
/// <see cref="ProgramaDeBeca"/> obtiene el objeto de estado con <see cref="Desde"/>.
/// </summary>
internal abstract class EstadoDelPrograma
{
    private static readonly EstadoDelPrograma EnConfiguracion = new EstadoEnConfiguracion();
    private static readonly EstadoDelPrograma PendienteDeAprobacion = new EstadoPendienteDeAprobacion();
    private static readonly EstadoDelPrograma Vigente = new EstadoVigente();

    public static EstadoDelPrograma Desde(EstadoPrograma estado) => estado switch
    {
        EstadoPrograma.EnConfiguracion => EnConfiguracion,
        EstadoPrograma.PendienteDeAprobacion => PendienteDeAprobacion,
        EstadoPrograma.Vigente => Vigente,
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado de programa desconocido.")
    };

    public abstract EstadoPrograma Valor { get; }

    /// <summary>HU-27: enviar la configuración a aprobación.</summary>
    public virtual Result<EstadoPrograma> EnviarAAprobacion() => Result.Failure<EstadoPrograma>(ErrorAlEditarConfiguracion!);

    /// <summary>HU-28: la Dirección aprueba.</summary>
    public virtual Result<EstadoPrograma> Aprobar() => Result.Failure<EstadoPrograma>(RevisionErrors.NoEstaPendiente(Valor));

    /// <summary>HU-28: la Dirección devuelve con observaciones.</summary>
    public virtual Result<EstadoPrograma> Devolver() => Result.Failure<EstadoPrograma>(RevisionErrors.NoEstaPendiente(Valor));

    /// <summary>HU-27: error al guardar o enviar la configuración en este estado; null si se permite.</summary>
    public abstract Error? ErrorAlEditarConfiguracion { get; }

    public bool PermiteEditarConfiguracion => ErrorAlEditarConfiguracion is null;

    /// <summary>CA-28.4: solo un programa Vigente admite ciclos de postulación (HU-03).</summary>
    public virtual bool PuedePublicarCiclos => false;

    private sealed class EstadoEnConfiguracion : EstadoDelPrograma
    {
        public override EstadoPrograma Valor => EstadoPrograma.EnConfiguracion;
        public override Error? ErrorAlEditarConfiguracion => null;
        public override Result<EstadoPrograma> EnviarAAprobacion() => Result.Success(EstadoPrograma.PendienteDeAprobacion);
    }

    private sealed class EstadoPendienteDeAprobacion : EstadoDelPrograma
    {
        public override EstadoPrograma Valor => EstadoPrograma.PendienteDeAprobacion;
        public override Error? ErrorAlEditarConfiguracion => ConfiguracionErrors.ProgramaNoEditable;
        public override Result<EstadoPrograma> Aprobar() => Result.Success(EstadoPrograma.Vigente);
        public override Result<EstadoPrograma> Devolver() => Result.Success(EstadoPrograma.EnConfiguracion);
    }

    private sealed class EstadoVigente : EstadoDelPrograma
    {
        public override EstadoPrograma Valor => EstadoPrograma.Vigente;
        public override Error? ErrorAlEditarConfiguracion => ConfiguracionErrors.ProgramaVigente;   // FA-6, D-A3-09
        public override bool PuedePublicarCiclos => true;
    }
}
