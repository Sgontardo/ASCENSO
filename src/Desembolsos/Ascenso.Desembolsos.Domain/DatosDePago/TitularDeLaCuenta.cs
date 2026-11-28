using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

public sealed record TitularDeLaCuenta
{
    public string Nombre { get; }
    public string Identificacion { get; }

    private TitularDeLaCuenta(string nombre, string identificacion)
    {
        Nombre = nombre;
        Identificacion = identificacion;
    }

    public static Result<TitularDeLaCuenta> Crear(string? nombre, string? identificacion)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            return Result.Fallo<TitularDeLaCuenta>(DatosDePagoErrors.DatosIncompletos("nombre del titular"));
        if (string.IsNullOrWhiteSpace(identificacion))
            return Result.Fallo<TitularDeLaCuenta>(DatosDePagoErrors.DatosIncompletos("identificación del titular"));

        return Result.Exito(new TitularDeLaCuenta(nombre.Trim(), identificacion.Trim()));
    }
}
