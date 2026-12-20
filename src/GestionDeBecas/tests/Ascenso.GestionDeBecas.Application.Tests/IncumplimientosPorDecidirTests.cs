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

public class IncumplimientosPorDecidirTests
{
    [Fact]
    public async Task Filtra_conflictos_una_vez_por_persona()
    {
        var id = Guid.NewGuid();
        var p = new ConsecuenciaPropuesta(id, id, "Evaluacion", id, C.Suspension, "Pendiente");
        var fila = new ReferenciaPropuesta(p, id, id, id, id, id, "Activa", 2);
        var q = Substitute.For<IIncumplimientos>();
        q.Pendientes(default).Returns(new[] { fila, fila with { Propuesta = p with { Id = Guid.NewGuid() } } });
        var acceso = Substitute.For<IAccesoConsecuencias>();
        acceso.VerificarVisibilidadAsync(id, id, id, default).Returns(Result.Exito());
        acceso.Conflicto(id, id, default).Returns(Result.Exito(true));
        var h = new IncumplimientosHandler(q, acceso, Substitute.For<IConfiguracionDelPrograma>());
        Assert.Empty((await h.Handle(new(id), default)).Valor);
        await acceso.Received(1).Conflicto(id, id, default);
    }
}
