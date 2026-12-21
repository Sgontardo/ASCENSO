using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Conclusion;
using Ascenso.GestionDeBecas.Application.Pausas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using NSubstitute;
using Xunit;

namespace Ascenso.GestionDeBecas.Application.Tests;

public class EvaluarPausaTests
{
    private readonly IConsultaDeDesembolsosPendientes pagos = Substitute.For<IConsultaDeDesembolsosPendientes>();
    private readonly IAccesoAPausas acceso = Substitute.For<IAccesoAPausas>();
    private readonly IUnidadDeTrabajo unidad = Substitute.For<IUnidadDeTrabajo>();
    private readonly EvaluarPausa handler;
    private readonly CasoDePausa caso;
    private readonly Guid actor = Guid.NewGuid();

    public EvaluarPausaTests()
    {
        var consultas = Substitute.For<IConsultasDePausa>();
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.PersonaId.Returns(actor);
        var fecha = new DateOnly(2027,1,1);
        caso = new(new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Privado", fecha, fecha.AddDays(3),
            "becas/ruta.pdf", 30, actor, false, Guid.NewGuid(), DateTimeOffset.UtcNow), Guid.NewGuid(), Guid.NewGuid());
        consultas.Consultar(default, default).ReturnsForAnyArgs(new[] { caso });
        acceso.VerificarVisibilidadAsync(actor, caso.Programa, caso.Persona, default).Returns(Result.Exito());
        acceso.Conflicto(actor, caso.Persona, default).Returns(Result.Exito(false));
        handler = new(consultas, acceso, usuario, Substitute.For<IBecaRepository>(), unidad,
            Substitute.For<IReloj>(), TimeZoneInfo.Utc, pagos, Substitute.For<ILectorDeJustificante>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task D14_conserva_la_diferencia_entre_ausencia_e_indisponibilidad(bool? hay)
    {
        var p = caso.Solicitud;
        pagos.HayProgramados(p.BecaId, p.PeriodoAcademicoId, default).Returns(hay);
        var fila = Assert.Single((await handler.Handle(new ObtenerPausasPorEvaluar(), default)).Valor);
        Assert.Equal(4, fila.DuracionEnDias);
        Assert.Equal(30, fila.DuracionMaximaAplicadaEnDias);
        Assert.Equal(hay, fila.HayProgramados);
        Assert.Equal(hay.HasValue, fila.DetalleFinancieroDisponible);
        Assert.DoesNotContain(p.Justificante, fila.Justificante);
    }

    [Fact]
    public async Task Timeout_financiero_conserva_la_bandeja()
    {
        pagos.HayProgramados(default, default, default).ReturnsForAnyArgs(Task.FromException<bool?>(new TimeoutException()));
        var fila = Assert.Single((await handler.Handle(new ObtenerPausasPorEvaluar(), default)).Valor);
        Assert.Null(fila.HayProgramados);
        Assert.False(fila.DetalleFinancieroDisponible);
    }

    [Fact]
    public async Task Fuera_de_programa_no_lee_pagos_ni_inicia_decision()
    {
        acceso.VerificarVisibilidadAsync(actor, caso.Programa, caso.Persona, default).Returns(Result.Fallo(Error.AccesoDenegado));
        acceso.VerificarAsync(actor, caso.Programa, caso.Persona, default).Returns(Result.Fallo(Error.AccesoDenegado));
        Assert.Empty((await handler.Handle(new ObtenerPausasPorEvaluar(), default)).Valor);
        var id = caso.Solicitud.Id;
        Assert.Equal(Error.AccesoDenegado, (await handler.Handle(new AprobarPausa(id), default)).Error);
        Assert.Equal(Error.AccesoDenegado, (await handler.Handle(new RechazarPausa(id, "No"), default)).Error);
        Assert.Equal(Error.AccesoDenegado, (await handler.Handle(new ObtenerJustificante(id), default)).Error);
        await pagos.DidNotReceiveWithAnyArgs().HayProgramados(default, default, default);
        await unidad.DidNotReceiveWithAnyArgs().IniciarTransaccionAsync(default);
    }

    [Fact]
    public async Task Fallo_de_conflictos_no_expone_datos()
    {
        var error = new Error("Transitorio.Autorizacion", "No disponible");
        acceso.Conflicto(actor, caso.Persona, default).Returns(Result.Fallo<bool>(error));
        Assert.Equal(error, (await handler.Handle(new ObtenerPausasPorEvaluar(), default)).Error);
    }
}
