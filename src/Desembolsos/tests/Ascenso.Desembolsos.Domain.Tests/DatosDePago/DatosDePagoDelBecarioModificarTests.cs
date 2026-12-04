using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Domain.Tests.DatosDePago;

public class DatosDePagoDelBecarioModificarTests
{
    private const string IdBecario = "BEC-001";
    private const string RolBecario = "Becario";
    private static readonly BecarioId Becario = BecarioId.Nuevo();
    private static readonly UsuarioId Actor = UsuarioId.Nuevo();
    private static readonly DateTimeOffset T0 = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ahora = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
    private static readonly ReglaDeCuenta Regla = new(20, null);

    // ---------- Helpers ----------

    private static string Cuenta(string ultimosCuatro) => new string('1', 16) + ultimosCuatro;

    private static DatosBancarios Bancarios(string ultimosCuatro, string idTitular = IdBecario)
    {
        var titular = TitularDeLaCuenta.Crear("Ana Pérez", idTitular).Valor;
        return DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, Cuenta(ultimosCuatro), titular, Regla).Valor;
    }

    private static DatosDePagoDelBecario Agregado(string ultimosCuatro = "1234", string? idBecario = IdBecario) =>
        idBecario is null
            ? DatosDePagoDelBecario.Reconstituir(Becario, Bancarios(ultimosCuatro), false, T0)
            : DatosDePagoDelBecario.Registrar(Becario, idBecario, Bancarios(ultimosCuatro), false, T0).Valor;

    /// <summary>Comprobante válido para estos datos exactos (misma huella que calculará el agregado).</summary>
    private static ComprobanteOtp OtpPara(
        UsuarioId actor, DatosBancarios datos, bool confirma = false,
        string op = OperacionesSensibles.ModificarDatosDePago)
        => new(op, actor.Valor, HuellaDeModificacion.Calcular(Becario, datos, confirma), Ahora);

    private static Result Modificar(
        DatosDePagoDelBecario a, DatosBancarios nuevos, ComprobanteOtp? otp,
        bool confirma = false, string? idBecario = null, DateTimeOffset? cuando = null,
        string rol = RolBecario)
        => a.Modificar(nuevos, confirma, idBecario, otp, Actor, rol, cuando ?? Ahora);

    private static IEnumerable<DatosDePagoModificados> Modificados(DatosDePagoDelBecario a)
        => a.EventosPendientes.OfType<DatosDePagoModificados>();

    // ---------- Escenarios ----------

    [Fact]
    public void CA_41_1_cambio_valido_mueve_la_anterior_al_historial()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876");

        var r = Modificar(a, nuevos, OtpPara(Actor, nuevos));

        r.EsExito.Should().BeTrue();
        a.Datos.UltimosCuatro().Should().Be("9876");
        a.ActualizadoEn.Should().Be(Ahora);
        a.Historial.Should().ContainSingle();
        a.Historial[0].Datos.UltimosCuatro().Should().Be("1234");
        a.Historial[0].VigenteDesde.Should().Be(T0);
        a.Historial[0].VigenteHasta.Should().Be(Ahora);

        var e = Modificados(a).Should().ContainSingle().Subject;
        e.UltimosCuatroAnterior.Should().Be("1234");
        e.UltimosCuatroNuevo.Should().Be("9876");
        e.ActorId.Should().Be(Actor);
        e.ActorRol.Should().Be(RolBecario);
        e.BecarioId.Should().Be(Becario);
    }

    [Fact]
    public void El_evento_lleva_el_rol_de_quien_modifica()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876");

        Modificar(a, nuevos, OtpPara(Actor, nuevos), rol: "AdministradorFinanciero");

        Modificados(a).Single().ActorRol.Should().Be("AdministradorFinanciero");
    }

    [Fact]
    public void Dos_modificaciones_dejan_dos_anteriores_en_el_historial()
    {
        var a = Agregado("1234");
        var segunda = Bancarios("9876");
        var tercera = Bancarios("5555");

        Modificar(a, segunda, OtpPara(Actor, segunda), cuando: Ahora);
        Modificar(a, tercera, OtpPara(Actor, tercera), cuando: Ahora.AddDays(1));

        a.Historial.Select(h => h.Datos.UltimosCuatro()).Should().Equal("1234", "9876");
        a.Historial[1].VigenteDesde.Should().Be(Ahora);
        a.Datos.UltimosCuatro().Should().Be("5555");
        Modificados(a).Should().HaveCount(2);
    }

    [Fact]
    public void Sin_comprobante_falla_y_no_altera_nada()
    {
        var a = Agregado("1234");

        var r = Modificar(a, Bancarios("9876"), otp: null);

        r.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        a.Datos.UltimosCuatro().Should().Be("1234");
        a.Historial.Should().BeEmpty();
        Modificados(a).Should().BeEmpty();
    }

    [Fact]
    public void Comprobante_de_otro_actor_falla_sin_cambios()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876");

        var r = Modificar(a, nuevos, OtpPara(UsuarioId.Nuevo(), nuevos));

        r.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        a.Datos.UltimosCuatro().Should().Be("1234");
        a.Historial.Should().BeEmpty();
    }

    [Fact]
    public void Comprobante_de_otra_operacion_falla_sin_cambios()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876");

        var r = Modificar(a, nuevos, OtpPara(Actor, nuevos, op: "OtraOperacion"));

        r.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        a.Datos.UltimosCuatro().Should().Be("1234");
    }

    [Fact]
    public void Comprobante_emitido_para_otros_datos_falla_sin_cambios()
    {
        var a = Agregado("1234");
        var otpDeOtraCuenta = OtpPara(Actor, Bancarios("5555"));   // validado para 5555

        var r = Modificar(a, Bancarios("9876"), otpDeOtraCuenta);  // se usa para 9876

        r.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        a.Datos.UltimosCuatro().Should().Be("1234");
        a.Historial.Should().BeEmpty();
        Modificados(a).Should().BeEmpty();
    }

    [Fact]
    public void Comprobante_emitido_con_otra_confirmacion_de_tercero_falla()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876", idTitular: "OTRA-ID");
        var otp = OtpPara(Actor, nuevos, confirma: false);

        var r = Modificar(a, nuevos, otp, confirma: true, idBecario: IdBecario);

        r.Error.Codigo.Should().Be("DatosDePago.OtpRequerido");
        a.Historial.Should().BeEmpty();
    }

    [Fact]
    public void Mismos_datos_se_rechazan_con_SinCambios()
    {
        var a = Agregado("1234");
        var iguales = Bancarios("1234");

        var r = Modificar(a, iguales, OtpPara(Actor, iguales));

        r.Error.Codigo.Should().Be("DatosDePago.SinCambios");
        a.Historial.Should().BeEmpty();
        Modificados(a).Should().BeEmpty();
    }

    [Fact]
    public void Misma_cuenta_con_otro_titular_si_es_un_cambio()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("1234", idTitular: "OTRA-ID");

        var r = Modificar(a, nuevos, OtpPara(Actor, nuevos, confirma: true),
            confirma: true, idBecario: IdBecario);

        r.EsExito.Should().BeTrue();
        a.Historial.Should().ContainSingle();
    }

    [Fact]
    public void Titular_tercero_sin_confirmar_se_rechaza_sin_cambios()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876", idTitular: "OTRA-ID");

        var r = Modificar(a, nuevos, OtpPara(Actor, nuevos),
            confirma: false, idBecario: IdBecario);

        r.Error.Codigo.Should().Be("DatosDePago.TitularTerceroSinConfirmar");
        a.Datos.UltimosCuatro().Should().Be("1234");
        a.Historial.Should().BeEmpty();
        Modificados(a).Should().BeEmpty();
    }

    [Fact]
    public void Titular_tercero_confirmado_queda_marcado()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876", idTitular: "OTRA-ID");

        var r = Modificar(a, nuevos, OtpPara(Actor, nuevos, confirma: true),
            confirma: true, idBecario: IdBecario);

        r.EsExito.Should().BeTrue();
        a.TitularTerceroConfirmado.Should().BeTrue();
    }

    [Fact]
    public void Titular_es_el_becario_y_confirma_true_no_marca_tercero()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876");

        Modificar(a, nuevos, OtpPara(Actor, nuevos, confirma: true),
            confirma: true, idBecario: IdBecario);

        a.TitularTerceroConfirmado.Should().BeFalse();
    }

    [Fact]
    public void Finanzas_sin_identificacion_del_becario_con_confirmacion_marca_tercero()
    {
        var a = Agregado("1234", idBecario: null);
        var nuevos = Bancarios("9876", idTitular: "OTRA-ID");

        var r = Modificar(a, nuevos, OtpPara(Actor, nuevos, confirma: true),
            confirma: true, idBecario: null);

        r.EsExito.Should().BeTrue();
        a.TitularTerceroConfirmado.Should().BeTrue();
    }

    [Fact]
    public void Finanzas_sin_identificacion_del_becario_y_sin_confirmacion_se_rechaza()
    {
        var a = Agregado("1234", idBecario: null);
        var nuevos = Bancarios("9876", idTitular: "OTRA-ID");

        var r = Modificar(a, nuevos, OtpPara(Actor, nuevos, confirma: false),
            confirma: false, idBecario: null);

        r.Error.Codigo.Should().Be("DatosDePago.TitularTerceroSinConfirmar");
        a.Datos.UltimosCuatro().Should().Be("1234");
        a.Historial.Should().BeEmpty();
        Modificados(a).Should().BeEmpty();
    }

    [Fact]
    public void El_evento_solo_lleva_cuatro_digitos()
    {
        var a = Agregado("1234");
        var nuevos = Bancarios("9876");
        Modificar(a, nuevos, OtpPara(Actor, nuevos));

        var e = Modificados(a).Single();
        e.UltimosCuatroAnterior.Should().HaveLength(4);
        e.UltimosCuatroNuevo.Should().HaveLength(4);
        e.ToString().Should().NotContain(Cuenta("9876"));
    }

    // ---------- ValidarModificacion (paso 1) ----------

    [Fact]
    public void ValidarModificacion_con_datos_distintos_es_exito_y_no_cambia_nada()
    {
        var a = Agregado("1234");

        var r = a.ValidarModificacion(Bancarios("9876"), false, IdBecario);

        r.EsExito.Should().BeTrue();
        a.Datos.UltimosCuatro().Should().Be("1234");
        a.Historial.Should().BeEmpty();
        Modificados(a).Should().BeEmpty();
    }

    [Fact]
    public void ValidarModificacion_con_mismos_datos_devuelve_SinCambios()
        => Agregado("1234").ValidarModificacion(Bancarios("1234"), false, IdBecario)
            .Error.Codigo.Should().Be("DatosDePago.SinCambios");

    [Fact]
    public void ValidarModificacion_con_tercero_sin_confirmar_falla()
        => Agregado("1234").ValidarModificacion(Bancarios("9876", "OTRA-ID"), false, IdBecario)
            .Error.Codigo.Should().Be("DatosDePago.TitularTerceroSinConfirmar");

    // ---------- Reconstitución ----------

    [Fact]
    public void Reconstituir_sin_historial_deja_actualizadoEn_igual_a_registradoEn()
    {
        var a = Agregado("1234");

        var r = DatosDePagoDelBecario.Reconstituir(Becario, a.Datos, false, T0);

        r.ActualizadoEn.Should().Be(T0);
        r.Historial.Should().BeEmpty();
        r.EventosPendientes.Should().BeEmpty();
    }
}
