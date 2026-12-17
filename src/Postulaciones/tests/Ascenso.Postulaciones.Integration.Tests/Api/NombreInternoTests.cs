using Ascenso.Postulaciones.Api.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

public sealed class NombreInternoTests
{
    [Fact]
    public void ElNombreDeUnaPersonaSeExponeSoloConLaPoliticaDeServicioInterno()
    {
        var accion = typeof(PostulantesController).GetMethod("NombreInterno");
        Assert.NotNull(accion);
        var politica = Assert.Single(accion.GetCustomAttributes(typeof(AuthorizeAttribute), false));
        Assert.Equal("ServicioInterno", ((AuthorizeAttribute)politica).Policy);
    }
}
