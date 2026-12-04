using Ascenso.Programas.Integration.Tests.Apoyo;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Programas.Configurar;
using Ascenso.Programas.Application.Programas.Registrar;
using Ascenso.Programas.Application.Programas.Revisar;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// HU-28 tarea 5.1: aprobación y devolución de extremo a extremo (CA-28.1 a CA-28.5, FA-1 a FA-3, RN-12).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiAprobacionDeProgramasTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiAprobacionDeProgramasTests(ApiDePrueba api) => _api = api;

    private HttpClient Direccion(bool con2FA = true) => _api.Cliente("Direccion", con2FA);

    /// <summary>Dirección registra; el Coordinador configura completo y envía → Pendiente de aprobación.</summary>
    private async Task<(Guid ProgramaId, Guid CoordinadorId)> ProgramaPendienteAsync()
    {
        var coordinador = Guid.NewGuid();
        var registro = await Direccion().PostAsJsonAsync("/api/programas", new
        {
            Nombre = "Beca Para Revisar " + Guid.NewGuid().ToString()[..8],
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 10,
            DuracionPeriodos = 4,
            PermiteAcumulacion = false,
            ExigeCompromiso = false,
            CoordinadorId = coordinador,
            Aportes = new[] { new { DonanteId = await _api.RegistrarDonanteAsync(), Monto = 50_000m } }
        });
        registro.StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await registro.Content.ReadFromJsonAsync<ProgramaRegistradoDto>())!.Id;

        var universidad = await _api.RegistrarUniversidadAsync();
        var coord = _api.Cliente("Coordinador", usuarioId: coordinador);
        (await coord.PutAsJsonAsync($"/api/programas/{id}/configuracion", new
        {
            Universidades = new[]
            {
                new
                {
                    UniversidadId = universidad.Id,
                    CarreraIds = new[] { universidad.Carreras["Ingeniería Informática"] }
                }
            },
            Condiciones = new[] { new { Nombre = "Promedio mínimo", TipoDeDato = 1, Minimo = 15m, Obligatoria = true, Consecuencia = 2, EsPromedioMinimo = true } },
            Renovacion = new { PromedioMinimo = 14m, VentanaDeSolicitudEnDias = 30, ExcepcionAConclusionAutomatica = false },
            Plazos = new { DiasParaResponderOferta = 10, DuracionMaximaDePausaEnDias = 180, DiasParaReporteAcademico = 20, DiasDeAntelacionDeRecordatorios = 5 }
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await coord.PostAsync($"/api/programas/{id}/configuracion/enviar", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        return (id, coordinador);
    }

    private async Task<ResumenDeRevisionDto> ResumenAsync(Guid id)
        => (await Direccion().GetFromJsonAsync<ResumenDeRevisionDto>($"/api/programas/{id}/resumen-de-revision"))!;

    private Task<HttpResponseMessage> AprobarAsync(Guid id, int version, HttpClient? cliente = null)
        => (cliente ?? Direccion()).PostAsJsonAsync($"/api/programas/{id}/aprobacion", new { VersionRevisada = version, Comentario = "Todo en orden" });

    private Task<HttpResponseMessage> DevolverAsync(Guid id, int version, string? observaciones, HttpClient? cliente = null)
        => (cliente ?? Direccion()).PostAsJsonAsync($"/api/programas/{id}/devolucion", new { VersionRevisada = version, Observaciones = observaciones });

    private async Task<bool> PuedePublicarAsync(Guid id, HttpClient cliente)
        => (await cliente.GetFromJsonAsync<PuedePublicarCiclosDto>($"/api/programas/{id}/puede-publicar-ciclos"))!.PuedePublicarCiclos;

    // ── CA-28.1 y CA-28.4 ─────────────────────────────────────────────────────

    [Fact]
    public async Task CA281_ResumenYAprobar_ProgramaVigenteYYaPuedePublicarCiclos()
    {
        var (id, coordinador) = await ProgramaPendienteAsync();
        var coord = _api.Cliente("Coordinador", usuarioId: coordinador);
        (await PuedePublicarAsync(id, coord)).Should().BeFalse();                       // CA-28.4: pendiente → no

        var resumen = await ResumenAsync(id);
        resumen.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
        resumen.PresupuestoTotal.Should().Be(50_000m);
        resumen.Configuracion.Universidades.Should().ContainSingle();

        (await AprobarAsync(id, resumen.VersionDeRevision)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var despues = await ResumenAsync(id);
        despues.Estado.Should().Be(EstadoPrograma.Vigente);
        despues.Historial.Should().ContainSingle().Which.Tipo.Should().Be(TipoDeDecision.Aprobado);
        (await PuedePublicarAsync(id, coord)).Should().BeTrue();
        (await PuedePublicarAsync(id, Direccion())).Should().BeTrue();
    }

    // ── CA-28.2 / FA-1 y CA-28.3 / FA-2 ──────────────────────────────────────

    [Fact]
    public async Task CA282_Devolver_EnConfiguracionYElCoordinadorVeLasObservaciones()
    {
        var (id, coordinador) = await ProgramaPendienteAsync();

        var r = await DevolverAsync(id, (await ResumenAsync(id)).VersionDeRevision, "Falta la carrera de Derecho");

        r.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var configuracion = await _api.Cliente("Coordinador", usuarioId: coordinador)
            .GetFromJsonAsync<ConfiguracionDelProgramaDto>($"/api/programas/{id}/configuracion");
        configuracion!.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        configuracion.UltimasObservaciones.Should().Be("Falta la carrera de Derecho");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task CA283_DevolverSinObservaciones_400YSiguePendiente(string? observaciones)
    {
        var (id, _) = await ProgramaPendienteAsync();

        var r = await DevolverAsync(id, (await ResumenAsync(id)).VersionDeRevision, observaciones);

        r.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await r.Content.ReadAsStringAsync()).Should().Contain("Revision.ObservacionesRequeridas");
        (await ResumenAsync(id)).Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
    }

    [Fact]
    public async Task CorregirYReenviar_TrasLaDevolucion_SePuedeAprobar()
    {
        var (id, coordinador) = await ProgramaPendienteAsync();
        await DevolverAsync(id, (await ResumenAsync(id)).VersionDeRevision, "Revisar plazos");

        (await _api.Cliente("Coordinador", usuarioId: coordinador).PostAsync($"/api/programas/{id}/configuracion/enviar", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await AprobarAsync(id, (await ResumenAsync(id)).VersionDeRevision)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task AvisosDeRegistroYRevision_QuedanEnElOutboxDelPrograma()
    {
        var (programaId, coordinadorAnterior) = await ProgramaPendienteAsync();
        const string observaciones = "Revisar plazos";
        using var devolucion = await DevolverAsync(programaId, (await ResumenAsync(programaId)).VersionDeRevision, observaciones);
        devolucion.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var coordinadorNuevo = Guid.NewGuid();
        using var direccion = Direccion();
        using var reasignacion = await direccion.PutAsJsonAsync($"/api/programas/{programaId}/coordinador", new
        {
            NuevoCoordinadorId = coordinadorNuevo,
            Justificacion = "Reasignación de la revisión"
        });
        reasignacion.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var nuevo = _api.Cliente("Coordinador", usuarioId: coordinadorNuevo);
        using var reenvio = await nuevo.PostAsync($"/api/programas/{programaId}/configuracion/enviar", null);
        reenvio.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var aprobacion = await AprobarAsync(programaId, (await ResumenAsync(programaId)).VersionDeRevision);
        aprobacion.StatusCode.Should().Be(HttpStatusCode.NoContent);

        await using var scope = _api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        string[] tipos =
        [
            "ProgramaDeBecaRegistrado", "CoordinadorDeProgramaAsignado", "ConfiguracionDeProgramaEnviada",
            "ProgramaDeBecaAprobado", "ProgramaDeBecaDevuelto"
        ];
        var filas = await db.Outbox.AsNoTracking().Where(m => tipos.Contains(m.Tipo)).ToListAsync();
        var mensajes = filas.Select(m => (m.Tipo, Contenido: JsonSerializer.Deserialize<JsonElement>(m.Contenido)))
            .Where(m => m.Contenido.GetProperty("programaId").GetGuid() == programaId)
            .ToLookup(m => m.Tipo, m => m.Contenido);

        mensajes["ProgramaDeBecaRegistrado"].Single().GetProperty("coordinadorId").GetGuid().Should().Be(coordinadorAnterior);
        var cambio = mensajes["CoordinadorDeProgramaAsignado"].Single();
        cambio.GetProperty("coordinadorAnteriorId").GetGuid().Should().Be(coordinadorAnterior);
        cambio.GetProperty("coordinadorNuevoId").GetGuid().Should().Be(coordinadorNuevo);
        mensajes["ConfiguracionDeProgramaEnviada"].Select(m => m.GetProperty("actorId").GetGuid())
            .Should().BeEquivalentTo(new[] { coordinadorAnterior, coordinadorNuevo });
        mensajes["ProgramaDeBecaDevuelto"].Single().GetProperty("observaciones").GetString().Should().Be(observaciones);
        mensajes["ProgramaDeBecaAprobado"].Single().GetProperty("coordinadorId").GetGuid().Should().Be(coordinadorNuevo);
    }

    // ── Máquina de estados, versión y concurrencia ────────────────────────────

    [Fact]
    public async Task DecisionRepetida_409EInformaElEstado()
    {
        var (id, _) = await ProgramaPendienteAsync();
        await AprobarAsync(id, (await ResumenAsync(id)).VersionDeRevision);

        var r = await DevolverAsync(id, (await ResumenAsync(id)).VersionDeRevision, "Tarde");

        r.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await r.Content.ReadAsStringAsync()).Should().Contain("Revision.NoEstaPendiente").And.Contain("Vigente");
    }

    [Fact]
    public async Task VersionDesactualizada_409PideRecargar()
    {
        var (id, _) = await ProgramaPendienteAsync();
        var revisada = (await ResumenAsync(id)).VersionDeRevision;

        var r = await AprobarAsync(id, revisada - 1);

        r.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await r.Content.ReadAsStringAsync()).Should().Contain("Revision.VersionDesactualizada");
    }

    [Fact]
    public async Task VersionCero_400PorValidacion()
    {
        var (id, _) = await ProgramaPendienteAsync();

        (await AprobarAsync(id, 0)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ProgramaInexistente_404()
    {
        (await AprobarAsync(Guid.NewGuid(), 1)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── CA-28.5 y RN-12 ───────────────────────────────────────────────────────

    [Fact]
    public async Task CA285_CoordinadorResponsableNoApruebaNiDevuelve_403()
    {
        var (id, coordinador) = await ProgramaPendienteAsync();
        var coord = _api.Cliente("Coordinador", usuarioId: coordinador);
        var version = (await ResumenAsync(id)).VersionDeRevision;

        (await AprobarAsync(id, version, coord)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await DevolverAsync(id, version, "Auto-devolución", coord)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await coord.GetAsync($"/api/programas/{id}/resumen-de-revision")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await coord.GetAsync("/api/programas/pendientes-de-aprobacion")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ResumenAsync(id)).Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
    }

    [Fact]
    public async Task RN12_DireccionSin2FA_403()
    {
        var (id, _) = await ProgramaPendienteAsync();
        var sin2FA = Direccion(con2FA: false);

        (await AprobarAsync(id, 1, sin2FA)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await sin2FA.GetAsync("/api/programas/pendientes-de-aprobacion")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PuedePublicarCiclos_AdministradorFinanciero_403()
    {
        var (id, _) = await ProgramaPendienteAsync();

        (await _api.Cliente("AdministradorFinanciero").GetAsync($"/api/programas/{id}/puede-publicar-ciclos"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Bandeja ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bandeja_IncluyeLosPendientesEnOrdenDeEnvio_YNoLosAprobados()
    {
        var (primero, _) = await ProgramaPendienteAsync();
        var (segundo, _) = await ProgramaPendienteAsync();
        var (aprobado, _) = await ProgramaPendienteAsync();
        await AprobarAsync(aprobado, (await ResumenAsync(aprobado)).VersionDeRevision);

        var bandeja = await Direccion().GetFromJsonAsync<List<ProgramaPendienteDto>>("/api/programas/pendientes-de-aprobacion");

        var ids = bandeja!.Select(p => p.ProgramaId).ToList();
        ids.Should().Contain([primero, segundo]).And.NotContain(aprobado);
        ids.IndexOf(primero).Should().BeLessThan(ids.IndexOf(segundo));
        bandeja!.Select(p => p.EnviadoAAprobacionEn).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task OpenApi_DocumentaLosEndpointsDeRevision()
    {
        var swagger = await _api.CreateClient().GetStringAsync("/swagger/v1/swagger.json");

        swagger.Should().Contain("/api/programas/pendientes-de-aprobacion")
            .And.Contain("/api/programas/{id}/resumen-de-revision")
            .And.Contain("/api/programas/{id}/aprobacion")
            .And.Contain("/api/programas/{id}/devolucion")
            .And.Contain("/api/programas/{id}/puede-publicar-ciclos");
    }
}
