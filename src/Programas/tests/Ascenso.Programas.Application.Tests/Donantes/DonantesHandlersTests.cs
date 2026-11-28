using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Donantes.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Donantes;

/// <summary>
/// HU-29 tareas 3.1 y 3.3: registrar, actualizar, desactivar, buscar y consultar donantes (CA-29.1, FA-1, FA-5, FA-6).
/// </summary>
public class DonantesHandlersTests
{
    private readonly IDonanteRepository _donantes = Substitute.For<IDonanteRepository>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IUsuarioActual _finanzas = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    public DonantesHandlersTests()
    {
        _finanzas.UsuarioId.Returns(Guid.NewGuid());
        _finanzas.Rol.Returns("AdministradorFinanciero");
        _reloj.Ahora.Returns(Ahora);
    }

    private static ContactoDto Contacto(string correo = "ana@empresa.com") => new("Ana Pérez", correo, "0212-5551234");

    private static RegistrarDonanteCommand Comando(string identificacion = "J-12345678-9", string nombre = "Empresas Polar")
        => new(nombre, TipoDeDonante.Empresa, identificacion, Contacto());

    private RegistrarDonanteHandler Registrar() => new(_donantes, _finanzas, _reloj, _publisher);

    internal static Donante DonanteExistente(string identificacion = "J-12345678-9")
        => Donante.Registrar(NombreODenominacion.Crear("Empresas Polar").Valor, TipoDeDonante.Empresa,
            IdentificacionFiscal.Crear(TipoDeDonante.Empresa, identificacion).Valor,
            ContactoDelDonante.Crear("Ana Pérez", "ana@empresa.com", "0212-5551234").Valor, Ahora).Valor;

