using System.Text.RegularExpressions;
using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Donantes;

/// <summary>Tipo de donante o patrocinador (HU-29 paso 2).</summary>
public enum TipoDeDonante
{
    Empresa = 1,
    Egresado = 2,
    Persona = 3
}

/// <summary>Estado del donante: un Inactivo conserva sus aportes y no recibe nuevos (FA-5).</summary>
public enum EstadoDonante
{
    Activo = 1,
    Inactivo = 2
}

/// <summary>
/// Value Object: identificación fiscal del donante (RIF o cédula). Patrón Strategy: cada tipo de donante
/// tiene su regla de formato (design HU-29, decisión 1). Se compara por <see cref="Normalizada"/>
/// (sin guiones ni espacios, en mayúsculas), que es la clave de unicidad (CA-29.1).
/// </summary>
public sealed class IdentificacionFiscal : IEquatable<IdentificacionFiscal>
{
    private static readonly IReadOnlyDictionary<TipoDeDonante, IFormatoDeIdentificacion> Formatos =
        new Dictionary<TipoDeDonante, IFormatoDeIdentificacion>
        {
            [TipoDeDonante.Empresa] = new RifDeEmpresa(),
            [TipoDeDonante.Persona] = new CedulaORifPersonal(),
            [TipoDeDonante.Egresado] = new CedulaORifPersonal()
        };

    /// <summary>Formato legible: <c>J-12345678-9</c> (RIF) o <c>V-12345678</c> (cédula).</summary>
    public string Valor { get; }

    /// <summary>Clave de unicidad: <c>J123456789</c>.</summary>
    public string Normalizada { get; }

    public TipoDeDonante Tipo { get; }

    private IdentificacionFiscal(string valor, string normalizada, TipoDeDonante tipo)
    {
        Valor = valor;
        Normalizada = normalizada;
        Tipo = tipo;
    }

    public static Result<IdentificacionFiscal> Crear(TipoDeDonante tipo, string? texto)
    {
        var normalizada = Normalizar(texto);
        if (!Formatos.TryGetValue(tipo, out var formato) || !formato.EsValida(normalizada))
            return Result.Failure<IdentificacionFiscal>(DonanteErrors.IdentificacionInvalida);

        return Result.Success(new IdentificacionFiscal(Formatear(normalizada), normalizada, tipo));
    }

    /// <summary>Para listados: oculta los primeros dígitos (<c>J-*****678-9</c>).</summary>
    public string Enmascarada
    {
        get
        {
            var digitos = Normalizada[1..];
            var visibles = Normalizada.Length == 10 ? digitos[5..8] : digitos[^3..];
            var oculto = new string('*', (Normalizada.Length == 10 ? 8 : digitos.Length) - 3);
            return Normalizada.Length == 10
                ? $"{Normalizada[0]}-{oculto}{visibles}-{Normalizada[^1]}"
                : $"{Normalizada[0]}-{oculto}{visibles}";
        }
    }

    private static string Normalizar(string? texto)
        => new string((texto ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c is not '-' and not '.').ToArray())
            .ToUpperInvariant();

    /// <summary>RIF: letra + 8 dígitos + dígito verificador. Cédula: letra + dígitos.</summary>
    private static string Formatear(string n)
        => n.Length == 10 ? $"{n[0]}-{n[1..9]}-{n[9]}" : $"{n[0]}-{n[1..]}";

    public bool Equals(IdentificacionFiscal? otra) => otra is not null && Normalizada == otra.Normalizada;
    public override bool Equals(object? obj) => Equals(obj as IdentificacionFiscal);
    public override int GetHashCode() => Normalizada.GetHashCode();
    public override string ToString() => Valor;

    private interface IFormatoDeIdentificacion
    {
        bool EsValida(string normalizada);
    }

    /// <summary>Empresa: RIF jurídico, gubernamental o comunal (J, G, C) con 9 dígitos.</summary>
    private sealed class RifDeEmpresa : IFormatoDeIdentificacion
    {
        private static readonly Regex Patron = new(@"^[JGC]\d{9}$", RegexOptions.Compiled);
        public bool EsValida(string n) => Patron.IsMatch(n);
    }

    /// <summary>Persona o egresado: cédula V/E de 6 a 8 dígitos, o RIF personal V/E/P con 9 dígitos.</summary>
    private sealed class CedulaORifPersonal : IFormatoDeIdentificacion
    {
        private static readonly Regex Cedula = new(@"^[VE]\d{6,8}$", RegexOptions.Compiled);
        private static readonly Regex RifPersonal = new(@"^[VEP]\d{9}$", RegexOptions.Compiled);
        public bool EsValida(string n) => Cedula.IsMatch(n) || RifPersonal.IsMatch(n);
    }
}

/// <summary>Value Object: nombre o razón social del donante, de 2 a 150 caracteres, recortado.</summary>
public sealed record NombreODenominacion
{
    public string Valor { get; }

    private NombreODenominacion(string valor) => Valor = valor;

    public static Result<NombreODenominacion> Crear(string? texto)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        return limpio.Length is < 2 or > 150
            ? Result.Failure<NombreODenominacion>(DonanteErrors.NombreInvalido)
            : Result.Success(new NombreODenominacion(limpio));
    }

    public override string ToString() => Valor;
}

/// <summary>
/// Value Object: persona de contacto, correo y teléfono del donante (HU-29 paso 2, FA-6).
/// Son datos personales: no van completos a la bitácora ni a los logs.
/// </summary>
public sealed record ContactoDelDonante
{
    private static readonly Regex PatronCorreo = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PatronTelefono = new(@"^\+?[\d\s\-()]+$", RegexOptions.Compiled);

    public string Persona { get; }
    public string Correo { get; }
    public string Telefono { get; }

    private ContactoDelDonante(string persona, string correo, string telefono)
    {
        Persona = persona;
        Correo = correo;
        Telefono = telefono;
    }

    public static Result<ContactoDelDonante> Crear(string? persona, string? correo, string? telefono)
    {
        var p = persona?.Trim() ?? string.Empty;
        if (p.Length is < 2 or > 150)
            return Result.Failure<ContactoDelDonante>(DonanteErrors.ContactoPersonaInvalida);

        var c = correo?.Trim().ToLowerInvariant() ?? string.Empty;
        if (c.Length > 254 || !PatronCorreo.IsMatch(c))
            return Result.Failure<ContactoDelDonante>(DonanteErrors.CorreoInvalido);

        var t = telefono?.Trim() ?? string.Empty;
        var digitos = t.Count(char.IsDigit);
        if (!PatronTelefono.IsMatch(t) || digitos is < 7 or > 15)
            return Result.Failure<ContactoDelDonante>(DonanteErrors.TelefonoInvalido);

        return Result.Success(new ContactoDelDonante(p, c, t));
    }
}
