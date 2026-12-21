using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Infrastructure.Trabajos;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class CiclosApiTests(BaseDeDatosFixture bd)
{
    private readonly Guid _coordinador = Guid.NewGuid();
    private readonly Guid _programa = Guid.NewGuid();
    private readonly Guid _periodo = Guid.NewGuid();
    private readonly Guid _universidad = Guid.NewGuid();
    private readonly RelojDePrueba _reloj = new();

    [Fact]
    public async Task PublicaEditaYAdmiteSoloDuranteLaVentanaAunqueNoCorraElTrabajo()
    {
        using var api = CrearApi();
        using var coordinador = Cliente(api, _coordinador, "Coordinador de programa", segundoFactor: true);
        using var interno = Cliente(api, Guid.NewGuid(), "ServicioInterno");
        var datos = Datos();

        var precarga = await coordinador.GetFromJsonAsync<ProgramaParaCiclo>($"programas/{_programa}/nuevo-ciclo");
        var rutaPeriodos = $"programas/{_programa}/nuevo-ciclo/periodos";
        var periodos = await coordinador.GetFromJsonAsync<PeriodoParaCiclo[]>(rutaPeriodos);
        Assert.Equal(new PeriodoParaCiclo(_periodo, "2026-2"), Assert.Single(periodos!));
        using var anonimo = api.CreateClient();
        using var denegado = await anonimo.GetAsync(rutaPeriodos);
        Assert.Equal(HttpStatusCode.Unauthorized, denegado.StatusCode);
        Assert.Equal(6, precarga!.CupoDisponible);
        var creado = await coordinador.PostAsJsonAsync($"programas/{_programa}/ciclos", datos);
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var ciclo = (await creado.Content.ReadFromJsonAsync<CicloDetalleDto>())!;
        Assert.Equal("Programado", ciclo.Estado);
        Assert.Equal(_universidad, Assert.Single(ciclo.Elegibilidad.UniversidadesIds));
        Assert.False(ciclo.AdmiteEnvio);

        var ruta = creado.Headers.Location!;
        var cambio = await coordinador.PutAsJsonAsync(ruta, datos with { Cupo = 5 });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        Assert.Equal(5, (await interno.GetFromJsonAsync<CicloDetalleDto>(ruta))!.Cupo);
        using var intentoDeEditarElegibilidad = JsonContent.Create(new
        {
            datos.PeriodoAcademicoId, datos.Apertura, datos.Cierre, datos.LimiteSubsanacion, datos.Cupo,
            datos.Documentos, UniversidadesIds = new[] { Guid.NewGuid() }
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await coordinador.PutAsync(ruta, intentoDeEditarElegibilidad)).StatusCode);

        _reloj.AhoraUtc = datos.Apertura;
        Assert.True((await interno.GetFromJsonAsync<CicloDetalleDto>(ruta))!.AdmiteEnvio);
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var lector = scope.ServiceProvider.GetRequiredService<ICiclosLectura>();
            var resumen = await lector.ObtenerCicloAsync(ciclo.Id);
            Assert.NotNull(resumen);
            Assert.Equal(_periodo, resumen.PeriodoAcademicoId);
            Assert.True(resumen.Abierto);
        }
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await coordinador.PutAsJsonAsync(ruta, datos)).StatusCode);
        _reloj.AhoraUtc = datos.Cierre;
        Assert.False((await interno.GetFromJsonAsync<CicloDetalleDto>(ruta))!.AdmiteEnvio);
    }

    [Fact]
    public async Task RechazaCoordinadoresSinAutorizacionYCiclosInvalidos()
    {
        using var api = CrearApi();
        using var sinOtp = Cliente(api, _coordinador, "Coordinador de programa");
        using var ajeno = Cliente(api, Guid.NewGuid(), "Coordinador de programa", segundoFactor: true);
        using var propio = Cliente(api, _coordinador, "Coordinador de programa", segundoFactor: true);
        var ruta = $"programas/{_programa}/ciclos";
        var datos = Datos();

        Assert.Equal(HttpStatusCode.Forbidden, (await sinOtp.PostAsJsonAsync(ruta, datos)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ajeno.PostAsJsonAsync(ruta, datos)).StatusCode);
        var exceso = await propio.PostAsJsonAsync(ruta, datos with { Cupo = 7 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, exceso.StatusCode);
        Assert.Contains("cupoDisponible", await exceso.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest,
            (await propio.PostAsJsonAsync(ruta, datos with { PeriodoAcademicoId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await propio.PostAsJsonAsync(ruta, datos with
        {
            Documentos = [new("Identificación", true)]
        })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await propio.PostAsJsonAsync(ruta, datos with { Cupo = 0 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await propio.PostAsJsonAsync(ruta, datos with { PromedioMinimo = 25 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await propio.PostAsJsonAsync(ruta, datos with { UmbralIngreso = 0 })).StatusCode);
        var sinObligatorio = await propio.PostAsJsonAsync(ruta, datos with { Documentos = [new("ConstanciaAcademica", false)] });
        Assert.Equal(HttpStatusCode.BadRequest, sinObligatorio.StatusCode);
        Assert.Contains("Ciclo.SinDocumentoObligatorio", await sinObligatorio.Content.ReadAsStringAsync());
        var repetidos = await propio.PostAsJsonAsync(ruta, datos with
        {
            Documentos = [new("ConstanciaAcademica", true), new("Identificación", true), new(" identificación ", false)]
        });
        Assert.Equal(HttpStatusCode.BadRequest, repetidos.StatusCode);
        Assert.Contains("Ciclo.TipoDocumentoRepetido", await repetidos.Content.ReadAsStringAsync());
        var constanciaRepetida = await propio.PostAsJsonAsync(ruta, datos with
        {
            Documentos = [new("ConstanciaAcademica", true), new("Constancia de inscripción o admisión", false)]
        });
        Assert.Equal(HttpStatusCode.BadRequest, constanciaRepetida.StatusCode);
        Assert.Contains("Ciclo.TipoDocumentoRepetido", await constanciaRepetida.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("apertura")]
    [InlineData("cierre")]
    [InlineData("limiteSubsanacion")]
    public async Task InformaElCampoDeFechaQueInvalidaLaVentana(string campo)
    {
        using var api = CrearApi();
        using var coordinador = Cliente(api, _coordinador, "Coordinador de programa", segundoFactor: true);
        var validos = Datos();
        var datos = campo switch
        {
            "apertura" => validos with { Apertura = _reloj.AhoraUtc.AddDays(-1) },
            "cierre" => validos with { Cierre = validos.Apertura },
            _ => validos with { LimiteSubsanacion = validos.Cierre }
        };
        var respuesta = await coordinador.PostAsJsonAsync($"programas/{_programa}/ciclos", datos);
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains($"\"{campo}\"", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ExigeLaAprobacionAntesDeOfrecerYPublicarLaConvocatoria()
    {
        using var api = CrearApi("PendienteDeAprobacion");
        using var coordinador = Cliente(api, _coordinador, "Coordinador de programa", segundoFactor: true);
        var precarga = await coordinador.GetAsync($"programas/{_programa}/nuevo-ciclo");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, precarga.StatusCode);
        var publicacion = await coordinador.PostAsJsonAsync($"programas/{_programa}/ciclos", Datos());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, publicacion.StatusCode);
        Assert.Contains("Ciclo.ProgramaNoVigente", await publicacion.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PermiteVentanasConsecutivasYAplicaLosCambiosDeEstadoUnaSolaVez()
    {
        using var api = CrearApi();
        using var coordinador = Cliente(api, _coordinador, "Coordinador de programa", segundoFactor: true);
        var datos = Datos();
        var ruta = $"programas/{_programa}/ciclos";
        var publicado = await coordinador.PostAsJsonAsync(ruta, datos);
        Assert.Equal(HttpStatusCode.Created, publicado.StatusCode);
        var ciclo = (await publicado.Content.ReadFromJsonAsync<CicloDetalleDto>())!;
        var superpuesto = await coordinador.PostAsJsonAsync(ruta, datos);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, superpuesto.StatusCode);
        Assert.Contains(ciclo.Id.ToString(), await superpuesto.Content.ReadAsStringAsync());
        var siguiente = await coordinador.PostAsJsonAsync(ruta, datos with
        {
            Apertura = datos.Cierre, Cierre = datos.Cierre.AddDays(1),
            LimiteSubsanacion = datos.Cierre.AddDays(2)
        });
        Assert.Equal(HttpStatusCode.Created, siguiente.StatusCode);

        _reloj.AhoraUtc = datos.Cierre;
        var trabajo = api.Services.GetRequiredService<AbrirYCerrarCiclosJob>();
        await trabajo.EjecutarAsync();
        await trabajo.EjecutarAsync();

        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        Assert.Equal(EstadoCiclo.Cerrado, (await db.Ciclos.SingleAsync(c => c.Id == ciclo.Id)).Estado);
        var automaticos = await db.Bitacora.Where(b => b.EntidadId == ciclo.Id && b.Actor == "Sistema")
            .Select(b => b.Evento).ToListAsync();
        Assert.Equal(2, automaticos.Count);
        Assert.Contains(nameof(CicloDePostulacionAbierto), automaticos);
        Assert.Contains(nameof(CicloDePostulacionCerrado), automaticos);
        Assert.Equal(1, await db.Outbox.CountAsync(m => m.ProgramaId == _programa && m.Nombre == "CierreDeCicloRegistrado"));
        using var interno = Cliente(api, Guid.NewGuid(), "ServicioInterno");
        Assert.Equal("Cerrado", (await interno.GetFromJsonAsync<CicloDetalleDto>(publicado.Headers.Location))!.Estado);
    }

    [Fact]
    public async Task PostgresImpideDosPublicacionesSuperpuestasTrasValidacionesConcurrentes()
    {
        using var api = CrearApi();
        await using var primero = api.Services.CreateAsyncScope();
        await using var segundo = api.Services.CreateAsyncScope();
        var repositorioUno = primero.ServiceProvider.GetRequiredService<IRepositorioDeCiclos>();
        var repositorioDos = segundo.ServiceProvider.GetRequiredService<IRepositorioDeCiclos>();
        var datos = Datos();
        var ventana = VentanaCiclo.Crear(datos.Apertura, datos.Cierre, datos.LimiteSubsanacion, _reloj.AhoraUtc).Valor;
        CicloPostulacion NuevoCiclo() => CicloPostulacion.Publicar(_programa, "Vigente", "2026-2",
            ventana, Cupo.Crear(4, 6).Valor, CriteriosAdicionales.Crear(null, null).Valor,
            datos.Documentos!, new ElegibilidadHeredada([], [], "Parcial", "Semestral"),
            _reloj.AhoraUtc, false, _periodo).Valor;
        var cicloUno = NuevoCiclo();
        var cicloDos = NuevoCiclo();
        Assert.Null(await repositorioUno.BuscarSuperpuestoAsync(_programa, ventana, null, default));
        Assert.Null(await repositorioDos.BuscarSuperpuestoAsync(_programa, ventana, null, default));
        await repositorioUno.AgregarAsync(cicloUno, _coordinador.ToString(), default);
        await repositorioDos.AgregarAsync(cicloDos, _coordinador.ToString(), default);

        await primero.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        var fallo = await Assert.ThrowsAsync<ExcepcionDeReglaDeNegocioEnPersistencia>(
            () => segundo.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync());
        Assert.Equal("Ciclo.VentanaSuperpuesta", fallo.Error.Codigo);
        Assert.Contains(cicloUno.Id.ToString(), fallo.Error.Mensaje);
        var db = primero.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        Assert.Equal(1, await db.Ciclos.CountAsync(c => c.ProgramaId == _programa));
    }

    [Fact]
    public async Task RechazaLaSegundaEdicionSiAmbasLeyeronLaMismaVersion()
    {
        using var api = CrearApi();
        using var coordinador = Cliente(api, _coordinador, "Coordinador de programa", segundoFactor: true);
        var publicado = await coordinador.PostAsJsonAsync($"programas/{_programa}/ciclos", Datos());
        Assert.Equal(HttpStatusCode.Created, publicado.StatusCode);
        var id = (await publicado.Content.ReadFromJsonAsync<CicloDetalleDto>())!.Id;
        await using var primero = api.Services.CreateAsyncScope();
        await using var segundo = api.Services.CreateAsyncScope();
        var repositorioUno = primero.ServiceProvider.GetRequiredService<IRepositorioDeCiclos>();
        var repositorioDos = segundo.ServiceProvider.GetRequiredService<IRepositorioDeCiclos>();
        var cicloUno = (await repositorioUno.ObtenerPorIdAsync(id, default))!;
        var cicloDos = (await repositorioDos.ObtenerPorIdAsync(id, default))!;
        Assert.True(cicloUno.Modificar(cicloUno.Ventana, Cupo.Crear(5, 6).Valor, cicloUno.Criterios,
            cicloUno.Documentos, _reloj.AhoraUtc).EsExitoso);
        Assert.True(cicloDos.Modificar(cicloDos.Ventana, Cupo.Crear(6, 6).Valor, cicloDos.Criterios,
            cicloDos.Documentos, _reloj.AhoraUtc).EsExitoso);
        await repositorioUno.ActualizarAsync(cicloUno, _coordinador.ToString(), default);
        await repositorioDos.ActualizarAsync(cicloDos, _coordinador.ToString(), default);

        await primero.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        var fallo = await Assert.ThrowsAsync<ExcepcionDeReglaDeNegocioEnPersistencia>(
            () => segundo.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync());
        Assert.Equal("Ciclo.Concurrencia", fallo.Error.Codigo);
        var respuesta = Assert.IsType<Microsoft.AspNetCore.Mvc.ObjectResult>(
            Ascenso.Postulaciones.Api.Http.ResultadoHttp.MapearError(fallo.Error));
        Assert.Equal(409, respuesta.StatusCode);
        Assert.Equal(5, (await coordinador.GetFromJsonAsync<CicloDetalleDto>(publicado.Headers.Location))!.Cupo);
    }

    [Fact]
    public async Task UsaLaHoraDelServidorParaPublicarConAperturaInmediata()
    {
        using var api = CrearApi();
        using var coordinador = Cliente(api, _coordinador, "Coordinador de programa", segundoFactor: true);
        var respuesta = await coordinador.PostAsJsonAsync($"programas/{_programa}/ciclos",
            Datos() with { AperturaInmediata = true, Apertura = _reloj.AhoraUtc.AddDays(-1) });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var ciclo = (await respuesta.Content.ReadFromJsonAsync<CicloDetalleDto>())!;
        Assert.Equal(_reloj.AhoraUtc, ciclo.Apertura);
        Assert.Equal("Abierto", ciclo.Estado);
        Assert.True(ciclo.AdmiteEnvio);
    }

    private DatosDeCiclo Datos() => new(_periodo, _reloj.AhoraUtc.AddDays(1), _reloj.AhoraUtc.AddDays(2),
        _reloj.AhoraUtc.AddDays(3), 4, 15, 100, [new("ConstanciaAcademica", true)]);

    private WebApplicationFactory<Program> CrearApi(string estado = "Vigente") => new ApiDePrueba(bd).WithWebHostBuilder(
        builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IReloj>(_reloj);
            services.AddSingleton<IProgramasParaCiclos>(new ProgramaDePrueba(new ProgramaParaCiclo(
                _programa, _coordinador, estado, 10, 6, 3, 1,
                new ElegibilidadHeredada([_universidad], [Guid.NewGuid()], "Porcentual", "Semestral"))));
            services.AddSingleton<IPeriodosParaCiclos>(new CalendarioDePrueba(_periodo));
        }));

    private HttpClient Cliente(WebApplicationFactory<Program> api, Guid cuenta, string rol, bool segundoFactor = false)
    {
        var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(cuenta.ToString(), [rol], programas: [_programa], segundoFactor: segundoFactor));
        return cliente;
    }

    private sealed class RelojDePrueba : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; } = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class ProgramaDePrueba(ProgramaParaCiclo programa) : IProgramasParaCiclos
    {
        public Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(id == programa.Id ? programa : null);
    }

    private sealed class CalendarioDePrueba(Guid periodo) : IPeriodosParaCiclos
    {
        public Task<IReadOnlyList<PeriodoParaCiclo>> ListarAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PeriodoParaCiclo>>([new(periodo, "2026-2")]);

        public Task<PeriodoParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(id == periodo ? new PeriodoParaCiclo(id, "2026-2") : null);
    }
}