    // ── Registrar ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Registrar_DonanteValido_SeGuardaActivoYPublicaDonanteRegistrado()
    {
        var r = await Registrar().Handle(Comando(), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Estado.Should().Be(EstadoDonante.Activo);
        r.Valor.Identificacion.Should().Be("J-12345678-9");
        await _donantes.Received(1).AgregarAsync(Arg.Is<Donante>(d => d.Id == r.Valor.Id), Arg.Any<CancellationToken>());
        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<DonanteRegistrado>(o, n => n.DomainEvent.DonanteId == r.Valor.Id)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_CA291_FA1_IdentificacionDuplicada_RechazaYOfreceElExistente()
    {
        var existente = DonanteExistente();
        _donantes.ObtenerPorIdentificacionAsync("J123456789", Arg.Any<CancellationToken>()).Returns(existente);

        var r = await Registrar().Handle(Comando("j123456789"), CancellationToken.None);

        r.Error.Codigo.Should().Be(DonanteErrors.CodigoIdentificacionDuplicada);
        r.Error.Detalles.Should().ContainSingle(d => d.Codigo == "donanteExistenteId" && d.Elemento == existente.Id.ToString());
        await _donantes.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Theory]
    [InlineData("ABC-123", "Empresas Polar", "Donante.IdentificacionInvalida")]
    [InlineData("J-12345678-9", "A", "Donante.NombreInvalido")]
    public async Task Registrar_DatosInvalidos_EsFalloConElCodigoDelVO(string identificacion, string nombre, string codigo)
    {
        (await Registrar().Handle(Comando(identificacion, nombre), CancellationToken.None)).Error.Codigo.Should().Be(codigo);
    }

    [Fact]
    public async Task Registrar_CorreoInvalido_EsFallo()
    {
        var cmd = Comando() with { Contacto = Contacto("sin-arroba") };

        (await Registrar().Handle(cmd, CancellationToken.None)).Error.Should().Be(DonanteErrors.CorreoInvalido);
    }

    [Fact]
    public async Task Registrar_SinContacto_EsFalloDeContacto()
    {
        var r = await Registrar().Handle(Comando() with { Contacto = null! }, CancellationToken.None);

        r.Error.Should().Be(DonanteErrors.ContactoPersonaInvalida);
        await _donantes.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    // ── Contacto y desactivación ──────────────────────────────────────────────

    [Fact]
    public async Task ActualizarContacto_FA6_CambiaYPublicaDonanteActualizado()
    {
        var donante = DonanteExistente();
        donante.LimpiarEventos();
        _donantes.ObtenerPorIdAsync(donante.Id, Arg.Any<CancellationToken>()).Returns(donante);

        var r = await new ActualizarContactoDelDonanteHandler(_donantes, _finanzas, _reloj, _publisher)
            .Handle(new ActualizarContactoDelDonanteCommand(donante.Id, Contacto("compras@empresa.com")), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        donante.Contacto.Correo.Should().Be("compras@empresa.com");
        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<DonanteActualizado>(o, n => n.DomainEvent.DonanteId == donante.Id)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActualizarContacto_ContactoInvalido_EsFallo()
    {
        var donante = DonanteExistente();
        _donantes.ObtenerPorIdAsync(donante.Id, Arg.Any<CancellationToken>()).Returns(donante);

        var r = await new ActualizarContactoDelDonanteHandler(_donantes, _finanzas, _reloj, _publisher)
            .Handle(new ActualizarContactoDelDonanteCommand(donante.Id, new ContactoDto("Ana", "ana@x.com", "1")), CancellationToken.None);

        r.Error.Should().Be(DonanteErrors.TelefonoInvalido);
    }

    [Fact]
    public async Task Desactivar_FA5_PasaAInactivoYPublica()
    {
        var donante = DonanteExistente();
        donante.LimpiarEventos();
        _donantes.ObtenerPorIdAsync(donante.Id, Arg.Any<CancellationToken>()).Returns(donante);

        var r = await new DesactivarDonanteHandler(_donantes, _finanzas, _reloj, _publisher)
            .Handle(new DesactivarDonanteCommand(donante.Id), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        donante.Estado.Should().Be(EstadoDonante.Inactivo);
        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<DonanteDesactivado>(o, n => n.DomainEvent.DonanteId == donante.Id)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ContactoYDesactivar_DonanteInexistente_NoEncontrado()
    {
        (await new ActualizarContactoDelDonanteHandler(_donantes, _finanzas, _reloj, _publisher)
            .Handle(new ActualizarContactoDelDonanteCommand(Guid.NewGuid(), Contacto()), CancellationToken.None))
            .Error.Should().Be(DonanteErrors.NoEncontrado);
        (await new DesactivarDonanteHandler(_donantes, _finanzas, _reloj, _publisher)
            .Handle(new DesactivarDonanteCommand(Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(DonanteErrors.NoEncontrado);
    }

    // ── Consultas ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task Buscar_DevuelveResumenConIdentificacionEnmascarada()
    {
        var donante = DonanteExistente();
        _donantes.BuscarAsync("polar", Arg.Any<CancellationToken>()).Returns([donante]);

        var r = await new BuscarDonantesHandler(_donantes).Handle(new BuscarDonantesQuery("polar"), CancellationToken.None);

        var resumen = r.Valor.Should().ContainSingle().Subject;
        resumen.Id.Should().Be(donante.Id);
        resumen.Nombre.Should().Be("Empresas Polar");
        resumen.Tipo.Should().Be(TipoDeDonante.Empresa);
        resumen.Estado.Should().Be(EstadoDonante.Activo);
        resumen.IdentificacionEnmascarada.Should().Be("J-*****678-9");
    }

    [Fact]
    public async Task ObtenerDetalle_DevuelveIdentificacionYContactoCompletos()
    {
        var donante = DonanteExistente();
        _donantes.ObtenerPorIdAsync(donante.Id, Arg.Any<CancellationToken>()).Returns(donante);

        var r = await new ObtenerDonanteHandler(_donantes).Handle(new ObtenerDonanteQuery(donante.Id), CancellationToken.None);

        r.Valor.Identificacion.Should().Be("J-12345678-9");
        r.Valor.Contacto.Should().Be(new ContactoDto("Ana Pérez", "ana@empresa.com", "0212-5551234"));
        r.Valor.RegistradoEn.Should().Be(Ahora);
    }

    [Fact]
    public async Task ObtenerDetalle_Inexistente_NoEncontrado()
    {
        (await new ObtenerDonanteHandler(_donantes).Handle(new ObtenerDonanteQuery(Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(DonanteErrors.NoEncontrado);
    }

    // ── Validadores ───────────────────────────────────────────────────────────

    [Fact]
    public void ValidadorRegistrar_AcumulaCamposFaltantes()
    {
        var errores = new RegistrarDonanteValidator()
            .Validate(new RegistrarDonanteCommand("", (TipoDeDonante)99, "", new ContactoDto("", "", ""))).Errors;

        errores.Select(e => e.PropertyName).Should().Contain(["Nombre", "Tipo", "Identificacion", "Contacto.Persona", "Contacto.Correo", "Contacto.Telefono"]);
    }

    [Fact]
    public void ValidadorRegistrar_SinContacto_EsInvalido()
    {
        new RegistrarDonanteValidator().Validate(new RegistrarDonanteCommand("Empresa", TipoDeDonante.Empresa, "J-12345678-9", null!))
            .IsValid.Should().BeFalse();
    }

    [Fact]
    public void ValidadorContacto_DonanteVacio_EsInvalido()
    {
        new ActualizarContactoDelDonanteValidator().Validate(new ActualizarContactoDelDonanteCommand(Guid.Empty, Contacto()))
            .IsValid.Should().BeFalse();
    }
}
