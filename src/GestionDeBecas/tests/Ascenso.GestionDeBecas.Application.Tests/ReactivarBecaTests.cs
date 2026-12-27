using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using NSubstitute;
using Xunit;

namespace Ascenso.GestionDeBecas.Application.Tests;

public class ReactivarBecaTests
{
    [Theory]
    [InlineData("Inscrito", true, true, true)]
    [InlineData("Retirado", true, true, false)]
    [InlineData("Inscrito", false, true, false)]
    [InlineData("Inscrito", true, false, false)]
    public async Task ReactivarBeca_ConRequisitosValidos_VerificaPermisoConvenioYMatricula(string estado, bool autorizado, bool convenio, bool exito)
    {
        var actor = Guid.NewGuid();
        var decision = ContextoDeDecision.Crear(actor, "Coordinador", DateTimeOffset.UtcNow, "Revisión").Valor;
        var b = Beca.Otorgar(new(BecaId.Nuevo(), OfertaId.Nuevo(), BecarioId.Nuevo(), PersonaId.Nuevo(),
            ProgramaId.Nuevo(), UniversidadId.Nuevo(), PeriodoAcademico.Crear("2026-1").Valor, Guid.NewGuid(),
            Dinero.Crear(600, "USD").Valor, 2, false), decision).Valor;
        b.Suspender(TipoDeSuspension.PorIncumplimientoORevision, "Motivo", "Informe", null, true, decision);
        var repo = Substitute.For<IBecaRepository>();
        repo.ObtenerPorIdAsync(b.Id, default).Returns(b);
        repo.ObtenerParaSuspensionAsync(b.Id, default).Returns(Result.Exito(b));
        var permiso = Substitute.For<IConflictoDeInteresPort>();
        permiso.VerificarAsync(actor, b.ProgramaId.Valor, b.PersonaId.Valor, default)
            .Returns(autorizado ? Result.Exito() : (Result)Error.AccesoDenegado);
        var calendario = Substitute.For<IPeriodoDeReactivacion>();
        calendario.ActualAsync(default).Returns(Result.Exito(new PeriodoVigente(b.PeriodoAcademicoId, b.PeriodoActual)));
        var config = Substitute.For<IConfiguracionDelPrograma>();
        config.Obtener(b.ProgramaId.Valor, b.UniversidadId.Valor, default)
            .Returns(Result.Exito(new ConfiguracionAcademica(0, 20, [], actor, true, convenio)));
        var fabrica = Substitute.For<IFabricaDeProveedores>();
        var proveedor = Substitute.For<IProveedorEstatusAcademico>();
        fabrica.Obtener(b.UniversidadId.Valor).Returns(proveedor);
        var identificacion = Substitute.For<IIdentificacionAcademica>();
        identificacion.Obtener(b.OfertaId.Valor, b.ProgramaId.Valor, default).Returns("doc");
        proveedor.ObtenerMatriculaVigente(b.UniversidadId.Valor, "doc", "2026-1", default)
            .Returns(new RespuestaAcademica(EstadoConsulta.Certificada,
                new(new(1, new(15, 3, 0, estado, new()), 20, "certificado"))));
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(decision.Instante);
        var handler = new ReactivarBecaHandler(repo, permiso, calendario, Substitute.For<IConstanciasDeMatricula>(),
            fabrica, identificacion, config, reloj, TimeZoneInfo.Utc);
        var resultado = await handler.Handle(new(b.Id.Valor, actor, "Revisada", "Proveedor", null), default);
        Assert.Equal(exito, resultado.EsExito);
        Assert.Equal(exito ? EstadoBeca.Activa : EstadoBeca.Suspendida, b.Estado);
        if (!autorizado || !convenio) fabrica.DidNotReceive().Obtener(Arg.Any<Guid>());
    }
}
