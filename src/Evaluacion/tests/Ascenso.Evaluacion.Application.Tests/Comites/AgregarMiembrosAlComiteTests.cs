using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Comites.AgregarMiembros;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Comites;

public class AgregarMiembrosAlComiteTests
{
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly IDirectorioDeEvaluadores _directorio = Substitute.For<IDirectorioDeEvaluadores>();
    private readonly ProgramaId _programa = ProgramaId.Nuevo();

    private AgregarMiembrosAlComiteHandler Handler() => new(_comites, _directorio, new RelojFijo());

    private MiembroCandidato EnDirectorio(string nombre, TipoDeMiembro tipo)
    {
        var candidato = new MiembroCandidato(UsuarioId.Nuevo(), nombre, tipo);
        _directorio.Obtener(candidato.UsuarioId, Arg.Any<CancellationToken>()).Returns(candidato);
        return candidato;
    }

    [Fact]
    public async Task CA_14_1_ProgramaSinComite_CreaElComite_ConUnInternoYUnExterno()
    {
        var ana = EnDirectorio("Ana Pérez", TipoDeMiembro.Interno);
        var luis = EnDirectorio("Luis Gómez", TipoDeMiembro.Externo);
        ComiteEvaluador? agregado = null;
        _comites.Agregar(Arg.Do<ComiteEvaluador>(c => agregado = c));

        var resultado = await Handler().Handle(
            new AgregarMiembrosAlComite(_programa.Valor, new[] { ana.UsuarioId.Valor, luis.UsuarioId.Valor }),
            CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        agregado.Should().NotBeNull();
        agregado!.ProgramaId.Should().Be(_programa);
        agregado.EventosPendientes.OfType<MiembroAgregadoAlComite>().Should().HaveCount(2);
        resultado.Valor.Comite.Miembros.Should().HaveCount(2).And.OnlyContain(m => m.Activo);
        resultado.Valor.Comite.Miembros.Select(m => m.Tipo).Should().BeEquivalentTo("Interno", "Externo");
        resultado.Valor.Advertencias.Should().BeEmpty();
    }

    [Fact]
    public async Task ComiteExistente_NoSeVuelveACrear()
    {
        var existente = ComiteEvaluador.Conformar(_programa);
        _comites.ObtenerDelPrograma(_programa, Arg.Any<CancellationToken>()).Returns(existente);
        var ana = EnDirectorio("Ana Pérez", TipoDeMiembro.Interno);

        var resultado = await Handler().Handle(
            new AgregarMiembrosAlComite(_programa.Valor, new[] { ana.UsuarioId.Valor }), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        _comites.DidNotReceive().Agregar(Arg.Any<ComiteEvaluador>());
        existente.EsMiembroActivo(ana.UsuarioId).Should().BeTrue();
    }

    [Fact]
    public async Task FA_2_UnUsuarioSinRol_RechazaTodoElLote_SinCrearNiModificarElComite()
    {
        var existente = ComiteEvaluador.Conformar(_programa);
        _comites.ObtenerDelPrograma(_programa, Arg.Any<CancellationToken>()).Returns(existente);
        var ana = EnDirectorio("Ana Pérez", TipoDeMiembro.Interno);
        var sinRol = Guid.NewGuid(); // el directorio devuelve null

        var resultado = await Handler().Handle(
            new AgregarMiembrosAlComite(_programa.Valor, new[] { ana.UsuarioId.Valor, sinRol }), CancellationToken.None);

        resultado.Error.Should().Be(ComiteErrors.UsuarioSinRolDeEvaluador);
        existente.Miembros.Should().BeEmpty();
        existente.EventosPendientes.Should().BeEmpty();
        _comites.DidNotReceive().Agregar(Arg.Any<ComiteEvaluador>());
    }

    [Fact]
    public async Task CA_14_2_ComiteConUnSoloMiembroActivo_DevuelveLaAdvertenciaDeMinimo()
    {
        var ana = EnDirectorio("Ana Pérez", TipoDeMiembro.Interno);

        var resultado = await Handler().Handle(
            new AgregarMiembrosAlComite(_programa.Valor, new[] { ana.UsuarioId.Valor }), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Advertencias.Should().ContainSingle()
            .Which.Should().Be("El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones");
    }

    [Fact]
    public async Task UsuariosRepetidosEnLaSolicitud_SeAgreganUnaSolaVez()
    {
        var ana = EnDirectorio("Ana Pérez", TipoDeMiembro.Interno);
        ComiteEvaluador? agregado = null;
        _comites.Agregar(Arg.Do<ComiteEvaluador>(c => agregado = c));

        await Handler().Handle(
            new AgregarMiembrosAlComite(_programa.Valor, new[] { ana.UsuarioId.Valor, ana.UsuarioId.Valor }),
            CancellationToken.None);

        agregado!.Miembros.Should().ContainSingle();
    }

    [Fact]
    public void Validador_RechazaSolicitudSinUsuarios_OConIdsVacios()
    {
        var validador = new AgregarMiembrosAlComiteValidator();

        validador.Validate(new AgregarMiembrosAlComite(_programa.Valor, Array.Empty<Guid>())).IsValid.Should().BeFalse();
        validador.Validate(new AgregarMiembrosAlComite(_programa.Valor, new[] { Guid.Empty })).IsValid.Should().BeFalse();
        validador.Validate(new AgregarMiembrosAlComite(Guid.Empty, new[] { Guid.NewGuid() })).IsValid.Should().BeFalse();
        validador.Validate(new AgregarMiembrosAlComite(_programa.Valor, new[] { Guid.NewGuid() })).IsValid.Should().BeTrue();
    }
}
