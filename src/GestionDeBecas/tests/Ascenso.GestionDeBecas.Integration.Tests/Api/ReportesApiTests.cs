using System.Net;
using System.Net.Http.Json;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
namespace Ascenso.GestionDeBecas.Integration.Tests.Api;
public partial class GestionDeBecasApiTests
{
    sealed class ProgramaPrueba(Condicion[]? reglas = null) : IConfiguracionDelPrograma
    {
        public Task<Result<ConfiguracionAcademica>> Obtener(Guid p, Guid u, CancellationToken ct) =>
            Task.FromResult(Result.Exito(new ConfiguracionAcademica(0, 20, reglas ?? [new("Horas", 1, true)], p)));
    }
    sealed class ArchivosPrueba : IAlmacenDeArchivos
    {
        public List<string> Rutas { get; } = [];
        public Task Subir(string ruta, Constancia archivo, CancellationToken ct) { Rutas.Add(ruta); return Task.CompletedTask; }
        public int Compensaciones;
        public Task Compensar() { if (Rutas.Count > 0) Compensaciones++; Rutas.Clear(); return Task.CompletedTask; }
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Hu51_entrega_y_correccion(bool tarde) => VerificarEntrega(tarde);

    async Task VerificarEntrega(bool tarde, Condicion[]? reglas = null, string? esperado = null)
    {
        var pid = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var id = Guid.NewGuid();
        var archivos = new ArchivosPrueba();
        await using var original = await CrearHostAsync(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { id = pid, codigo = "2026-2" }) });
        await using var host = original.WithWebHostBuilder(b => b.ConfigureServices((_, s) =>
        {
            s.AddSingleton<IConfiguracionDelPrograma>(new ProgramaPrueba(reglas));
            s.AddSingleton<IAlmacenDeArchivos>(archivos);
        }));
        using var http = host.CreateClient();
        const string ruta = "/api/seguimiento/mi-beca/reportes";
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync(ruta + "/2026-2")).StatusCode);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        db.Becas.Add(new BecaFila
        {
            Id = id,
            OfertaId = Guid.NewGuid(),
            ProgramaId = Guid.NewGuid(),
            UniversidadId = Guid.NewGuid(),
            BecarioId = Guid.NewGuid(),
            PersonaId = persona,
            PeriodoAcademicoId = pid,
            PeriodoActual = "2026-2",
            Estado = "Activa",
            DuracionEnPeriodos = 4,
            PeriodosCubiertos = 1,
            MontoAprobadoDelPeriodo = 100
        });
        await db.SaveChangesAsync();
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Integracion"));
        var evento = new { eventoId = Guid.NewGuid(), tipo = "PeriodoDeReporteAbierto", contenido = new { periodoAcademicoId = pid, periodo = "2026-2", fechaLimiteDeEntrega = tarde ? "2001-01-01" : "2099-01-01" } };
        for (int i = 0; i < 2; i++) (await http.PostAsJsonAsync("/internos/eventos", evento)).EnsureSuccessStatusCode();
        Assert.Single(await db.Set<SeguimientoFila>().ToListAsync());
        var documento = await http.GetAsync("/swagger/v1/swagger.json");
        var swagger = await documento.Content.ReadAsStringAsync();
        Assert.True(documento.IsSuccessStatusCode,swagger);
        Assert.Contains(ruta, swagger);
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario"));
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync(ruta + "/2026-2?becaId=" + id)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", persona));
        (await http.GetAsync(ruta + "/2026-2")).EnsureSuccessStatusCode();
        MultipartFormDataContent Form(int promedio, bool horas = true)
        {
            var f = new MultipartFormDataContent();
            f.Add(new StringContent("2026-2"), "periodo");
            f.Add(JsonContent.Create(new { promedio, aprobadas = 5, reprobadas = 0, matricula = "Inscrito", valores = horas ? new Dictionary<string, string> { { "Horas", "15" } } : null }), "datos");
            foreach (var nombre in tarde ? new[] { "Notas", "Inscripcion" } : new[] { "notas", "inscripcion" })
            {
                var a = new ByteArrayContent("%PDF-1"u8.ToArray());
                a.Headers.ContentType = new("application/pdf");
                f.Add(a, nombre, nombre + ".pdf");
            }
            return f;
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync(ruta, Form(21))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.PostAsync(ruta, Form(15, false))).StatusCode);
        Assert.Empty(archivos.Rutas);
        Assert.Empty(await db.OutboxMensajes.ToArrayAsync());
        Assert.Empty(await db.Bitacora.ToArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(ruta + "/2025-1")).StatusCode);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE bitacora ADD CONSTRAINT falla_simulada CHECK(false)");
        var fallo = await http.PostAsync(ruta, Form(15));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, fallo.StatusCode);
        Assert.Empty(await db.Set<ReporteFila>().ToListAsync());
        Assert.Empty(await db.OutboxMensajes.ToArrayAsync());
        Assert.Equal(1, archivos.Compensaciones);
        Assert.Empty(await db.Set<EvaluacionFila>().ToListAsync());
        Assert.Empty(await db.Set<ConsecuenciaPropuesta>().ToListAsync());
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE bitacora DROP CONSTRAINT falla_simulada");
        var respuesta = await http.PostAsync(ruta, Form(15));
        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        var acuse = await respuesta.Content.ReadFromJsonAsync<Acuse>();
        Assert.Equal(tarde, acuse!.EntregaTardia);
        if (reglas != null)
        {
            Assert.Equal("Evaluado", acuse.Estado);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await http.PutAsync(ruta + "/" + acuse.ReporteId, Form(16))).StatusCode);
            await VerificarPermanencia(http, scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(), db, id, pid, persona, esperado!);
            return;
        }
        (await http.PutAsync(ruta + "/" + acuse.ReporteId, Form(16))).EnsureSuccessStatusCode();
        Assert.Equal(4, archivos.Rutas.Count);
        Assert.Equal(2, await db.Set<ReporteFila>().CountAsync());
        Assert.Single(await db.Set<ReporteFila>().Where(x => x.EsVigente).ToListAsync());
        Assert.Equal(tarde ? 1 : 0, await db.OutboxMensajes.CountAsync(x => x.Tipo == "ReporteAcademicoTardio"));
        Assert.Equal(2, await db.OutboxMensajes.CountAsync(x => x.Tipo == "ReporteAcademicoRecibido"));
        Assert.Equal(tarde ? 3 : 2, await db.Set<BitacoraFila>().CountAsync());
    }
}
