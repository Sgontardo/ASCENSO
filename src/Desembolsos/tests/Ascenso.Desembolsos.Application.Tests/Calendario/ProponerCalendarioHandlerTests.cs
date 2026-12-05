using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class ProponerCalendarioHandlerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ProponerCalendario Comando(EscenarioDeProgramacion e, ModalidadDePago modalidad) =>
        new(e.Beca.BecaId.Valor, modalidad);

    [Fact]
    public async Task CA_42_1_Mensual_propone_4_desembolsos_de_300_al_becario()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProponer().Handle(Comando(e, ModalidadDePago.Mensual), Ct);

        r.EsExito.Should().BeTrue();
        r.Valor.Periodo.Should().Be("2026-1");
        r.Valor.Modalidad.Should().Be("Mensual");
        r.Valor.MontoAprobado.Should().Be(1200m);
        r.Valor.Desembolsos.Select(d => d.Monto).Should().Equal(300m, 300m, 300m, 300m);
        r.Valor.Desembolsos.Select(d => d.Fecha).Should().Equal(
            new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 1), new DateOnly(2026, 5, 1), new DateOnly(2026, 6, 1));
        r.Valor.Desembolsos.Should().OnlyContain(d => d.DestinatarioTipo == "Becario" && d.Moneda == "USD");
    }

    [Fact]
    public async Task Por_semestre_propone_un_desembolso_por_el_total()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProponer().Handle(Comando(e, ModalidadDePago.PorSemestre), Ct);

        var unico = r.Valor.Desembolsos.Should().ContainSingle().Subject;
        unico.Monto.Should().Be(1200m);
        unico.Fecha.Should().Be(new DateOnly(2026, 3, 1));
    }

    [Fact]
    public async Task CA_42_2_Pago_directo_propone_un_desembolso_a_la_universidad_aliada()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProponer().Handle(Comando(e, ModalidadDePago.PagoDirectoALaUniversidad), Ct);

        r.Valor.Desembolsos.Should().ContainSingle().Which.DestinatarioTipo.Should().Be("UniversidadAliada");
    }

    [Fact]
    public async Task Pago_directo_en_una_beca_sin_universidad_aliada_falla()
    {
        var e = new EscenarioDeProgramacion();
        e.UsarBeca(e.Beca with { UniversidadId = null });

        var r = await e.HandlerDeProponer().Handle(Comando(e, ModalidadDePago.PagoDirectoALaUniversidad), Ct);

        r.Error.Codigo.Should().Be("Planificacion.SinUniversidadAliada");
    }

    [Fact]
    public async Task Proponer_no_guarda_nada_ni_envia_avisos()
    {
        var e = new EscenarioDeProgramacion();
        e.SinDatosDePago();

        var r = await e.HandlerDeProponer().Handle(Comando(e, ModalidadDePago.Mensual), Ct);

        r.EsExito.Should().BeTrue();
        await e.Calendarios.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
        await e.Avisos.DidNotReceiveWithAnyArgs().SolicitarRegistroDeDatosDePagoAsync(default, default, default);
    }

    [Fact]
    public async Task Beca_inexistente_es_NoEncontrado()
    {
        var e = new EscenarioDeProgramacion();
        e.SinBecaEnLaReplica();

        var r = await e.HandlerDeProponer().Handle(Comando(e, ModalidadDePago.Mensual), Ct);

        r.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task Modalidad_inexistente_es_error_de_validacion()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProponer().Handle(Comando(e, (ModalidadDePago)99), Ct);

        r.Error.Codigo.Should().Be("Validacion.Datos");
    }

    [Fact]
    public async Task Sin_el_rol_de_administrador_financiero_se_niega_el_acceso()
    {
        var e = new EscenarioDeProgramacion();
        e.Usuario.TieneRol(Arg.Any<string>()).Returns(false);

        var r = await e.HandlerDeProponer().Handle(Comando(e, ModalidadDePago.Mensual), Ct);

        r.Error.Should().Be(Error.AccesoDenegado);
    }
}
