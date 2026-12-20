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

public class SolicitarOtpDeConsecuenciaTests
{
    [Fact]
    public void Huella_vincula_intencion()
    {
        var id = Guid.NewGuid();
        var d = new DatosConsecuencia(id, id, "Motivo");
        var huella = d.Huella(id, id, id, 3);
        Assert.NotEqual(huella, (d with { Id = Guid.NewGuid() }).Huella(id, id, id, 3));
        Assert.NotEqual(huella, (d with { Nueva = C.Revocacion }).Huella(id, id, id, 3));
        Assert.NotEqual(huella, (d with { Justificacion = "Otra" }).Huella(id, id, id, 3));
        Assert.NotEqual(huella, d.Huella(id, id, id, 4));
        Assert.Equal(huella, (d with { Codigo = "123456" }).Huella(id, id, id, 3));
    }
}
