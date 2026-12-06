using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using FluentValidation;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>Los datos del pago que el Administrador financiero registra; comunes a solicitar y confirmar.</summary>
public interface IDatosDelPagoEntrada
{
    Guid DesembolsoId { get; }
    DateOnly? FechaDePago { get; }
    decimal? Monto { get; }
    /// <summary>Si se omite, se usa la moneda del calendario.</summary>
    string? Moneda { get; }
    string? Metodo { get; }
    string? Referencia { get; }
    /// <summary>"Becario" o "UniversidadAliada".</summary>
    string? DestinatarioTipo { get; }
    Guid? DestinatarioId { get; }
    bool ConfirmaPagoParcial { get; }
}

public sealed class DatosDelPagoEntradaValidator : AbstractValidator<IDatosDelPagoEntrada>
{
    public DatosDelPagoEntradaValidator()
    {
        RuleFor(x => x.DesembolsoId).NotEmpty().WithMessage(Falta("desembolso"));
        RuleFor(x => x.FechaDePago).NotNull().WithMessage(Falta("fecha de pago"));
        RuleFor(x => x.Monto).NotNull().WithMessage(Falta("monto"));
        RuleFor(x => x.Metodo).NotEmpty().WithMessage(Falta("método"));
        RuleFor(x => x.Referencia).NotEmpty().WithMessage(Falta("referencia"));
        RuleFor(x => x.DestinatarioTipo).NotEmpty().WithMessage(Falta("destinatario"));
        RuleFor(x => x.DestinatarioId).NotEmpty().WithMessage(Falta("destinatario"));
    }

    private static string Falta(string campo) => $"Falta el campo obligatorio: {campo}.";
}

internal static class ConfirmacionMapeo
{
    public static DesembolsoDto ADto(Desembolso d) => new(
        d.Id.Valor, d.Monto.Monto, d.Monto.Moneda, d.FechaProgramada,
        d.Destinatario.Tipo.ToString(), d.Destinatario.Id, d.Estado.ToString());

    /// <summary>Solo el Administrador financiero con verificación en dos pasos (RN-12).</summary>
    public static Result AutorizarAdministradorFinanciero(IUsuarioActual usuario) =>
        usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero) && usuario.Tiene2FA
            ? Result.Exito()
            : Result.Fallo(Error.AccesoDenegado);

    /// <summary>Arma los datos del pago; cualquier faltante es <see cref="CalendarioErrors.DatosDePagoIncompletos"/>.</summary>
    public static Result<DatosDelPago> ConstruirPago(IDatosDelPagoEntrada entrada, string monedaPorDefecto)
    {
        Dinero? monto = null;
        if (entrada.Monto is { } importe)
        {
            var dinero = Dinero.Crear(importe, string.IsNullOrWhiteSpace(entrada.Moneda) ? monedaPorDefecto : entrada.Moneda);
            if (dinero.EsFallo)
                return Result.Fallo<DatosDelPago>(dinero.Error);
            monto = dinero.Valor;
        }

        var destinatario = ConstruirDestinatario(entrada.DestinatarioTipo, entrada.DestinatarioId);
        if (destinatario.EsFallo)
            return Result.Fallo<DatosDelPago>(destinatario.Error);

        return DatosDelPago.Crear(
            entrada.FechaDePago, monto, entrada.Metodo, entrada.Referencia, destinatario.Valor);
    }

    private static Result<Destinatario?> ConstruirDestinatario(string? tipo, Guid? id)
    {
        if (string.IsNullOrWhiteSpace(tipo) || id is null || id == Guid.Empty)
            return Result.Exito<Destinatario?>(null);

        if (!Enum.TryParse<TipoDeDestinatario>(tipo.Trim(), ignoreCase: true, out var parseado)
            || !Enum.IsDefined(parseado))
            return Result.Fallo<Destinatario?>(Error.Validacion("El tipo de destinatario no es válido."));

        return Result.Exito<Destinatario?>(parseado == TipoDeDestinatario.Becario
            ? Destinatario.ParaBecario(new BecarioId(id.Value))
            : Destinatario.ParaUniversidad(new UniversidadId(id.Value)));
    }
}