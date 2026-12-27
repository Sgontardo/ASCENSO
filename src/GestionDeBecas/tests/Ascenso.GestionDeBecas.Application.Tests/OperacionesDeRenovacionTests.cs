using Ascenso.GestionDeBecas.Application.Renovaciones;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests;

public class OperacionesDeRenovacionTests
{
    [Fact]
    public async Task Bandeja_consulta_conflicto_una_vez_por_persona_y_excluye_conflictos()
    {
        var actor = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var acceso = Substitute.For<IAccesoRenovaciones>();
        var lectura = Substitute.For<ILecturaRenovaciones>();
        var caso = new Candidata(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),persona,Guid.NewGuid());
        lectura.Pendientes(default).Returns(new[] { caso, caso with { Id = Guid.NewGuid() }, caso with { Programa = Guid.NewGuid() } });
        acceso.VerificarVisibilidadAsync(actor,Arg.Any<Guid>(),persona,default).Returns(Domain.Comun.Result.Exito());
        acceso.Conflicto(actor,persona,default).Returns(Domain.Comun.Result.Exito(true));
        var handler = new BandejaRenovaciones(lectura,acceso,Substitute.For<Abstracciones.IBecaRepository>(),
            Substitute.For<IContextosDeRenovacion>(),Substitute.For<Seguimiento.IConfiguracionDelPrograma>());
        Assert.Empty((await handler.Handle(new(actor),default)).Valor);
        await acceso.Received(1).Conflicto(actor,persona,default);
        await acceso.Received(2).VerificarVisibilidadAsync(actor,Arg.Any<Guid>(),persona,default);
        await acceso.DidNotReceiveWithAnyArgs().VerificarAsync(default,default,default,default);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(3, 15)]
    [InlineData(4, 30)]
    [InlineData(5, 60)]
    [InlineData(15, 60)]
    public void OperacionesDeRenovacion_AnteFalloParcial_AplicaRecuperacionProgresiva(int intento, int minutos) =>
        GestionarReservaDeRenovacion.Espera(intento).Should().Be(TimeSpan.FromMinutes(minutos));

    [Fact]
    public async Task Ventana_invertida_no_se_persiste()
    {
        var repo = Substitute.For<IVentanasDeRenovacion>();
        var ahora = DateTimeOffset.UtcNow;
        var evento = new RegistrarVentanaDeRenovacion(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2", ahora, ahora.AddDays(-1));
        (await new RegistrarVentanaHandler(repo).Handle(evento, default)).EsFallo.Should().BeTrue();
        repo.ReceivedCalls().Should().BeEmpty();
    }

    private static (Domain.CicloDeVida.Becas.Beca Beca, Domain.CicloDeVida.Becas.Renovacion Renovacion) CrearBecaConSolicitud(bool reservada)
    {
        var ahora = DateTimeOffset.UtcNow;
        var programa = new Domain.Comun.ProgramaId(Guid.NewGuid());
        var decision = Domain.Comun.ContextoDeDecision.Crear(Guid.NewGuid(), "Sistema", ahora, "Alta").Valor;
        var beca = Domain.CicloDeVida.Becas.Beca.Otorgar(
            new(new(Guid.NewGuid()), new(Guid.NewGuid()), new(Guid.NewGuid()), new(Guid.NewGuid()),
                programa, new(Guid.NewGuid()), Domain.Comun.PeriodoAcademico.Crear("2026-1").Valor, Guid.NewGuid(),
                Domain.Comun.Dinero.Crear(900, "USD").Valor, 4, false), decision).Valor;
        beca.Activar(decision);
        var ventana = new Domain.CicloDeVida.Becas.VentanaDeRenovacion(
            programa, Guid.NewGuid(), Domain.Comun.PeriodoAcademico.Crear("2026-2").Valor, ahora.AddDays(-1), ahora.AddDays(1));
        var renovacion = beca.SolicitarRenovacion(Guid.NewGuid(), ventana, Domain.Comun.Dinero.Crear(675, "USD").Valor, decision).Valor;
        beca.RegistrarResultadoDeReserva(renovacion.Id, reservada ? Guid.NewGuid() : null, decision);
        return (beca, renovacion);
    }

    [Fact]
    public async Task Responsable_alterno_autorizado_por_area7_ve_la_bandeja_y_puede_aprobar()
    {
        var (beca, renovacion) = CrearBecaConSolicitud(reservada: true);
        var coordinadorTitularConConflicto = Guid.NewGuid();
        var responsableAlterno = Guid.NewGuid();
        var config = new Domain.Seguimiento.ConfiguracionAcademica(
            0, 20, [], coordinadorTitularConConflicto, PromedioMinimoDeRenovacion: 15m);
        var evaluacion = new Domain.CicloDeVida.Becas.EvaluacionAcademicaVigente(beca.Id, beca.PeriodoAcademicoId, true, 16m, false);

        var becas = Substitute.For<Abstracciones.IBecaRepository>();
        becas.ObtenerPorIdAsync(beca.Id, default).Returns(beca);
        becas.ObtenerPorIdConBloqueoAsync(beca.Id, default).Returns(beca);
        var lectura = Substitute.For<ILecturaRenovaciones>();
        lectura.Pendientes(default).Returns(new[]
        {
            new Candidata(renovacion.Id, beca.Id.Valor, beca.ProgramaId.Valor, beca.PersonaId.Valor, beca.UniversidadId.Valor)
        });
        lectura.Evaluar(beca, null, default).Returns(evaluacion);
        lectura.UltimasCifras(beca.ProgramaId.Valor, default).Returns(new Cifras(1400m, DateTimeOffset.UtcNow));
        lectura.Historial(beca.Id.Valor, default).Returns(Array.Empty<Hito>());
        var acceso = Substitute.For<IAccesoRenovaciones>();
        acceso.VerificarVisibilidadAsync(responsableAlterno, beca.ProgramaId.Valor, beca.PersonaId.Valor, default)
            .Returns(Domain.Comun.Result.Exito());
        acceso.VerificarAsync(responsableAlterno, beca.ProgramaId.Valor, beca.PersonaId.Valor, default)
            .Returns(Domain.Comun.Result.Exito());
        acceso.Conflicto(responsableAlterno, beca.PersonaId.Valor, default).Returns(Domain.Comun.Result.Exito(false));
        var programas = Substitute.For<Seguimiento.IConfiguracionDelPrograma>();
        programas.Obtener(beca.ProgramaId.Valor, beca.UniversidadId.Valor, default).Returns(Domain.Comun.Result.Exito(config));
        var contextos = Substitute.For<IContextosDeRenovacion>();
        var reloj = Substitute.For<Abstracciones.IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);

        var bandeja = new BandejaRenovaciones(lectura, acceso, becas, contextos, programas);
        var casos = (await bandeja.Handle(new(responsableAlterno), default)).Valor;
        casos.Should().ContainSingle().Which.PuedeAprobar.Should().BeTrue();

        var reservas = new GestionarReservaDeRenovacion(Substitute.For<IIntentosDeReserva>(),
            Substitute.For<IReservaDeRenovacion>(), becas, Substitute.For<Abstracciones.IUnidadDeTrabajo>(), reloj);
        var operaciones = new OperacionesDeRenovacion(becas, contextos, reservas, acceso, lectura, programas,
            Substitute.For<ILiberarRenovacion>(), Substitute.For<Abstracciones.IUnidadDeTrabajo>(), reloj);
        var aprobada = await operaciones.Handle(new AprobarRenovacion(beca.Id.Valor, renovacion.Id, responsableAlterno), default);
        aprobada.EsExito.Should().BeTrue();
        aprobada.Valor.Estado.Should().Be("Aprobada");
    }

    [Fact]
    public async Task Rechazo_por_falta_de_presupuesto_conserva_estado_de_la_beca_sin_reservar()
    {
        var (beca, renovacion) = CrearBecaConSolicitud(reservada: false);
        var coordinador = Guid.NewGuid();
        var config = new Domain.Seguimiento.ConfiguracionAcademica(0, 20, [], coordinador, PromedioMinimoDeRenovacion: 15m);
        var evaluacion = new Domain.CicloDeVida.Becas.EvaluacionAcademicaVigente(beca.Id, beca.PeriodoAcademicoId, true, 17m, false);

        var becas = Substitute.For<Abstracciones.IBecaRepository>();
        becas.ObtenerPorIdAsync(beca.Id, default).Returns(beca);
        becas.ObtenerPorIdConBloqueoAsync(beca.Id, default).Returns(beca);
        var lectura = Substitute.For<ILecturaRenovaciones>();
        lectura.Evaluar(beca, null, default).Returns(evaluacion);
        var acceso = Substitute.For<IAccesoRenovaciones>();
        acceso.VerificarAsync(coordinador, beca.ProgramaId.Valor, beca.PersonaId.Valor, default).Returns(Domain.Comun.Result.Exito());
        acceso.Conflicto(coordinador, beca.PersonaId.Valor, default).Returns(Domain.Comun.Result.Exito(false));
        var programas = Substitute.For<Seguimiento.IConfiguracionDelPrograma>();
        programas.Obtener(beca.ProgramaId.Valor, beca.UniversidadId.Valor, default).Returns(Domain.Comun.Result.Exito(config));
        var intentos = Substitute.For<IIntentosDeReserva>();
        var reloj = Substitute.For<Abstracciones.IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);
        var reservas = new GestionarReservaDeRenovacion(intentos, Substitute.For<IReservaDeRenovacion>(),
            becas, Substitute.For<Abstracciones.IUnidadDeTrabajo>(), reloj);
        var operaciones = new OperacionesDeRenovacion(becas, Substitute.For<IContextosDeRenovacion>(), reservas,
            acceso, lectura, programas, Substitute.For<ILiberarRenovacion>(), Substitute.For<Abstracciones.IUnidadDeTrabajo>(), reloj);

        var r = await operaciones.Handle(new RechazarRenovacion(
            beca.Id.Valor, renovacion.Id, coordinador, "sin presupuesto disponible en el programa"), default);
        r.EsExito.Should().BeTrue();
        r.Valor.Estado.Should().Be("Rechazada");
        beca.Estado.Should().Be(Domain.CicloDeVida.Becas.EstadoBeca.Activa);
        intentos.ReceivedCalls().Should().BeEmpty();
    }

    [Theory]
    [InlineData(13, false, "PromedioInsuficiente")]
    [InlineData(16, true, "Primero debe decidirse la consecuencia pendiente.")]
    public async Task Aprobacion_rechaza_promedio_bajo_o_consecuencia_pendiente_sin_pedir_presupuesto(
        decimal promedio, bool consecuenciaPendiente, string fragmentoEsperado)
    {
        var (beca, renovacion) = CrearBecaConSolicitud(reservada: false);
        var coordinador = Guid.NewGuid();
        var config = new Domain.Seguimiento.ConfiguracionAcademica(0, 20, [], coordinador, PromedioMinimoDeRenovacion: 15m);
        var evaluacion = new Domain.CicloDeVida.Becas.EvaluacionAcademicaVigente(
            beca.Id, beca.PeriodoAcademicoId, true, promedio, consecuenciaPendiente);

        var becas = Substitute.For<Abstracciones.IBecaRepository>();
        becas.ObtenerPorIdAsync(beca.Id, default).Returns(beca);
        becas.ObtenerPorIdConBloqueoAsync(beca.Id, default).Returns(beca);
        var lectura = Substitute.For<ILecturaRenovaciones>();
        lectura.Evaluar(beca, null, default).Returns(evaluacion);
        var acceso = Substitute.For<IAccesoRenovaciones>();
        acceso.VerificarAsync(coordinador, beca.ProgramaId.Valor, beca.PersonaId.Valor, default).Returns(Domain.Comun.Result.Exito());
        acceso.Conflicto(coordinador, beca.PersonaId.Valor, default).Returns(Domain.Comun.Result.Exito(false));
        var programas = Substitute.For<Seguimiento.IConfiguracionDelPrograma>();
        programas.Obtener(beca.ProgramaId.Valor, beca.UniversidadId.Valor, default).Returns(Domain.Comun.Result.Exito(config));
        var intentos = Substitute.For<IIntentosDeReserva>();
        var reloj = Substitute.For<Abstracciones.IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);
        var reservas = new GestionarReservaDeRenovacion(intentos, Substitute.For<IReservaDeRenovacion>(),
            becas, Substitute.For<Abstracciones.IUnidadDeTrabajo>(), reloj);
        var operaciones = new OperacionesDeRenovacion(becas, Substitute.For<IContextosDeRenovacion>(), reservas,
            acceso, lectura, programas, Substitute.For<ILiberarRenovacion>(), Substitute.For<Abstracciones.IUnidadDeTrabajo>(), reloj);

        var r = await operaciones.Handle(new AprobarRenovacion(beca.Id.Valor, renovacion.Id, coordinador), default);
        r.EsFallo.Should().BeTrue();
        r.Error.Mensaje.Should().Contain(fragmentoEsperado);
        intentos.ReceivedCalls().Should().BeEmpty();
    }
}
