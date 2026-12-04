using Ascenso.Programas.Integration.Tests.Apoyo;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Programas.Configurar;
using Ascenso.Programas.Application.Programas.Registrar;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Infrastructure.Adapters;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// HU-27 tarea 5.4: endpoints de configuración de extremo a extremo (CA-27.1 a CA-27.6, FA-1, FA-6, RN-12).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiConfiguracionDelProgramaTests : IClassFixture<ApiDePrueba>, IAsyncLifetime
{
    private readonly ApiDePrueba _api;
    // HU-30: universidad aliada real, registrada por la API antes de cada prueba (ya no hay catálogo simulado).
    private Guid Catolica;
    private Guid Informatica;
    private Guid Derecho;

    public async Task InitializeAsync()
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        Catolica = universidad.Id;
        Informatica = universidad.Carreras["Ingeniería Informática"];
        Derecho = universidad.Carreras["Derecho"];
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public ApiConfiguracionDelProgramaTests(ApiDePrueba api) => _api = api;

    private async Task<(Guid ProgramaId, Guid CoordinadorId)> RegistrarProgramaAsync(bool exigeCompromiso = true)
    {
        var coordinador = Guid.NewGuid();
        var respuesta = await _api.Cliente("Direccion").PostAsJsonAsync("/api/programas", new
        {
            Nombre = "Beca Configurable " + Guid.NewGuid().ToString()[..8],
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 10,
            DuracionPeriodos = 4,
            PermiteAcumulacion = false,
            ExigeCompromiso = exigeCompromiso,
            CoordinadorId = coordinador,
            Aportes = new[] { new { DonanteId = await _api.RegistrarDonanteAsync(), Monto = 50_000m } }
        });
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var programa = await respuesta.Content.ReadFromJsonAsync<ProgramaRegistradoDto>();
        return (programa!.Id, coordinador);
    }

    /// <summary>CA-27.1: una universidad con dos carreras, promedio 15/20 con suspensión, renovación y plazos.</summary>
    private object ConfiguracionCompleta(Guid? carreraExtra = null) => new
    {
        Universidades = new[] { new { UniversidadId = Catolica, CarreraIds = carreraExtra is null ? new[] { Informatica, Derecho } : new[] { Informatica, carreraExtra.Value } } },
        Condiciones = new[] { new { Nombre = "Promedio mínimo", TipoDeDato = 1, Minimo = 15m, Obligatoria = true, Consecuencia = 2, EsPromedioMinimo = true } },
        Renovacion = new { PromedioMinimo = 14m, VentanaDeSolicitudEnDias = 30, ExcepcionAConclusionAutomatica = false },
        Plazos = new { DiasParaResponderOferta = 10, DiasParaEntregarCompromiso = 15, DuracionMaximaDePausaEnDias = 180, DiasParaReporteAcademico = 20, DiasDeAntelacionDeRecordatorios = 5 },
        TextoDelCompromiso = "Obligaciones del becario."
    };

    [Fact]
    public async Task CA271_GuardarYEnviar_ProgramaQuedaPendienteDeAprobacion()
    {
        var (id, coordinador) = await RegistrarProgramaAsync();
        var cliente = _api.Cliente("Coordinador", usuarioId: coordinador);

        (await cliente.PutAsJsonAsync($"/api/programas/{id}/configuracion", ConfiguracionCompleta())).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
        (await cliente.PostAsync($"/api/programas/{id}/configuracion/enviar", null)).StatusCode
            .Should().Be(HttpStatusCode.NoContent);

        var configuracion = await cliente.GetFromJsonAsync<ConfiguracionDelProgramaDto>($"/api/programas/{id}/configuracion");
        configuracion!.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
        configuracion.Universidades.Should().ContainSingle().Which.CarreraIds.Should().BeEquivalentTo([Informatica, Derecho]);
        configuracion.Faltantes.Should().BeEmpty();
    }

    [Fact]
    public async Task FA1_GuardarIncompleta_Retorna204YSigueEnConfiguracionConFaltantes()
    {
        var (id, coordinador) = await RegistrarProgramaAsync();
        var cliente = _api.Cliente("Coordinador", usuarioId: coordinador);

        var respuesta = await cliente.PutAsJsonAsync($"/api/programas/{id}/configuracion", new
        {
            Universidades = new[] { new { UniversidadId = Catolica, CarreraIds = Array.Empty<Guid>() } },
            Condiciones = Array.Empty<object>()
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var configuracion = await cliente.GetFromJsonAsync<ConfiguracionDelProgramaDto>($"/api/programas/{id}/configuracion");
        configuracion!.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        configuracion.Faltantes.Should().NotBeEmpty();
    }

    [Fact]
    public async Task EnvioIncompleto_Retorna422ConTodosLosFaltantes()
    {
        var (id, coordinador) = await RegistrarProgramaAsync();
        var cliente = _api.Cliente("Coordinador", usuarioId: coordinador);
        await cliente.PutAsJsonAsync($"/api/programas/{id}/configuracion", new
        {
            Universidades = new[] { new { UniversidadId = Catolica, CarreraIds = Array.Empty<Guid>() } },
            Condiciones = new[] { new { Nombre = "Reporte firmado", TipoDeDato = 3, Obligatoria = true, EsPromedioMinimo = false } }
        });

        var respuesta = await cliente.PostAsync($"/api/programas/{id}/configuracion/enviar", null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("title").GetString().Should().Be(ConfiguracionErrors.CodigoIncompleta);
        var codigos = json.RootElement.GetProperty("faltantes").EnumerateArray()
            .Select(f => f.GetProperty("codigo").GetString()).ToList();
        codigos.Should().Contain([
            ConfiguracionErrors.CodigoUniversidadSinCarreras,
            ConfiguracionErrors.CodigoCondicionBaseRequerida,
            ConfiguracionErrors.CodigoCondicionSinConsecuencia,
            ConfiguracionErrors.CodigoRenovacionIncompleta,
            ConfiguracionErrors.CodigoPlazoInvalido]);
    }

    [Fact]
    public async Task CA273_CarreraFueraDelConvenio_Retorna422()
    {
        var (id, coordinador) = await RegistrarProgramaAsync();
        var cliente = _api.Cliente("Coordinador", usuarioId: coordinador);

        var respuesta = await cliente.PutAsJsonAsync($"/api/programas/{id}/configuracion",
            ConfiguracionCompleta(carreraExtra: Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain(ConfiguracionErrors.CodigoCarreraFueraDelConvenio);
    }

    [Fact]
    public async Task LimitesInconsistentes_Retorna400()
    {
        var (id, coordinador) = await RegistrarProgramaAsync();

        var respuesta = await _api.Cliente("Coordinador", usuarioId: coordinador).PutAsJsonAsync($"/api/programas/{id}/configuracion", new
        {
            Universidades = Array.Empty<object>(),
            Condiciones = new[] { new { Nombre = "Créditos", TipoDeDato = 1, Minimo = 18m, Maximo = 15m, Obligatoria = true, EsPromedioMinimo = false } }
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CA272_UniversidadesElegibles_SoloLasDeConvenioVigente()
    {
        var (id, coordinador) = await RegistrarProgramaAsync();

        var respuesta = await _api.Cliente("Coordinador", usuarioId: coordinador)
            .GetAsync($"/api/programas/{id}/universidades-elegibles");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain(Catolica.ToString());
    }

    [Fact]
    public async Task CA276_CoordinadorNoResponsable_Retorna403()
    {
        var (id, _) = await RegistrarProgramaAsync();

        var respuesta = await _api.Cliente("Coordinador", usuarioId: Guid.NewGuid())
            .PutAsJsonAsync($"/api/programas/{id}/configuracion", ConfiguracionCompleta());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DireccionNoConfigura_Retorna403()
    {
        var (id, _) = await RegistrarProgramaAsync();

        var respuesta = await _api.Cliente("Direccion").PutAsJsonAsync($"/api/programas/{id}/configuracion", ConfiguracionCompleta());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RN12_CoordinadorResponsableSin2FA_Retorna403()
    {
        var (id, coordinador) = await RegistrarProgramaAsync();

        var respuesta = await _api.Cliente("Coordinador", con2FA: false, usuarioId: coordinador)
            .PostAsync($"/api/programas/{id}/configuracion/enviar", null);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FA6_ProgramaPendienteDeAprobacion_Retorna409()
    {
        var (id, coordinador) = await RegistrarProgramaAsync();
        var cliente = _api.Cliente("Coordinador", usuarioId: coordinador);
        await cliente.PutAsJsonAsync($"/api/programas/{id}/configuracion", ConfiguracionCompleta());
        await cliente.PostAsync($"/api/programas/{id}/configuracion/enviar", null);

        var respuesta = await cliente.PutAsJsonAsync($"/api/programas/{id}/configuracion", ConfiguracionCompleta());

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ProgramaInexistente_Retorna404()
    {
        var respuesta = await _api.Cliente("Coordinador", usuarioId: Guid.NewGuid())
            .GetAsync($"/api/programas/{Guid.NewGuid()}/configuracion");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task OpenApi_DocumentaLosEndpointsDeConfiguracion()
    {
        var swagger = await _api.CreateClient().GetStringAsync("/swagger/v1/swagger.json");

        swagger.Should().Contain("/api/programas/{id}/configuracion")
            .And.Contain("/api/programas/{id}/configuracion/enviar")
            .And.Contain("/api/programas/{id}/universidades-elegibles");
    }
}
