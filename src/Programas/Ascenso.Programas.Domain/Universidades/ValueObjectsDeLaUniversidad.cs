using System.Text.RegularExpressions;
using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Universidades;

/// <summary>Estado del convenio (documento oficial): Vigente o Vencido. Renovar crea un convenio nuevo.</summary>
public enum EstadoConvenio
{
    Vigente = 1,
    Vencido = 2
}

public enum TipoDeCuenta
{
    Corriente = 1,
    Ahorro = 2
}

/// <summary>Formato de notas de la universidad; el Área 5 lo usa para elegir su adaptador (design HU-30, decisión 8).</summary>
public enum FormatoDeNotas
{
    Numerica = 1,
    Alfabetica = 2
}

/// <summary>
/// Calendario de la Fundación: las fechas de negocio (vigencias, vencimientos) son días de Caracas (UTC-4, sin
/// horario de verano; D-A3-14).
/// </summary>
public static class FechaDeCaracas
{
    public static readonly TimeSpan Desfase = TimeSpan.FromHours(-4);

    public static DateOnly De(DateTimeOffset instante) => DateOnly.FromDateTime(instante.ToOffset(Desfase).DateTime);
}

/// <summary>Nombre de la universidad: 3 a 200 caracteres, recortado.</summary>
public sealed record NombreDeUniversidad
{
    public string Valor { get; }
    private NombreDeUniversidad(string valor) => Valor = valor;

    public static Result<NombreDeUniversidad> Crear(string? texto)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        return limpio.Length is < 3 or > 200
            ? Result.Failure<NombreDeUniversidad>(UniversidadErrors.NombreInvalido)
            : Result.Success(new NombreDeUniversidad(limpio));
    }

    public override string ToString() => Valor;
}

/// <summary>
/// RIF de la universidad: J (privada) o G (pública) + 9 dígitos (CA-30.2). Se compara por la forma normalizada
/// (sin guiones, en mayúsculas), que es la clave de unicidad.
/// </summary>
public sealed class IdentificacionLegal : IEquatable<IdentificacionLegal>
{
    private static readonly Regex Patron = new(@"^[JG]\d{9}$", RegexOptions.Compiled);

    /// <summary>Formato legible: <c>J-00012345-0</c>.</summary>
    public string Valor { get; }

    /// <summary>Clave de unicidad: <c>J000123450</c>.</summary>
    public string Normalizada { get; }

    private IdentificacionLegal(string valor, string normalizada)
    {
        Valor = valor;
        Normalizada = normalizada;
    }

    public static Result<IdentificacionLegal> Crear(string? texto)
    {
        var n = new string((texto ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c is not '-' and not '.').ToArray())
            .ToUpperInvariant();
        return Patron.IsMatch(n)
            ? Result.Success(new IdentificacionLegal($"{n[0]}-{n[1..9]}-{n[9]}", n))
            : Result.Failure<IdentificacionLegal>(UniversidadErrors.IdentificacionInvalida);
    }

    public bool Equals(IdentificacionLegal? otra) => otra is not null && Normalizada == otra.Normalizada;
    public override bool Equals(object? obj) => Equals(obj as IdentificacionLegal);
    public override int GetHashCode() => Normalizada.GetHashCode();
    public override string ToString() => Valor;
}

/// <summary>
/// Enlace de universidad aliada (contacto designado): nombre, cargo, correo y teléfono. Son datos personales:
/// no van a la bitácora, a los eventos ni a los logs.
/// </summary>
public sealed record ContactoDesignado
{
    private static readonly Regex PatronCorreo = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    private static readonly Regex PatronTelefono = new(@"^\+?[\d\s\-()]+$", RegexOptions.Compiled);

    public string Nombre { get; }
    public string Cargo { get; }
    public string Correo { get; }
    public string Telefono { get; }

    private ContactoDesignado(string nombre, string cargo, string correo, string telefono)
    {
        Nombre = nombre;
        Cargo = cargo;
        Correo = correo;
        Telefono = telefono;
    }

