using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

public sealed record DatosBancarios
{
    private DatosBancarios(string banco, TipoDeCuenta tipoDeCuenta, string numero, TitularDeLaCuenta titular)
    {
        Banco = banco;
        TipoDeCuenta = tipoDeCuenta;
        Numero = numero;
        Titular = titular;
    }

    public string Banco { get; }
    public TipoDeCuenta TipoDeCuenta { get; }
    public TitularDeLaCuenta Titular { get; }

    /// <summary>Número completo. Solo para que la infraestructura lo cifre; nunca va en eventos, logs ni DTOs.</summary>
    internal string Numero { get; }

    public static Result<DatosBancarios> Crear(
        string? banco,
        TipoDeCuenta? tipoDeCuenta,
        string? numero,
        TitularDeLaCuenta? titular,
        ReglaDeCuenta regla)
    {
        if (string.IsNullOrWhiteSpace(banco))
            return Result.Fallo<DatosBancarios>(DatosDePagoErrors.DatosIncompletos("banco"));
        if (tipoDeCuenta is null || !Enum.IsDefined(tipoDeCuenta.Value))
            return Result.Fallo<DatosBancarios>(DatosDePagoErrors.DatosIncompletos("tipo de cuenta"));
        if (string.IsNullOrWhiteSpace(numero))
            return Result.Fallo<DatosBancarios>(DatosDePagoErrors.DatosIncompletos("número de cuenta"));
        if (titular is null)
            return Result.Fallo<DatosBancarios>(DatosDePagoErrors.DatosIncompletos("titular"));

        var numeroLimpio = numero.Trim();
        if (!regla.Cumple(numeroLimpio))
            return Result.Fallo<DatosBancarios>(DatosDePagoErrors.FormatoDeCuentaInvalido());

        return Result.Exito(new DatosBancarios(banco.Trim(), tipoDeCuenta.Value, numeroLimpio, titular));
    }

    public string UltimosCuatro() => Numero.Length >= 4 ? Numero[^4..] : Numero;

    /// <summary>Formato único de la máscara; lo usan el dominio y el lado de lectura.</summary>
    public static string Enmascarar(string ultimosCuatro) => $"•••• {ultimosCuatro}";

    public string Enmascarado() => Enmascarar(UltimosCuatro());

    /// <summary>Reconstituye desde persistencia. No valida reglas ni emite eventos.</summary>
    internal static DatosBancarios Reconstituir(
        string banco, TipoDeCuenta tipoDeCuenta, string numero, TitularDeLaCuenta titular) =>
        new(banco, tipoDeCuenta, numero, titular);
}
