using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Comites.Consultas;
using Ascenso.Evaluacion.Application.Evaluaciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>HU-14 de punta a punta por HTTP: API → MediatR → dominio → PostgreSQL.</summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class ComiteApiTests : IDisposable
{
    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();

    public ComiteApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}";

    private Task<HttpResponseMessage> Agregar(HttpClient cliente, params MiembroCandidato[] candidatos) =>
        cliente.PostAsJsonAsync($"{Base}/comite/miembros", new { usuarioIds = candidatos.Select(c => c.UsuarioId.Valor) });

    [Fact]
    public async Task CA_14_1_AgregarUnInternoYUnExterno_QuedanDosActivos_SinAdvertencia()
    {
        var cliente = _api.ComoCoordinador(_programa);
        var ana = _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        var luis = _bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);

        var respuesta = await Agregar(cliente, ana, luis);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaDelComite>();
        cuerpo!.Advertencias.Should().BeEmpty();
        cuerpo.Comite.Miembros.Should().HaveCount(2).And.OnlyContain(m => m.Activo);

        var comite = await cliente.GetFromJsonAsync<ComiteDto>($"{Base}/comite");
        comite!.Miembros.Select(m => (m.Nombre, m.Tipo)).Should()
            .BeEquivalentTo(new[] { ("Ana Pérez", "Interno"), ("Luis Gómez", "Externo") });
        comite.CumpleMinimoDeMiembros.Should().BeTrue();
    }

    [Fact]
    public async Task CA_14_2_UnSoloMiembroActivo_DevuelveLaAdvertencia_YGuarda()
    {
        var cliente = _api.ComoCoordinador(_programa);

        var respuesta = await Agregar(cliente, _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaDelComite>();
        cuerpo!.Advertencias.Should().ContainSingle()
            .Which.Should().Be("El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones");
        (await cliente.GetFromJsonAsync<ComiteDto>($"{Base}/comite"))!.Miembros.Should().ContainSingle();
    }

    [Fact]
    public async Task CA_14_3_DesignarOtraJefatura_SoloElNuevoQuedaComoJefatura()
    {
        var cliente = _api.ComoCoordinador(_programa);
        var ana = _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        var luis = _bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        await Agregar(cliente, ana, luis);
        await cliente.PutAsJsonAsync($"{Base}/comite/jefatura", new { usuarioId = ana.UsuarioId.Valor });

        var respuesta = await cliente.PutAsJsonAsync($"{Base}/comite/jefatura", new { usuarioId = luis.UsuarioId.Valor });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var comite = await cliente.GetFromJsonAsync<ComiteDto>($"{Base}/comite");
        comite!.Miembros.Should().ContainSingle(m => m.EsJefatura).Which.Nombre.Should().Be("Luis Gómez");
    }

    [Fact]
    public async Task CA_14_5_CoordinadorDeOtroPrograma_Recibe403_YElComiteNoCambia()
    {
        var ajeno = _api.ComoCoordinador(ProgramaId.Nuevo());

        var respuesta = await Agregar(ajeno, _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var comite = await _api.ComoCoordinador(_programa).GetFromJsonAsync<ComiteDto>($"{Base}/comite");
        comite!.Miembros.Should().BeEmpty();
    }

    [Fact]
    public async Task FA_2_PersonaSinRol_Recibe422_ConElMensajeDeDarseDeAlta()
    {
        var sinRol = new MiembroCandidato(UsuarioId.Nuevo(), "Sin Rol", TipoDeMiembro.Interno); // no está en el directorio

        var respuesta = await Agregar(_api.ComoCoordinador(_programa), sinRol);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        problema!.Title.Should().Be(ComiteErrors.UsuarioSinRolDeEvaluador.Codigo);
        problema.Detail.Should().Contain("darse de alta primero");
    }

    [Fact]
    public async Task SolicitudSinMiembros_Recibe400()
    {
        var respuesta = await _api.ComoCoordinador(_programa)
            .PostAsJsonAsync($"{Base}/comite/miembros", new { usuarioIds = Array.Empty<Guid>() });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FA_3_DesactivarMiembro_LoDejaInactivo_YAdvierteElMinimo()
    {
        var cliente = _api.ComoCoordinador(_programa);
        var ana = _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        await Agregar(cliente, ana, _bd.Candidato("Luis Gómez", TipoDeMiembro.Externo));

        var respuesta = await cliente.PostAsync($"{Base}/comite/miembros/{ana.UsuarioId.Valor}/desactivacion", null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<RespuestaDelComite>();
        cuerpo!.Comite.Miembros.Single(m => m.UsuarioId == ana.UsuarioId.Valor).Activo.Should().BeFalse();
        cuerpo.Advertencias.Should().ContainSingle();
    }

    [Fact]
    public async Task DesactivarAQuienNoEsMiembro_Recibe404()
    {
        var cliente = _api.ComoCoordinador(_programa);
        await Agregar(cliente, _bd.Candidato("Ana Pérez", TipoDeMiembro.Interno));

        var respuesta = await cliente.PostAsync($"{Base}/comite/miembros/{Guid.NewGuid()}/desactivacion", null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task BuscarCandidatos_YBandejaDeReasignacion_Responden200()
    {
        var cliente = _api.ComoCoordinador(_programa);

        var candidatos = await cliente.GetFromJsonAsync<CandidatosAlComiteDto>($"{Base}/comite/candidatos?texto=zzz");
        var bandeja = await cliente.GetFromJsonAsync<List<EvaluacionPorReasignarDto>>($"{Base}/evaluaciones/requieren-reasignacion");

        candidatos!.Mensaje.Should().Contain("darse de alta primero");
        bandeja.Should().BeEmpty();
    }
}