    public static Result<ContactoDesignado> Crear(string? nombre, string? cargo, string? correo, string? telefono)
    {
        var n = nombre?.Trim() ?? string.Empty;
        var c = cargo?.Trim() ?? string.Empty;
        var e = correo?.Trim().ToLowerInvariant() ?? string.Empty;
        var t = telefono?.Trim() ?? string.Empty;
        var digitos = t.Count(char.IsDigit);

        var valido = n.Length is >= 2 and <= 150
                     && c.Length is >= 2 and <= 100
                     && e.Length <= 254 && PatronCorreo.IsMatch(e)
                     && PatronTelefono.IsMatch(t) && digitos is >= 7 and <= 15;

        return valido
            ? Result.Success(new ContactoDesignado(n, c, e, t))
            : Result.Failure<ContactoDesignado>(UniversidadErrors.ContactoInvalido);
    }
}

/// <summary>
/// Datos bancarios de la universidad para el pago directo (HU-42): banco, tipo de cuenta, número de 20 dígitos y
/// titular. Se guardan cifrados y solo se muestran los últimos 4 dígitos (design HU-30, decisión 4).
/// </summary>
public sealed record DatosBancariosDeLaUniversidad
{
    public string Banco { get; }
    public TipoDeCuenta TipoDeCuenta { get; }
    public string NumeroDeCuenta { get; }
    public string Titular { get; }

    private DatosBancariosDeLaUniversidad(string banco, TipoDeCuenta tipoDeCuenta, string numeroDeCuenta, string titular)
    {
        Banco = banco;
        TipoDeCuenta = tipoDeCuenta;
        NumeroDeCuenta = numeroDeCuenta;
        Titular = titular;
    }

    /// <summary>Para respuestas, eventos y bitácora: <c>****1234</c>.</summary>
    public string CuentaEnmascarada => "****" + NumeroDeCuenta[^4..];

    public static Result<DatosBancariosDeLaUniversidad> Crear(string? banco, TipoDeCuenta tipo, string? numeroDeCuenta, string? titular)
    {
        var b = banco?.Trim() ?? string.Empty;
        var tit = titular?.Trim() ?? string.Empty;
        var numero = new string((numeroDeCuenta ?? string.Empty).Where(ch => ch is not '-' && !char.IsWhiteSpace(ch)).ToArray());

        var valido = b.Length is >= 2 and <= 100
                     && Enum.IsDefined(tipo)
                     && numero.Length == 20 && numero.All(char.IsAsciiDigit)
                     && tit.Length is >= 2 and <= 150;

        return valido
            ? Result.Success(new DatosBancariosDeLaUniversidad(b, tipo, numero, tit))
            : Result.Failure<DatosBancariosDeLaUniversidad>(UniversidadErrors.DatosBancariosInvalidos);
    }

    public override string ToString() => $"{Banco} {CuentaEnmascarada}";
}

/// <summary>Vigencia del convenio: días de inicio y fin, con el fin posterior al inicio (FA-2).</summary>
public sealed record VigenciaDelConvenio
{
    public DateOnly Inicio { get; }
    public DateOnly Fin { get; }

    private VigenciaDelConvenio(DateOnly inicio, DateOnly fin)
    {
        Inicio = inicio;
        Fin = fin;
    }

    public static Result<VigenciaDelConvenio> Crear(DateOnly inicio, DateOnly fin)
        => fin > inicio
            ? Result.Success(new VigenciaDelConvenio(inicio, fin))
            : Result.Failure<VigenciaDelConvenio>(ConvenioErrors.FechasInvalidas);

    public bool Contiene(DateOnly fecha) => fecha >= Inicio && fecha <= Fin;

    /// <summary>El convenio venció si el día de hoy es posterior al fin (CA-30.4: vence el 1-ene si el fin es el 31-dic).</summary>
    public bool VencidaEn(DateOnly hoy) => hoy > Fin;
}

/// <summary>
/// Integración académica: dónde está la API de la universidad y cómo vienen sus notas. Sin credenciales: van en
/// variables de entorno (HU-30 paso 2). La consume el Área 5.
/// </summary>
public sealed record IntegracionAcademica
{
    private static readonly string[] ParametrosConCredenciales =
        ["token", "apikey", "api_key", "key", "secret", "clave", "password", "pass", "access_token", "auth"];

    public string UrlDeLaApi { get; }
    public FormatoDeNotas FormatoDeNotas { get; }
    public decimal? EscalaMinima { get; }
    public decimal? EscalaMaxima { get; }

