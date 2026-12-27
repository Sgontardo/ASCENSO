using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using NSubstitute;
using Xunit;

namespace Ascenso.GestionDeBecas.Application.Tests;

public sealed class RevocarBecaTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("Motivo", false)]
    [InlineData("Motivo", true)]
    public async Task SolicitarOtpDeRevocacion_SinMotivoOPermiso_RechazaAntesDeEmitir(string motivo, bool autorizado)
    {
        var actor = Guid.NewGuid();
        var decision = ContextoDeDecision.Crear(actor, "Coordinador", DateTimeOffset.UtcNow, "Revisión").Valor;
        var b = Beca.Otorgar(new(BecaId.Nuevo(), OfertaId.Nuevo(), BecarioId.Nuevo(), PersonaId.Nuevo(),
            ProgramaId.Nuevo(), UniversidadId.Nuevo(), PeriodoAcademico.Crear("2026-1").Valor, Guid.NewGuid(),
            Dinero.Crear(600, "USD").Valor, 2, false), decision).Valor;
        var repo = Substitute.For<IBecaRepository>();
        repo.ObtenerPorIdAsync(b.Id, default).Returns(b);
        var permiso = Substitute.For<IAutorizacionDeRevocacion>();
        permiso.VerificarAsync(actor, b.ProgramaId.Valor, b.PersonaId.Valor, default)
            .Returns(autorizado ? Result.Exito() : (Result)Error.AccesoDenegado);
        var otp = Substitute.For<IServicioOtp>();
        otp.EmitirAsync(actor, Operacion.RevocarBeca, Arg.Any<string>(), default)
            .Returns(Result.Exito(new EmisionDeOtp(DateTimeOffset.UtcNow.AddMinutes(5))));
        var handler = new SolicitarOtpDeRevocacionHandler(repo, permiso, otp);
        var r = await handler.Handle(new(b.Id.Valor, actor, "Otra", motivo), default);
        var valido = autorizado && motivo.Length > 0;
        Assert.Equal(valido, r.EsExito);
        await otp.ReceivedWithAnyArgs(valido ? 1 : 0).EmitirAsync(default, "", "", default);
    }
}
