namespace Ascenso.Postulaciones.Domain.Comun;

public enum TipoDeError
{
    Validacion = 0,
    NoEncontrado = 1,
    Conflicto = 2,
    ReglaDeNegocio = 3,
    NoAutorizado = 4,
    Prohibido = 5,
    ServicioNoDisponible = 6
}

public sealed record Error(string Codigo, string Mensaje, TipoDeError Tipo = TipoDeError.ReglaDeNegocio, IReadOnlyDictionary<string, string[]>? Detalles = null)
{
    public static readonly Error Ninguno = new(string.Empty, string.Empty);

    public static Error Validacion(string codigo, string mensaje, IReadOnlyDictionary<string, string[]>? detalles = null) =>
        new(codigo, mensaje, TipoDeError.Validacion, detalles);

    public static Error NoEncontrado(string codigo, string mensaje) =>
        new(codigo, mensaje, TipoDeError.NoEncontrado);

    public static Error Conflicto(string codigo, string mensaje) =>
        new(codigo, mensaje, TipoDeError.Conflicto);

    public static Error ReglaDeNegocio(string codigo, string mensaje) =>
        new(codigo, mensaje, TipoDeError.ReglaDeNegocio);

    public static Error NoAutorizado(string codigo, string mensaje) =>
        new(codigo, mensaje, TipoDeError.NoAutorizado);

    public static Error Prohibido(string codigo, string mensaje) =>
        new(codigo, mensaje, TipoDeError.Prohibido);

    public static Error ServicioNoDisponible(string codigo, string mensaje) =>
        new(codigo, mensaje, TipoDeError.ServicioNoDisponible);
}
