using Ascenso.Desembolsos.Application.Desembolsos;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

/// <summary>FA-1: el sistema señala los campos que faltan (se evalúa antes de llegar al manejador).</summary>
public class ConfirmacionDeDesembolsoValidatorsTests
{
    private static SolicitarConfirmacionDeDesembolso Solicitud(
        Guid? desembolso = null, DateOnly? fecha = null, decimal? monto = 300m, string? metodo = "Transferencia",
        string? referencia = "REF-1", string? tipo = "Becario", Guid? destinatario = null) =>
        new(desembolso ?? Guid.NewGuid(), fecha ?? new DateOnly(2026, 2, 19), monto, "USD", metodo, referencia,
            tipo, destinatario ?? Guid.NewGuid(), false);

    [Fact]
    public void Solicitud_completa_es_valida() =>
        new SolicitarConfirmacionDeDesembolsoValidator().Validate(Solicitud()).IsValid.Should().BeTrue();

    [Theory]
    [InlineData("referencia")]
    [InlineData("método")]
    [InlineData("monto")]
    [InlineData("fecha de pago")]
    [InlineData("destinatario")]
    [InlineData("desembolso")]
    public void Solicitud_incompleta_nombra_el_campo_que_falta(string campo)
    {
        var cmd = campo switch
        {
            "referencia" => Solicitud(referencia: " "),
            "método" => Solicitud(metodo: null),
            "monto" => Solicitud(monto: null),
            "fecha de pago" => Solicitud(fecha: null) with { FechaDePago = null },
            "destinatario" => Solicitud(tipo: null),
            _ => Solicitud(desembolso: Guid.Empty)
        };

        var resultado = new SolicitarConfirmacionDeDesembolsoValidator().Validate(cmd);

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Select(e => e.ErrorMessage).Should().Contain(m => m.Contains(campo));
    }

    [Fact]
    public void Confirmar_exige_el_codigo()
    {
        var cmd = new ConfirmarDesembolso(
            Guid.NewGuid(), new DateOnly(2026, 2, 19), 300m, "USD", "Transferencia", "REF-1",
            "Becario", Guid.NewGuid(), false, "  ");

        var resultado = new ConfirmarDesembolsoValidator().Validate(cmd);

        resultado.Errors.Select(e => e.ErrorMessage).Should().Contain(m => m.Contains("código de verificación"));
    }

    [Fact]
    public void Confirmar_con_codigo_y_datos_completos_es_valido()
    {
        var cmd = new ConfirmarDesembolso(
            Guid.NewGuid(), new DateOnly(2026, 2, 19), 300m, "USD", "Transferencia", "REF-1",
            "Becario", Guid.NewGuid(), false, "123456");

        new ConfirmarDesembolsoValidator().Validate(cmd).IsValid.Should().BeTrue();
    }
}