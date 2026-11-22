using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Revision.Vencimiento;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Revision;

/// <summary>HU-19: comando AlertarRevisionesVencidas (FA-3, RF-26, RD-78).</summary>
public class AlertarRevisionesVencidasTests
{
    private static readonly DateTimeOffset Ahora = RelojFijo.Momento;
    private readonly ICicloDeEvaluacionRepository _ciclos = Substitute.For<ICicloDeEvaluacionRepository>();
    private readonly ICatalogoDePostulaciones _postulaciones = Substitute.For<ICatalogoDePostulaciones>();
    private readonly ILecturaDeRevision _lectura = Substitute.For<ILecturaDeRevision>();

    private static CicloDeEvaluacion CicloVencido()
    {
        var ciclo = CicloDeEvaluacion.Abrir(CicloId.Nuevo(), ProgramaId.Nuevo(), Ahora.AddDays(-20));
        ciclo.GuardarRubrica(new DefinicionDeRubrica(
            [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), Ahora.AddDays(-15));
        var limite = FechaLimite.Crear(Ahora.AddDays(-1), Ahora.AddDays(-10)).Valor;
        ciclo.RegistrarAsignacion(limite, Ahora.AddDays(-10));
        ciclo.LimpiarEventos();
        return ciclo;
    }

    private AlertarRevisionesVencidasHandler Handler() =>
        new(_ciclos, _postulaciones, _lectura, new RelojFijo());

    [Fact]
    public async Task FA_3_RegistraUnaAlertaPorCicloVencidoConPendientes()
    {
        var ciclo = CicloVencido();
        var p1 = PostulacionId.Nuevo();
        _ciclos.ConRevisionVencidaSinAlerta(Ahora, Arg.Any<CancellationToken>()).Returns([ciclo]);
        _postulaciones.ObtenerEnEvaluacion(ciclo.Id, Arg.Any<CancellationToken>()).Returns([
            new PostulacionEnEvaluacion(p1, PostulanteId.Nuevo(), ciclo.Id, ciclo.ProgramaId, "María", Ahora.AddDays(-15))
        ]);
        _lectura.EvaluacionesDelCiclo(ciclo.Id, Arg.Any<CancellationToken>()).Returns([
            new(EvaluacionId.Nuevo(), p1, UsuarioId.Nuevo(), EstadoEvaluacion.Asignada, null, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), p1, UsuarioId.Nuevo(), EstadoEvaluacion.EnBorrador, null, Array.Empty<NotaEnRevision>())
        ]);

        var resultado = await Handler().Handle(new AlertarRevisionesVencidas(), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(1);
        ciclo.VencimientoNotificadoEn.Should().Be(Ahora);
        var evento = ciclo.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<FechaLimiteDeRevisionVencida>().Subject;
        evento.Pendientes.Should().Be(2);
    }

    [Fact]
    public async Task SinPendientes_NoRegistraNingunaAlerta()
    {
        var ciclo = CicloVencido();
        var p1 = PostulacionId.Nuevo();
        _ciclos.ConRevisionVencidaSinAlerta(Ahora, Arg.Any<CancellationToken>()).Returns([ciclo]);
        _postulaciones.ObtenerEnEvaluacion(ciclo.Id, Arg.Any<CancellationToken>()).Returns([
            new PostulacionEnEvaluacion(p1, PostulanteId.Nuevo(), ciclo.Id, ciclo.ProgramaId, "María", Ahora.AddDays(-15))
        ]);
        _lectura.EvaluacionesDelCiclo(ciclo.Id, Arg.Any<CancellationToken>()).Returns([
            new(EvaluacionId.Nuevo(), p1, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 80m, Array.Empty<NotaEnRevision>())
        ]);

        var resultado = await Handler().Handle(new AlertarRevisionesVencidas(), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(0);
        ciclo.VencimientoNotificadoEn.Should().BeNull();
        ciclo.EventosPendientes.Should().BeEmpty();
    }
}