    private IntegracionAcademica(string urlDeLaApi, FormatoDeNotas formatoDeNotas, decimal? escalaMinima, decimal? escalaMaxima)
    {
        UrlDeLaApi = urlDeLaApi;
        FormatoDeNotas = formatoDeNotas;
        EscalaMinima = escalaMinima;
        EscalaMaxima = escalaMaxima;
    }

    public static Result<IntegracionAcademica> Crear(string? url, FormatoDeNotas formato, decimal? escalaMinima, decimal? escalaMaxima)
    {
        var u = url?.Trim() ?? string.Empty;
        if (u.Length > 500
            || !Uri.TryCreate(u, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(uri.UserInfo)
            || TieneCredencialesEnLaConsulta(uri)
            || !Enum.IsDefined(formato))
            return Result.Failure<IntegracionAcademica>(UniversidadErrors.IntegracionInvalida);

        if (formato == FormatoDeNotas.Numerica && (escalaMinima is null || escalaMaxima is null || escalaMinima >= escalaMaxima))
            return Result.Failure<IntegracionAcademica>(UniversidadErrors.IntegracionInvalida);

        return Result.Success(formato == FormatoDeNotas.Numerica
            ? new IntegracionAcademica(u, formato, escalaMinima, escalaMaxima)
            : new IntegracionAcademica(u, formato, null, null));
    }

    private static bool TieneCredencialesEnLaConsulta(Uri uri)
        => uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=')[0].ToLowerInvariant())
            .Any(nombre => ParametrosConCredenciales.Contains(nombre));
}

/// <summary>Documento guardado en el servicio de archivos (Firebase): ruta, tipo MIME y tamaño. Solo PDF hasta 10 MB.</summary>
public sealed record ReferenciaDeArchivo
{
    public const long TamanoMaximo = 10 * 1024 * 1024;
    public const string TipoPdf = "application/pdf";

    public string Ruta { get; }
    public string TipoMime { get; }
    public long TamanoEnBytes { get; }

    private ReferenciaDeArchivo(string ruta, string tipoMime, long tamanoEnBytes)
    {
        Ruta = ruta;
        TipoMime = tipoMime;
        TamanoEnBytes = tamanoEnBytes;
    }

    public static Result<ReferenciaDeArchivo> Crear(string? ruta, string? tipoMime, long tamanoEnBytes)
    {
        var r = ruta?.Trim() ?? string.Empty;
        return r.Length is 0 or > 500 || tipoMime != TipoPdf || tamanoEnBytes is <= 0 or > TamanoMaximo
            ? Result.Failure<ReferenciaDeArchivo>(ConvenioErrors.DocumentoInvalido)
            : Result.Success(new ReferenciaDeArchivo(r, TipoPdf, tamanoEnBytes));
    }
}

/// <summary>Resumen de los términos del convenio: 10 a 2.000 caracteres.</summary>
public sealed record ResumenDelConvenio
{
    public string Valor { get; }
    private ResumenDelConvenio(string valor) => Valor = valor;

    public static Result<ResumenDelConvenio> Crear(string? texto)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        return limpio.Length is < 10 or > 2_000
            ? Result.Failure<ResumenDelConvenio>(ConvenioErrors.ResumenInvalido)
            : Result.Success(new ResumenDelConvenio(limpio));
    }
}

/// <summary>Nombre de una carrera del convenio: 2 a 150 caracteres; se compara sin mayúsculas (RI-30.4).</summary>
public sealed record NombreDeCarrera
{
    public string Valor { get; }
    private NombreDeCarrera(string valor) => Valor = valor;

    public string Normalizado => Valor.ToLowerInvariant();

    public static Result<NombreDeCarrera> Crear(string? texto)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        return limpio.Length is < 2 or > 150
            ? Result.Failure<NombreDeCarrera>(CarreraErrors.NombreInvalido)
            : Result.Success(new NombreDeCarrera(limpio));
    }

    public override string ToString() => Valor;
}

/// <summary>
/// Código de un solo uso ya verificado (RN-11): propósito, huella de la operación y momento de verificación. Solo
/// lo crea el servicio de OTP de la aplicación al validar el código (design HU-30, decisión 5).
/// </summary>
public sealed record ComprobanteOtp(string Proposito, string Huella, DateTimeOffset VerificadoEn)
{
    public static ComprobanteOtp Crear(string proposito, string huella, DateTimeOffset verificadoEn) => new(proposito, huella, verificadoEn);
}
