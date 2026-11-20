using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Rubricas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>HU-15 de punta a punta por HTTP: API → MediatR → dominio → PostgreSQL.</summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class RubricaApiTests : IDisposable
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;

    public RubricaApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
    }

    public void Dispose() => _api.Dispose();

    private string Rubrica(CicloId ciclo) => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{ciclo.Valor}/rubrica";

    private static object Definicion(decimal umbral, decimal? minimo, params (string Nombre, decimal Peso)[] criterios) => new
    {
        criterios = criterios.Select(c => new
        {
            nombre = c.Nombre, descripcion = $"Cómo puntuar {c.Nombre}", peso = c.Peso, minimo = 0m, maximo = 10m
        }),
        umbralDeDiscrepancia = umbral,
        puntajeMinimoDeAprobacion = minimo
    };

    private static object Valida() =>
        Definicion(20m, 60m, ("Mérito académico", 40m), ("Necesidad socioeconómica", 40m), ("Ensayo", 20m));

    [Fact]
    public async Task CA_15_1_GuardarUnaRubricaValida_LaDejaVigente_YElGetLaDevuelve()
    {
        var cliente = _api.ComoCoordinador(_programa);

        var antes = await cliente.GetFromJsonAsync<RubricaDto>(Rubrica(_ciclo));
        var respuesta = await cliente.PutAsJsonAsync(Rubrica(_ciclo), Valida());

        antes!.Estado.Should().Be("Borrador");
        antes.Criterios.Should().BeEmpty();
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadFromJsonAsync<RubricaDto>())!.Estado.Should().Be("Vigente");

        var rubrica = await cliente.GetFromJsonAsync<RubricaDto>(Rubrica(_ciclo));
        rubrica!.Estado.Should().Be("Vigente");
        rubrica.Criterios.Select(c => (c.Nombre, c.Peso)).Should().Equal(
            ("Mérito académico", 40m), ("Necesidad socioeconómica", 40m), ("Ensayo", 20m));
        rubrica.UmbralDeDiscrepancia.Should().Be(20m);
        rubrica.PuntajeMinimoDeAprobacion.Should().Be(60m);
    }

    [Fact]
    public async Task CA_15_2_PesosQueSuman95_Responde422_ConLaSumaActual()
    {
        var cliente = _api.ComoCoordinador(_programa);

        var respuesta = await cliente.PutAsJsonAsync(Rubrica(_ciclo),
            Definicion(20m, null, ("Mérito académico", 40m), ("Necesidad socioeconómica", 40m), ("Ensayo", 15m)));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        problema!.Title.Should().Be(RubricaErrors.CodigoPesosNoSumanCien);
        problema.Detail.Should().Be("La suma de los pesos debe ser exactamente 100%. Suma actual: 95%");
        (await cliente.GetFromJsonAsync<RubricaDto>(Rubrica(_ciclo)))!.Estado.Should().Be("Borrador");
    }

    [Fact]
    public async Task SinUmbral_Responde400()
    {
        var respuesta = await _api.ComoCoordinador(_programa).PutAsJsonAsync(Rubrica(_ciclo),
            new { criterios = Array.Empty<object>() });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CA_15_6_UnAdministradorFinanciero_Recibe403_YLaRubricaNoCambia()
    {
        await _api.ComoCoordinador(_programa).PutAsJsonAsync(Rubrica(_ciclo), Valida());
        var administrador = _api.ConToken(
            ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "AdministradorFinanciero" }, new[] { _programa }));

        var put = await administrador.PutAsJsonAsync(Rubrica(_ciclo), Definicion(10m, null, ("Ensayo", 100m)));
        var get = await administrador.GetAsync(Rubrica(_ciclo));

        put.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        get.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var rubrica = await _api.ComoCoordinador(_programa).GetFromJsonAsync<RubricaDto>(Rubrica(_ciclo));
        rubrica!.Criterios.Should().HaveCount(3);
        rubrica.UmbralDeDiscrepancia.Should().Be(20m);
    }

    [Fact]
    public async Task UnCoordinadorDeOtroPrograma_Recibe403()
    {
        var respuesta = await _api.ComoCoordinador(ProgramaId.Nuevo()).PutAsJsonAsync(Rubrica(_ciclo), Valida());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UnCoordinadorSinVerificacionEnDosPasos_Recibe403()
    {
        var cliente = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), new[] { "Coordinador" }, new[] { _programa }, conSegundoFactor: false));

        (await cliente.PutAsJsonAsync(Rubrica(_ciclo), Valida())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RD_46_UnCicloDeOtroPrograma_Responde404()
    {
        var ajeno = _bd.Ciclo(ProgramaId.Nuevo(), Apertura);
        var cliente = _api.ComoCoordinador(_programa);

        var put = await cliente.PutAsJsonAsync(Rubrica(ajeno), Valida());
        var get = await cliente.GetAsync(Rubrica(ajeno));
        var inexistente = await cliente.GetAsync(Rubrica(CicloId.Nuevo()));

        put.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await put.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be(CicloErrors.NoEncontrado.Codigo);
        get.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RD_45_LaRubricaDelCicloAnterior_SeOfreceParaCopiar_SinCambiarNada()
    {
        var cliente = _api.ComoCoordinador(_programa);
        var anterior = _bd.Ciclo(_programa, Apertura.AddYears(-1));
        await cliente.PutAsJsonAsync(Rubrica(anterior), Valida());

        var actual = await cliente.GetFromJsonAsync<RubricaDto>(Rubrica(_ciclo));
        var copia = await cliente.GetAsync($"{Rubrica(_ciclo)}/ciclo-anterior");
        var sinAnterior = await cliente.GetAsync($"{Rubrica(anterior)}/ciclo-anterior");

        actual!.HayRubricaAnterior.Should().BeTrue();
        copia.StatusCode.Should().Be(HttpStatusCode.OK);
        var propuesta = await copia.Content.ReadFromJsonAsync<RubricaAnteriorDto>();
        propuesta!.CicloId.Should().Be(anterior.Valor);
        propuesta.Criterios.Select(c => c.Nombre).Should().Equal("Mérito académico", "Necesidad socioeconómica", "Ensayo");
        propuesta.PuntajeMinimoDeAprobacion.Should().Be(60m);
        sinAnterior.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await cliente.GetFromJsonAsync<RubricaDto>(Rubrica(_ciclo)))!.Estado.Should().Be("Borrador");
    }

    [Fact]
    public async Task RD_45_GuardarYModificarLaCopia_NoAlteraLaRubricaDelCicloAnterior()
    {
        var cliente = _api.ComoCoordinador(_programa);
        var anterior = _bd.Ciclo(_programa, Apertura.AddYears(-1));
        await cliente.PutAsJsonAsync(Rubrica(anterior), Valida());
        var original = await cliente.GetFromJsonAsync<RubricaDto>(Rubrica(anterior));

        var copia = await cliente.GetFromJsonAsync<RubricaAnteriorDto>($"{Rubrica(_ciclo)}/ciclo-anterior");
        var guardada = await cliente.PutAsJsonAsync(Rubrica(_ciclo), new
        {
            criterios = copia!.Criterios.Select(c => new { c.Nombre, c.Descripcion, c.Peso, c.Minimo, c.Maximo }),
            copia.UmbralDeDiscrepancia,
            copia.PuntajeMinimoDeAprobacion
        });
        var modificada = await cliente.PutAsJsonAsync(Rubrica(_ciclo),
            Definicion(15m, null, ("Mérito académico", 70m), ("Ensayo", 30m)));

        guardada.StatusCode.Should().Be(HttpStatusCode.OK);
        modificada.StatusCode.Should().Be(HttpStatusCode.OK);
        var despues = await cliente.GetFromJsonAsync<RubricaDto>(Rubrica(anterior));
        despues.Should().BeEquivalentTo(original);
        (await cliente.GetFromJsonAsync<RubricaDto>(Rubrica(_ciclo)))!.Criterios.Should().HaveCount(2);
    }
}
