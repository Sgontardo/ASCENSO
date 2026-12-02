using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public class ServicioOtpSimuladoTests
{
    private const string Op = OperacionesSensibles.ModificarDatosDePago;
    private const string Huella = "HUELLA-A";

    private readonly RelojManual _reloj = new(new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
    private readonly AlmacenDeOtpSimulado _almacen = new();
    private readonly Guid _actor = Guid.NewGuid();
    private readonly ServicioOtpSimulado _svc;

    public ServicioOtpSimuladoTests() =>
        _svc = new(_almacen, _reloj, NullLogger<ServicioOtpSimulado>.Instance);

    private async Task<string> EmitirAsync(Guid? actor = null, string huella = Huella)
    {
        var a = actor ?? _actor;
        await _svc.EmitirAsync(a, Op, huella, default);
        return _almacen.CodigoPendiente(a, Op, huella)!;
    }

    private static string Equivocado(string bueno) => bueno == "000000" ? "111111" : "000000";

    [Fact]
    public async Task Emitir_vence_a_los_5_minutos_y_el_codigo_tiene_6_digitos()
    {
        var r = await _svc.EmitirAsync(_actor, Op, Huella, default);

        r.Valor.VenceEn.Should().Be(_reloj.Ahora.AddMinutes(5));
        _almacen.CodigoPendiente(_actor, Op, Huella).Should().MatchRegex(@"^\d{6}$");
    }

    [Fact]
    public async Task Codigo_valido_devuelve_comprobante_ligado_a_actor_operacion_y_huella()
    {
        var codigo = await EmitirAsync();

        var r = await _svc.ValidarAsync(_actor, Op, Huella, codigo, default);

        r.EsExito.Should().BeTrue();
        (r.Valor.ActorId, r.Valor.Operacion, r.Valor.Huella).Should().Be((_actor, Op, Huella));
    }

    [Fact]
    public async Task CA_41_4_un_codigo_una_operacion()
    {
        var codigo = await EmitirAsync();
        await _svc.ValidarAsync(_actor, Op, Huella, codigo, default);

        var r = await _svc.ValidarAsync(_actor, Op, Huella, codigo, default);

        r.Error.Should().Be(OtpErrors.YaUsado());
    }

    [Fact]
    public async Task FA_2_incorrecto_antes_del_limite_informa_intentos_restantes()
    {
        var codigo = await EmitirAsync();

        (await _svc.ValidarAsync(_actor, Op, Huella, Equivocado(codigo), default)).Error
            .Should().Be(OtpErrors.Incorrecto(2));
        (await _svc.ValidarAsync(_actor, Op, Huella, Equivocado(codigo), default)).Error
            .Should().Be(OtpErrors.Incorrecto(1));
        (await _svc.ValidarAsync(_actor, Op, Huella, codigo, default)).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task CA_41_2_tres_incorrectos_invalidan_el_codigo_incluso_el_correcto()
    {
        var codigo = await EmitirAsync();
        await _svc.ValidarAsync(_actor, Op, Huella, Equivocado(codigo), default);
        await _svc.ValidarAsync(_actor, Op, Huella, Equivocado(codigo), default);

        var tercero = await _svc.ValidarAsync(_actor, Op, Huella, Equivocado(codigo), default);
        var correctoTarde = await _svc.ValidarAsync(_actor, Op, Huella, codigo, default);

        tercero.Error.Should().Be(OtpErrors.IntentosAgotados());
        correctoTarde.Error.Should().Be(OtpErrors.IntentosAgotados());
    }

    [Fact]
    public async Task CA_41_3_codigo_vencido_se_rechaza_y_a_los_4_59_aun_sirve()
    {
        var codigo = await EmitirAsync();
        _reloj.Avanzar(TimeSpan.FromMinutes(4) + TimeSpan.FromSeconds(59));
        var aTiempo = await _svc.ValidarAsync(_actor, Op, Huella, codigo, default);
        aTiempo.EsExito.Should().BeTrue();

        var otro = await EmitirAsync(huella: "HUELLA-B");
        _reloj.Avanzar(TimeSpan.FromMinutes(6));
        var tarde = await _svc.ValidarAsync(_actor, Op, "HUELLA-B", otro, default);

        tarde.Error.Should().Be(OtpErrors.Vencido());
    }

    [Fact]
    public async Task Codigo_de_otro_actor_otra_operacion_u_otros_datos_no_sirve()
    {
        var codigo = await EmitirAsync();

        (await _svc.ValidarAsync(Guid.NewGuid(), Op, Huella, codigo, default)).Error
            .Should().Be(OtpErrors.NoSolicitado());
        (await _svc.ValidarAsync(_actor, "OtraOperacion", Huella, codigo, default)).Error
            .Should().Be(OtpErrors.NoSolicitado());
        (await _svc.ValidarAsync(_actor, Op, "OTROS-DATOS", codigo, default)).Error
            .Should().Be(OtpErrors.NoSolicitado());
    }

    [Fact]
    public async Task Reemitir_invalida_el_codigo_anterior()
    {
        var primero = await EmitirAsync();
        var segundo = await EmitirAsync();
        for (var i = 0; i < 5 && primero == segundo; i++)
            segundo = await EmitirAsync();

        segundo.Should().NotBe(primero);
        (await _svc.ValidarAsync(_actor, Op, Huella, primero, default)).EsFallo.Should().BeTrue();
    }

    [Fact]
    public async Task Validaciones_concurrentes_con_el_codigo_correcto_dan_un_solo_exito()
    {
        var codigo = await EmitirAsync();

        var resultados = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => Task.Run(() => _svc.ValidarAsync(_actor, Op, Huella, codigo, default))));

        resultados.Count(r => r.EsExito).Should().Be(1);
    }
}
