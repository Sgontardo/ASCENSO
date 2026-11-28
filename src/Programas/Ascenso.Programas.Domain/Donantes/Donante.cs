using Ascenso.Programas.Domain.Donantes.Events;
using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Donantes;

/// <summary>
/// Agregado raíz: donante o patrocinador que financia uno o más programas (HU-29, RF-13).
/// La identificación fiscal no cambia después del registro (FA-6). La unicidad entre donantes la verifica
/// Aplicación y la garantiza el índice único de la base (INV-DON-02). Los aportes viven en
/// <c>ProgramaDeBeca</c>, porque cambian su presupuesto (design HU-29, decisión 2).
/// </summary>
public sealed class Donante : AggregateRoot
{
    public Guid Id { get; private set; }
    public NombreODenominacion Nombre { get; private set; } = null!;
    public TipoDeDonante Tipo { get; private set; }
    public IdentificacionFiscal Identificacion { get; } = null!;
    public ContactoDelDonante Contacto { get; private set; } = null!;
    public EstadoDonante Estado { get; private set; }
    public DateTimeOffset RegistradoEn { get; private set; }

    /// <summary>INV-DON-03: solo un donante Activo recibe aportes nuevos.</summary>
    public bool PuedeAportar => Estado == EstadoDonante.Activo;

    private Donante() { }

    private Donante(Guid id, NombreODenominacion nombre, TipoDeDonante tipo, IdentificacionFiscal identificacion,
        ContactoDelDonante contacto, DateTimeOffset registradoEn)
    {
        Id = id;
        Nombre = nombre;
        Tipo = tipo;
        Identificacion = identificacion;
        Contacto = contacto;
        Estado = EstadoDonante.Activo;
        RegistradoEn = registradoEn;
    }

    /// <summary>HU-29 pasos 1–5: nace Activo. La identificación debe ser del formato de su tipo (INV-DON-01).</summary>
    public static Result<Donante> Registrar(
        NombreODenominacion nombre,
        TipoDeDonante tipo,
        IdentificacionFiscal identificacion,
        ContactoDelDonante contacto,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(nombre);
        ArgumentNullException.ThrowIfNull(identificacion);
        ArgumentNullException.ThrowIfNull(contacto);

        if (identificacion.Tipo != tipo)
            return Result.Failure<Donante>(DonanteErrors.IdentificacionInvalida);

        var donante = new Donante(Guid.NewGuid(), nombre, tipo, identificacion, contacto, ahora);
        donante.Raise(new DonanteRegistrado(donante.Id, tipo, ahora));
        return Result.Success(donante);
    }

    /// <summary>FA-6: cambia solo el contacto. Sin cambios reales, no hay evento.</summary>
    public Result ActualizarContacto(ContactoDelDonante nuevo, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(nuevo);

        if (nuevo == Contacto)
            return Result.Success();

        var anterior = Contacto;
        Contacto = nuevo;
        Raise(new DonanteActualizado(Id, anterior, nuevo, ahora));
        return Result.Success();
    }

    /// <summary>FA-5: Activo → Inactivo. Sus aportes se conservan. Desactivar a un Inactivo no tiene efecto.</summary>
    public Result Desactivar(DateTimeOffset ahora)
    {
        if (Estado == EstadoDonante.Inactivo)
            return Result.Success();

        Estado = EstadoDonante.Inactivo;
        Raise(new DonanteDesactivado(Id, ahora));
        return Result.Success();
    }
}
