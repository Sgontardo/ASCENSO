using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using NSubstitute;
using Xunit;

public class DecidirConsecuenciaTests
{
    [Theory]
    [InlineData(" ", false)]
    [InlineData("Motivo", true)]
    [InlineData("Motivo", false)]
    public async Task Verifica_acceso_antes_del_codigo(string motivo, bool conflicto)
    {
        var id = Guid.NewGuid();
        var p = new ConsecuenciaPropuesta(id, id, "Evaluacion", id, C.Revocacion, "Pendiente");
        var repo = Substitute.For<IConsecuencias>();
        repo.Buscar(id, default).Returns(new ReferenciaPropuesta(p, id, id, id, id, id, "Activa", 2));
        var acceso = Substitute.For<IAccesoConsecuencias>();
        acceso.VerificarAsync(id, id, id, default).Returns(Result.Exito());
        acceso.Conflicto(id, id, default).Returns(Result.Exito(conflicto));
        var permiso = Substitute.For<IAutorizacionDeRevocacion>();
        permiso.VerificarAsync(id, id, id, default).Returns(Result.Exito());
        var otp = Substitute.For<IServicioOtp>();
        otp.ValidarAsync(id, Operacion.RevocarBeca, Arg.Any<string>(), "123456", default)
            .Returns(Result.Fallo<ComprobanteOtp>(OtpErrors.Vencido()));
        var h = new DecidirConsecuenciaHandler(repo, acceso, Substitute.For<IConflictoDeInteresPort>(), permiso,
            Substitute.For<IConfiguracionDelPrograma>(), otp, Substitute.For<ISender>(), Substitute.For<ILimiteDeValidacionesOtp>());
        var r = await h.Handle(new ConfirmarConsecuencia(new(id, id, motivo, Codigo: "123456")), default);
        Assert.True(r.EsFallo);
        await otp.ReceivedWithAnyArgs(conflicto || motivo.Trim() == "" ? 0 : 1).ValidarAsync(default, "", "", "", default);
    }

    [Fact]
    public async Task Motivo_y_accion_en_blanco_usan_los_valores_precargados()
    {
        var id = Guid.NewGuid();
        var p = new ConsecuenciaPropuesta(id, id, "Evaluacion", id, C.Suspension, "Pendiente");
        var fila = new ReferenciaPropuesta(p, id, id, id, id, id, "Activa", 2);
        var repo = Substitute.For<IConsecuencias>();
        repo.Buscar(id, default).Returns(fila);
        var acceso = Substitute.For<IAccesoConsecuencias>();
        acceso.VerificarAsync(id, id, id, default).Returns(Result.Exito());
        acceso.Conflicto(id, id, default).Returns(Result.Exito(false));
        var suspension = Substitute.For<IConflictoDeInteresPort>();
        suspension.VerificarAsync(id, id, id, default).Returns(Result.Exito());
        var sender = Substitute.For<ISender>();
        AplicarConsecuencia? enviado = null;
        sender.Send(Arg.Do<AplicarConsecuencia>(c => enviado = c), default)
            .Returns(Result.Exito(new DecisionRegistrada("Confirmada", true)));
        var h = new DecidirConsecuenciaHandler(repo, acceso, suspension, Substitute.For<IAutorizacionDeRevocacion>(),
            Substitute.For<IConfiguracionDelPrograma>(), Substitute.For<IServicioOtp>(), sender, Substitute.For<ILimiteDeValidacionesOtp>());
        var r = await h.Handle(new ConfirmarConsecuencia(new(id, id, "Justificacion valida", Motivo: "   ", AccionEsperada: "")), default);
        Assert.True(r.EsExito);
        Assert.NotNull(enviado);
        Assert.Equal(fila.Motivo, enviado!.Datos.Motivo);
        Assert.Equal(fila.Accion, enviado.Datos.AccionEsperada);
    }
}
