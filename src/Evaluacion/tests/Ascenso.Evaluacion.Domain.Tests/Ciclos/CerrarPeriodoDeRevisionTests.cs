using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>
/// Cierre del periodo de revisión del ciclo (HU-19: CA-19.1, CA-19.2, FA-1, FA-2, RD-72, RD-73, RD-74, RD-79).
/// </summary>
public class CerrarPeriodoDeRevisionTests
{
    private static readonly UsuarioId Coordinador = UsuarioId.Nuevo();
    private static readonly UsuarioId Ana = UsuarioId.Nuevo();
    private static readonly UsuarioId Luis = UsuarioId.Nuevo();
    private static readonly UsuarioId Carla = UsuarioId.Nuevo();
    private static readonly DateTimeOffset MomentoDeCierre = Ahora.AddDays(10);

    private static AvanceDePostulacion Postulacion(
        string nombre,
        int asignadas = 0,
        int enBorrador = 0,
        int enviadas = 0,
        int anuladas = 0,
        IReadOnlyList<string>? evaluadoresPendientes = null,
        IReadOnlyList<UsuarioId>? evaluadoresConEnviada = null,
        PostulacionId? id = null) =>
        new(
            id ?? PostulacionId.Nuevo(),
            nombre,
            asignadas,
            enBorrador,
            enviadas,
            anuladas,
            evaluadoresPendientes ?? Array.Empty<string>(),
            evaluadoresConEnviada ?? Array.Empty<UsuarioId>());

    [Fact]
    public void AvanceDePostulacion_CalculaPendientesSinEvaluacionesYValidas()
    {
        var sinEval = Postulacion("Sofía Ruiz");
        var mixta = Postulacion("Juan Pérez", asignadas: 1, enBorrador: 1, enviadas: 2, anuladas: 1,
            evaluadoresPendientes: ["Ana Pérez", "Luis Gómez"],
            evaluadoresConEnviada: [Ana, Luis]);

        var avance = new AvanceDeRevision([sinEval, mixta]);

        sinEval.SinEvaluaciones.Should().BeTrue();
        sinEval.Pendientes.Should().Be(0);
        sinEval.Validas.Should().Be(0);

        mixta.SinEvaluaciones.Should().BeFalse();
        mixta.Pendientes.Should().Be(2);
        mixta.Validas.Should().Be(4);

        avance.Pendientes.Should().Be(2);
        avance.Postulacion(mixta.PostulacionId).Should().Be(mixta);
        avance.Postulacion(PostulacionId.Nuevo()).Should().BeNull();
    }

    [Fact]
    public void CA_19_1_TodasConDosEnviadas_CierraElPeriodo_YRegistraEventoConEvaluadoresSinRepetir()
    {
        var ciclo = ConRubricaCongelada();
        var avance = new AvanceDeRevision([
            Postulacion("María López", enviadas: 2, evaluadoresConEnviada: [Ana, Luis]),
            Postulacion("Pedro Gómez", enviadas: 2, evaluadoresConEnviada: [Luis, Carla])
        ]);

        var resultado = ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre);

