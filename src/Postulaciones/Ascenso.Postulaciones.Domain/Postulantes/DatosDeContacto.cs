using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulantes;

public sealed record DatosDeContacto
{
    public string Correo { get; }
    public string Telefono { get; }
    public string Direccion { get; }

    private DatosDeContacto(string correo, string telefono, string direccion)
    {
        Correo = correo;
        Telefono = telefono;
        Direccion = direccion;
    }

    public static Result<DatosDeContacto> Crear(string? correo, string? telefono, string? direccion)
    {
        if (string.IsNullOrWhiteSpace(correo) || !correo.Contains('@'))
            return PostulanteErrors.CorreoInvalido;

        if (string.IsNullOrWhiteSpace(telefono))
            return PostulanteErrors.TelefonoRequerido;

        if (string.IsNullOrWhiteSpace(direccion))
            return PostulanteErrors.DireccionRequerida;

        return new DatosDeContacto(correo.Trim(), telefono.Trim(), direccion.Trim());
    }

    internal static DatosDeContacto Restaurar(string correo, string telefono, string direccion) =>
        new(correo, telefono, direccion);
}
