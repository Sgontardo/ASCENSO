using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Comites.DesactivarMiembro;
using Ascenso.Evaluacion.Application.Comites.DesignarJefatura;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Comites;

public class JefaturaYDesactivacionTests
{
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly MiembroCandidato _ana = new(UsuarioId.Nuevo(), "Ana Pérez", TipoDeMiembro.Interno);
    private readonly MiembroCandidato _luis = new(UsuarioId.Nuevo(), "Luis Gómez", TipoDeMiembro.Externo);

    private ComiteEvaluador ComiteConAnaYLuis()
    {
        var comite = ComiteEvaluador.Conformar(_programa);
        comite.AgregarMiembro(_ana, RelojFijo.Momento);
        comite.AgregarMiembro(_luis, RelojFijo.Momento);
        comite.LimpiarEventos();
        _comites.ObtenerDelPrograma(_programa, Arg.Any<CancellationToken>()).Returns(comite);
        return comite;
    }

    [Fact]
    public async Task CA_14_3_DesignarJefatura_ReemplazaALaAnterior_YDevuelveElComite()
    {
        var comite = ComiteConAnaYLuis();
        comite.DesignarJefatura(_ana.UsuarioId, RelojFijo.Momento);
        var handler = new DesignarJefaturaDelComiteHandler(_comites, new RelojFijo());

        var resultado = await handler.Handle(
            new DesignarJefaturaDelComite(_programa.Valor, _luis.UsuarioId.Valor), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Comite.JefaturaId.Should().Be(_luis.UsuarioId.Valor);
        resultado.Valor.Comite.Miembros.Should().ContainSingle(m => m.EsJefatura)
            .Which.UsuarioId.Should().Be(_luis.UsuarioId.Valor);
    }

    [Fact]
    public async Task DesignarJefatura_AUnMiembroInactivo_DevuelveElErrorDelDominio()
    {
        var comite = ComiteConAnaYLuis();
        comite.DesactivarMiembro(_luis.UsuarioId, RelojFijo.Momento);
        var handler = new DesignarJefaturaDelComiteHandler(_comites, new RelojFijo());

        var resultado = await handler.Handle(
            new DesignarJefaturaDelComite(_programa.Valor, _luis.UsuarioId.Valor), CancellationToken.None);

        resultado.Error.Should().Be(ComiteErrors.MiembroNoActivo);
    }

    [Fact]
    public async Task DesignarJefatura_EnUnProgramaSinComite_DevuelveComiteNoEncontrado()
    {
        var handler = new DesignarJefaturaDelComiteHandler(_comites, new RelojFijo());

        var resultado = await handler.Handle(
            new DesignarJefaturaDelComite(_programa.Valor, _ana.UsuarioId.Valor), CancellationToken.None);

        resultado.Error.Should().Be(ComiteErrors.ComiteNoEncontrado);
    }

    [Fact]
    public async Task DesactivarMiembro_LoDejaInactivo_YAdvierteSiQuedaBajoElMinimo()
    {
        var comite = ComiteConAnaYLuis();
        var handler = new DesactivarMiembroDelComiteHandler(_comites, new RelojFijo());

        var resultado = await handler.Handle(
            new DesactivarMiembroDelComite(_programa.Valor, _ana.UsuarioId.Valor), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        comite.EsMiembroActivo(_ana.UsuarioId).Should().BeFalse();
        comite.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<MiembroDesactivadoDelComite>();
        resultado.Valor.Advertencias.Should().ContainSingle().Which.Should().Be(RespuestaDelComite.AdvertenciaDeMinimo);
    }

    [Fact]
    public async Task DesactivarMiembro_QueNoPerteneceAlComite_DevuelveMiembroNoEncontrado()
    {
        ComiteConAnaYLuis();
        var handler = new DesactivarMiembroDelComiteHandler(_comites, new RelojFijo());

        var resultado = await handler.Handle(
            new DesactivarMiembroDelComite(_programa.Valor, Guid.NewGuid()), CancellationToken.None);

        resultado.Error.Should().Be(ComiteErrors.MiembroNoEncontrado);
    }

    [Fact]
    public async Task DesactivarMiembro_EnUnProgramaSinComite_DevuelveComiteNoEncontrado()
    {
        var handler = new DesactivarMiembroDelComiteHandler(_comites, new RelojFijo());

        var resultado = await handler.Handle(
            new DesactivarMiembroDelComite(_programa.Valor, _ana.UsuarioId.Valor), CancellationToken.None);

        resultado.Error.Should().Be(ComiteErrors.ComiteNoEncontrado);
    }

    [Fact]
    public void Validadores_RechazanIdsVacios()
    {
        new DesignarJefaturaDelComiteValidator().Validate(new DesignarJefaturaDelComite(_programa.Valor, Guid.Empty))
            .IsValid.Should().BeFalse();
        new DesactivarMiembroDelComiteValidator().Validate(new DesactivarMiembroDelComite(Guid.Empty, Guid.NewGuid()))
            .IsValid.Should().BeFalse();
    }
}