        resultado.EsExito.Should().BeTrue();
        ciclo.Periodo.EstaCerrado.Should().BeTrue();
        ciclo.Periodo.FechaDeCierre.Should().Be(MomentoDeCierre);
        var evento = ciclo.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<PeriodoDeRevisionCerrado>().Subject;
        evento.CicloId.Should().Be(ciclo.Id);
        evento.ProgramaId.Should().Be(ciclo.ProgramaId);
        evento.CoordinadorId.Should().Be(Coordinador);
        evento.Evaluadores.Should().BeEquivalentTo([Ana, Luis, Carla]);
        evento.OcurridoEn.Should().Be(MomentoDeCierre);
    }

    [Fact]
    public void ConExcepcionDeEvaluadorUnico_UnaEnviadaAlcanza()
    {
        var ciclo = ConRubricaCongelada();
        var postulacionId = PostulacionId.Nuevo();
        ciclo.AutorizarEvaluadorUnico(postulacionId, Justificacion.Crear("Solo hay un evaluador disponible").Valor,
            Coordinador, Ahora);
        ciclo.LimpiarEventos();

        var avance = new AvanceDeRevision([
            Postulacion("María López", enviadas: 1, evaluadoresConEnviada: [Ana], id: postulacionId)
        ]);

        var resultado = ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre);

        resultado.EsExito.Should().BeTrue();
        ciclo.Periodo.EstaCerrado.Should().BeTrue();
    }

    [Fact]
    public void UnaAnulada_NoImpideElCierre_SiCumpleElMinimoDeEnviadas()
    {
        var ciclo = ConRubricaCongelada();
        var avance = new AvanceDeRevision([
            Postulacion("María López", enviadas: 2, anuladas: 1, evaluadoresConEnviada: [Ana, Luis])
        ]);

        var resultado = ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre);

        resultado.EsExito.Should().BeTrue();
        ciclo.Periodo.EstaCerrado.Should().BeTrue();
    }

    [Fact]
    public void CA_19_2_FA_1_UnaEnBorrador_BloqueaElCierre_ConCantidadPostulacionYEvaluador()
    {
        var ciclo = ConRubricaCongelada();
        var avance = new AvanceDeRevision([
            Postulacion("María López", enBorrador: 1, enviadas: 1,
                evaluadoresPendientes: ["Ana Pérez"],
                evaluadoresConEnviada: [Luis])
        ]);

        var resultado = ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(CicloErrors.CodigoEvaluacionesPendientes);
        resultado.Error.Descripcion.Should().Contain("Existen 1 evaluaciones pendientes de envío");
        resultado.Error.Descripcion.Should().Contain("María López");
        resultado.Error.Descripcion.Should().Contain("Ana Pérez");
        ciclo.Periodo.EstaAbierto.Should().BeTrue();
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void FA_2_EnviadaYAnuladaSinExcepcion_BloqueaElCierre_ConRequiereReasignacion()
    {
        var ciclo = ConRubricaCongelada();
        var avance = new AvanceDeRevision([
            Postulacion("María López", enviadas: 1, anuladas: 1, evaluadoresConEnviada: [Ana])
        ]);

        var resultado = ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(CicloErrors.CodigoPostulacionesBajoMinimo);
        resultado.Error.Descripcion.Should().Contain("María López");
        resultado.Error.Descripcion.Should().Contain("Requiere reasignación");
        ciclo.Periodo.EstaAbierto.Should().BeTrue();
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_73_PostulacionSinEvaluaciones_BloqueaElCierre_ConSinEvaluacionesAsignadas()
    {
        var ciclo = ConRubricaCongelada();
        var avance = new AvanceDeRevision([
            Postulacion("Sofía Ruiz")
        ]);

        var resultado = ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(CicloErrors.CodigoPostulacionesBajoMinimo);
        resultado.Error.Descripcion.Should().Contain("Sofía Ruiz");
        resultado.Error.Descripcion.Should().Contain("Sin evaluaciones asignadas");
        ciclo.Periodo.EstaAbierto.Should().BeTrue();
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_72_PendientesSeInformanAntesQueLosMinimos()
    {
        var ciclo = ConRubricaCongelada();
        var avance = new AvanceDeRevision([
            Postulacion("María López", asignadas: 1, enviadas: 1, evaluadoresPendientes: ["Ana Pérez"],
                evaluadoresConEnviada: [Luis]),
            Postulacion("Sofía Ruiz")
        ]);

        var resultado = ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(CicloErrors.CodigoEvaluacionesPendientes);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_74_PeriodoYaCerrado_SeRechazaSinEventos()
    {
        var ciclo = ConRubricaCongelada();
        var avance = new AvanceDeRevision([
            Postulacion("María López", enviadas: 2, evaluadoresConEnviada: [Ana, Luis])
        ]);
        ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();

        var resultado = ciclo.CerrarPeriodoDeRevision(avance, Coordinador, MomentoDeCierre.AddHours(1));

        resultado.Error.Should().Be(CicloErrors.PeriodoDeRevisionCerrado);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_74_PeriodoNoIniciado_SeRechazaConRevisionNoIniciada()
    {
        var ciclo = ConRubricaVigente();

        var resultado = ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, Coordinador, MomentoDeCierre);

        resultado.Error.Should().Be(CicloErrors.RevisionNoIniciada);
        ciclo.Periodo.Estado.Should().Be(EstadoPeriodo.NoIniciado);
        ciclo.EventosPendientes.Should().BeEmpty();
    }
}
