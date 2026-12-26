using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Infrastructure.Trabajos;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class CierreDeCicloTests(BaseDeDatosFixture bd)
{
    private readonly RelojDeCierre _reloj = new();
    private readonly ProgramaDeCierre _programas = new();

    [Fact]
    public async Task ReanudaElTrabajoYEmiteUnResumenConLosCambiosPrevios()
    {
        await using var servicios = CrearServicios();
        await using var scope = servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, postulaciones) = await CrearCicloAsync(db, EstadoCiclo.Cerrado,
            Enumerable.Repeat(EstadoPostulacion.Recibida, 50)
                .Append(EstadoPostulacion.EnPreparacion).Append(EstadoPostulacion.Retirada).ToArray());

        // Se completó parte del primer lote, pero el proceso se interrumpió antes del resumen.
        await using (var anterior = servicios.CreateAsyncScope())
        {
            var cierre = anterior.ServiceProvider.GetRequiredService<IPersistenciaDeCierre>();
            var cabecera = (await cierre.ObtenerAsync(ciclo.Id, default))!;
            var recibidas = postulaciones.Where(p => p.Estado == EstadoPostulacion.Recibida).Take(20).ToArray();
            foreach (var recibida in recibidas)
                await cierre.ProcesarPostulacionAsync(cabecera, recibida.Id, default);
            await db.Postulaciones.Where(p => p.Id == recibidas[0].Id).ExecuteUpdateAsync(s =>
                s.SetProperty(p => p.Estado, EstadoPostulacion.EnEvaluacion));
        }
        Assert.False(await db.Outbox.AnyAsync(o => o.ProgramaId == ciclo.ProgramaId && o.Nombre == "CicloDePostulacionCerrado"));

        await Task.WhenAll(ProcesarAsync(servicios, ciclo.Id), ProcesarAsync(servicios, ciclo.Id));
        await ProcesarAsync(servicios, ciclo.Id);
        var persistidas = await db.Postulaciones.AsNoTracking().Where(p => p.CicloId == ciclo.Id).ToListAsync();
        Assert.Equal(49, persistidas.Count(p => p.Estado == EstadoPostulacion.EnVerificacion));
        Assert.Single(persistidas, p => p.Estado == EstadoPostulacion.EnEvaluacion);
        Assert.Single(persistidas, p => p.Estado == EstadoPostulacion.Retirada);
        Assert.Single(persistidas, p => p.Estado == EstadoPostulacion.SinEfecto);
        var cambios = await db.Outbox.AsNoTracking().Where(o => o.ProgramaId == ciclo.ProgramaId
            && o.Nombre == "PostulacionEnVerificacion").ToListAsync();
        Assert.Equal(50, cambios.Count);
        Assert.Equal(50, cambios.Select(m => m.PersonaId).Distinct().Count());
        Assert.All(cambios, cambio =>
        {
            Assert.Equal("Sistema", cambio.Actor);
            using var datos = JsonDocument.Parse(cambio.DatosJson);
            Assert.Equal(ciclo.LimiteSubsanacion, datos.RootElement.GetProperty("fechaLimiteSubsanacion").GetDateTimeOffset());
        });
        var resumen = await ResumenAsync(db, ciclo);
        Assert.Equal(50, resumen.GetProperty("totalEnVerificacion").GetInt32());
        Assert.Equal(1, resumen.GetProperty("totalSinEfecto").GetInt32());
        Assert.Equal(1, resumen.GetProperty("totalRetiradas").GetInt32());
        Assert.Equal(_programas.CoordinadorId, resumen.GetProperty("coordinadorId").GetGuid());
        Assert.False(resumen.GetProperty("sinEnvios").GetBoolean());
        var borradorId = postulaciones.Single(p => p.Estado == EstadoPostulacion.EnPreparacion).Id;
        Assert.Equal(1, await db.Bitacora.CountAsync(b => b.Evento == "PostulacionSinEfecto" && b.EntidadId == borradorId));
        Assert.True((await db.Ciclos.AsNoTracking().SingleAsync(c => c.Id == ciclo.Id)).CierreProcesado);
    }

    [Fact]
    public async Task ElPlanificadorReencolaPendientesYSoportePuedeSolicitarElMismoTrabajo()
    {
        var cola = new ColaDePrueba();
        using var api = new ApiDePrueba(bd);
        using var servidor = api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("POSTULACIONES_SOPORTE_CLIENT_ID", "soporte-prueba");
            builder.ConfigureTestServices(s =>
            {
                s.AddSingleton<IReloj>(_reloj);
                s.AddSingleton<IProgramasParaCiclos>(_programas);
                s.AddSingleton<IColaDeCierres>(cola);
            });
        });
        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, _) = await CrearCicloAsync(db, EstadoCiclo.Abierto);
        _reloj.AhoraUtc = ciclo.Cierre.AddSeconds(-1);
        await ProcesarAsync(servidor.Services, ciclo.Id);
        Assert.False(await db.Outbox.AnyAsync(o => o.ProgramaId == ciclo.ProgramaId));

        using var cliente = servidor.CreateClient();
        var ruta = $"/ciclos/{ciclo.Id}/cierre/reprocesar";
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.PostAsync(ruta, null)).StatusCode);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token("otro", ["ServicioInterno"], clienteAutorizado: "otro-cliente"));
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsync(ruta, null)).StatusCode);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token("soporte", ["ServicioInterno"], clienteAutorizado: "soporte-prueba"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.PostAsync(ruta, null)).StatusCode);

        _reloj.AhoraUtc = ciclo.Cierre;
        var planificador = alcance.ServiceProvider.GetRequiredService<AbrirYCerrarCiclosJob>();
        await planificador.EjecutarAsync();
        await planificador.EjecutarAsync();
        Assert.Equal(2, cola.Encolados.Count(id => id == ciclo.Id));
        Assert.Equal(HttpStatusCode.Accepted, (await cliente.PostAsync(ruta, null)).StatusCode);
        Assert.Equal(3, cola.Encolados.Count(id => id == ciclo.Id));
        await ProcesarAsync(servidor.Services, ciclo.Id);
        var resumen = await ResumenAsync(db, ciclo);
        Assert.Equal(0, resumen.GetProperty("totalEnVerificacion").GetInt32());
        Assert.True(resumen.GetProperty("sinEnvios").GetBoolean());
        await planificador.EjecutarAsync();
        Assert.Equal(3, cola.Encolados.Count(id => id == ciclo.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LaPrimeraTransicionRegistradaGanaFrenteAUnaConfirmacionDeRetiroDesdeRecibida(bool retiroPrimero)
    {
        await using var servicios = CrearServicios();
        await using var scope = servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, postulaciones) = await CrearCicloAsync(db, EstadoCiclo.Cerrado, EstadoPostulacion.Recibida);
        var postulacion = Assert.Single(postulaciones);
        var id = postulacion.Id;
        var cuenta = await db.Postulantes.Where(p => p.Id == postulacion.PostulanteId).Select(p => p.CuentaId).SingleAsync();

        if (retiroPrimero)
        {
            await using var retiro = servicios.CreateAsyncScope();
            var otroDb = retiro.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
            await using var tx = await otroDb.Database.BeginTransactionAsync();
            Assert.True(await PostulacionesPersistencia.BloquearFilaAsync(otroDb, id, cuenta, default));
            var procesando = ProcesarAsync(servicios, ciclo.Id);
            Assert.True(await SimularConfirmacionAsync(otroDb, id));
            await tx.CommitAsync();
            await procesando;
        }
        else
        {
            await ProcesarAsync(servicios, ciclo.Id);
            await using var retiro = servicios.CreateAsyncScope();
            var otroDb = retiro.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
            await using var tx = await otroDb.Database.BeginTransactionAsync();
            Assert.True(await PostulacionesPersistencia.BloquearFilaAsync(otroDb, id, cuenta, default));
            Assert.False(await SimularConfirmacionAsync(otroDb, id));
        }

        var esperada = retiroPrimero ? EstadoPostulacion.Retirada : EstadoPostulacion.EnVerificacion;
        Assert.Equal(esperada, (await db.Postulaciones.AsNoTracking().SingleAsync(p => p.Id == id)).Estado);
        var cambio = await db.CambiosDePostulacion.AsNoTracking().SingleAsync(p => p.PostulacionId == id);
        Assert.Equal(esperada, cambio.Nuevo);
        var evento = await db.Outbox.AsNoTracking().SingleAsync(o => o.ProgramaId == ciclo.ProgramaId
            && (o.Nombre == "PostulacionRetirada" || o.Nombre == "PostulacionEnVerificacion"));
        Assert.Equal(retiroPrimero ? "PostulacionRetirada" : "PostulacionEnVerificacion", evento.Nombre);
        var resumen = await ResumenAsync(db, ciclo);
        Assert.False(resumen.GetProperty("sinEnvios").GetBoolean());
        Assert.Equal(retiroPrimero ? 1 : 0, resumen.GetProperty("totalRetiradas").GetInt32());
    }

    [Fact]
    public async Task UnTrabajoEncoladoEnHangfireRealProcesaElCierre()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Hangfire:Habilitado", "true");
            builder.ConfigureTestServices(s =>
            {
                s.AddSingleton<IReloj>(_reloj);
                s.AddSingleton<IProgramasParaCiclos>(_programas);
            });
        });
        await using var scope = servidor.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, _) = await CrearCicloAsync(db, EstadoCiclo.Cerrado, EstadoPostulacion.Recibida);
        var cola = scope.ServiceProvider.GetRequiredService<IColaDeCierres>();
        Assert.False(string.IsNullOrWhiteSpace(cola.Encolar(ciclo.Id)));
        using var espera = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await db.Ciclos.AsNoTracking().AnyAsync(c => c.Id == ciclo.Id && c.CierreProcesado, espera.Token))
            await Task.Delay(200, espera.Token);
        Assert.Equal(1, (await ResumenAsync(db, ciclo)).GetProperty("totalEnVerificacion").GetInt32());
    }

    [Fact]
    public async Task UnInicioYaValidadoNoPuedeInsertarseDespuesDelCierre()
    {
        await using var servicios = CrearServicios();
        await using var scope = servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, postulaciones) = await CrearCicloAsync(db, EstadoCiclo.Abierto, EstadoPostulacion.Retirada);
        var anterior = Assert.Single(postulaciones);
        var nuevo = Postulacion.Restaurar(Guid.NewGuid(), anterior.PostulanteId, ciclo.Id, ciclo.ProgramaId,
            null, EstadoPostulacion.EnPreparacion, null, null, []);
        var cicloAntesDelCierre = RepositorioDeCiclos.Restaurar(ciclo);
        await using var cierre = await db.Database.BeginTransactionAsync();
        await db.Ciclos.Where(c => c.Id == ciclo.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, EstadoCiclo.Cerrado));
        await using var alta = servicios.CreateAsyncScope();
        var guardando = alta.ServiceProvider.GetRequiredService<IPostulacionesPersistencia>()
            .AgregarAsync(nuevo, cicloAntesDelCierre, "cuenta", default);
        await cierre.CommitAsync();

        var resultado = await guardando;
        Assert.Equal("Postulacion.FueraDeVentana", resultado.Error.Codigo);
        await ProcesarAsync(servicios, ciclo.Id);
        Assert.False(await db.Postulaciones.AnyAsync(p => p.Id == nuevo.Id));
        Assert.False(await db.Outbox.AnyAsync(m => m.ProgramaId == ciclo.ProgramaId && m.Nombre == "PostulacionIniciada"));
    }

    [Fact]
    public async Task ProcesaMilRecibidasEnLotesYUnSoloResumen()
    {
        await using var servicios = CrearServicios();
        await using var scope = servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var (ciclo, _) = await CrearCicloAsync(db, EstadoCiclo.Cerrado,
            Enumerable.Repeat(EstadoPostulacion.Recibida, 1000).ToArray());
        await ProcesarAsync(servicios, ciclo.Id);
        Assert.Equal(1000, await db.Postulaciones.CountAsync(p => p.CicloId == ciclo.Id
            && p.Estado == EstadoPostulacion.EnVerificacion));
        Assert.Equal(1000, await db.Outbox.CountAsync(o => o.ProgramaId == ciclo.ProgramaId && o.Nombre == "PostulacionEnVerificacion"));
        Assert.Equal(1000, (await ResumenAsync(db, ciclo)).GetProperty("totalEnVerificacion").GetInt32());
    }

    private ServiceProvider CrearServicios() => bd.CrearServicios(s =>
    {
        s.AddSingleton<IReloj>(_reloj);
        s.AddSingleton<IProgramasParaCiclos>(_programas);
    });

    private static async Task ProcesarAsync(IServiceProvider servicios, Guid cicloId)
    {
        await using var alcance = servicios.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<ProcesarCierreDeCicloJob>().EjecutarAsync(cicloId, default);
    }

    private async Task<(CicloRegistro Ciclo, PostulacionRegistro[] Postulaciones)> CrearCicloAsync(
        PostulacionesDbContext db, EstadoCiclo estado, params EstadoPostulacion[] estados)
    {
        var ciclo = new CicloRegistro
        {
            Id = Guid.NewGuid(), ProgramaId = Guid.NewGuid(), PeriodoAcademicoId = Guid.NewGuid(), PeriodoAcademico = "2037-1",
            Estado = estado, Apertura = _reloj.AhoraUtc.AddDays(-2), Cierre = _reloj.AhoraUtc,
            LimiteSubsanacion = _reloj.AhoraUtc.AddDays(5), Cupo = 1000, Documentos = "[]",
            Elegibilidad = JsonSerializer.Serialize(new ElegibilidadHeredada([], [], "Total", "4 periodos"),
                new JsonSerializerOptions(JsonSerializerDefaults.Web))
        };
        db.Ciclos.Add(ciclo);
        var postulaciones = new List<PostulacionRegistro>();
        foreach (var estadoPostulacion in estados)
        {
            var perfil = new PostulanteRegistro
            {
                Id = Guid.NewGuid(), CuentaId = Guid.NewGuid().ToString(), NumeroIdentificacion = Guid.NewGuid().ToString("N"),
                TipoIdentificacion = "P"
            };
            db.Postulantes.Add(perfil);
            var p = new PostulacionRegistro
            {
                Id = Guid.NewGuid(), PostulanteId = perfil.Id, CicloId = ciclo.Id, ProgramaId = ciclo.ProgramaId,
                Estado = estadoPostulacion, RecibidaEn = estadoPostulacion == EstadoPostulacion.EnPreparacion
                    ? null : _reloj.AhoraUtc.AddHours(-1)
            };
            p.Numero = p.RecibidaEn is null ? null : $"T-{p.Id:N}"[..15];
            postulaciones.Add(p);
        }

        db.Postulaciones.AddRange(postulaciones);
        await db.SaveChangesAsync();
        return (ciclo, postulaciones.ToArray());
    }

    private static async Task<JsonElement> ResumenAsync(PostulacionesDbContext db, CicloRegistro ciclo)
    {
        var resumen = await db.Outbox.AsNoTracking().SingleAsync(o =>
            o.ProgramaId == ciclo.ProgramaId && o.Nombre == "CicloDePostulacionCerrado");
        return JsonSerializer.Deserialize<JsonElement>(resumen.DatosJson);
    }

    // Simula el contrato que deberá usar HU-13. La confirmación solo vale para el estado mostrado al usuario.
    private static async Task<bool> SimularConfirmacionAsync(PostulacionesDbContext db, Guid id)
    {
        var fila = await db.Postulaciones.SingleAsync(p => p.Id == id);
        if (fila.Estado != EstadoPostulacion.Recibida) return false;
        fila.Estado = EstadoPostulacion.Retirada;
        var ahora = fila.RecibidaEn!.Value.AddMinutes(1);
        PostulacionesPersistencia.AgregarCambioDeEstado(db, id,
            new CambioDeEstado(EstadoPostulacion.Recibida, fila.Estado, ahora, "Postulante"));
        db.Outbox.Add(new OutboxRegistro
        {
            EventoId = Guid.NewGuid(), Nombre = "PostulacionRetirada", ProgramaId = fila.ProgramaId, OcurridoEn = ahora
        });
        await db.SaveChangesAsync();
        return true;
    }

    private sealed class RelojDeCierre : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; } = new(2037, 6, 10, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class ProgramaDeCierre : IProgramasParaCiclos
    {
        public Guid CoordinadorId { get; } = Guid.NewGuid();
        public Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct) => Task.FromResult<ProgramaParaCiclo?>(
            new(id, CoordinadorId, "Vigente", 1000, 1000, 0, 0, new([], [], "Total", "4 periodos")));
    }

    private sealed class ColaDePrueba : IColaDeCierres
    {
        public ConcurrentQueue<Guid> Encolados { get; } = new();
        public string Encolar(Guid cicloId)
        {
            Encolados.Enqueue(cicloId);
            return cicloId.ToString();
        }
    }
}
