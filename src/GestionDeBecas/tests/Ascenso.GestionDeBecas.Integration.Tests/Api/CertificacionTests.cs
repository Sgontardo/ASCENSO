using NSubstitute;
using System.Net;
using Ascenso.GestionDeBecas.Infrastructure.Universidades;
using Microsoft.Extensions.Configuration;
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
    [Theory]
    [InlineData("Automatica")]
    [InlineData("Agotada")]
    [InlineData("Certificada")]
    [InlineData("Fallo")]
    [InlineData("Invalida")]
    [InlineData("Desconocido")]
    [InlineData("Retiro")]
    public async Task Certificacion_atomica_idempotente(string estado)
    {
        var pid = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var id = Guid.NewGuid();
        var archivos = new ArchivosPrueba();
        var api = Substitute.For<IProveedorEstatusAcademico>();
        var fabrica = Substitute.For<IFabricaDeProveedores>();
        fabrica.Obtener(Arg.Any<Guid>()).Returns(api);
        var identidad = Substitute.For<IIdentificacionAcademica>();
        identidad.Obtener(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns("doc");
        await using var original = await CrearHostAsync(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { id = pid, codigo = "2026-2" }) });
        await using var host = original.WithWebHostBuilder(b => b.ConfigureServices((_, s) =>
        {
            s.AddSingleton<IConfiguracionDelPrograma>(new ProgramaPrueba());
            if (estado is "Automatica" or "Agotada")
            {
                var p = Substitute.For<IConfiguracionDelPrograma>();
                p.Obtener(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(
                    Result.Exito(new ConfiguracionAcademica(0, 10, [], id, true, true)));
                s.AddSingleton(p);
                s.AddSingleton(fabrica);
                s.AddSingleton(identidad);
            }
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
        var caida = Guid.NewGuid();
        if (estado == "Automatica")
        {
            db.Becas.Add(new BecaFila
            {
                Id = Guid.NewGuid(), OfertaId = Guid.NewGuid(), ProgramaId = Guid.NewGuid(),
                UniversidadId = caida, BecarioId = Guid.NewGuid(), PersonaId = Guid.NewGuid(),
                PeriodoAcademicoId = pid, PeriodoActual = "2026-2", Estado = "Activa",
                DuracionEnPeriodos = 4, PeriodosCubiertos = 1, MontoAprobadoDelPeriodo = 100
            });
            api.ObtenerReporte(caida, "doc", "2026-2", Arg.Any<CancellationToken>())
                .Returns(new RespuestaAcademica(EstadoConsulta.Fallo));
        }
        await db.SaveChangesAsync();
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Integracion"));
        var evento = new { eventoId = Guid.NewGuid(), tipo = "PeriodoDeReporteAbierto", contenido = new { periodoAcademicoId = pid, periodo = "2026-2", fechaLimiteDeEntrega = "2099-01-01" } };
        for (int i = 0; i < 2; i++) (await http.PostAsJsonAsync("/internos/eventos", evento)).EnsureSuccessStatusCode();
        Assert.Equal(estado == "Automatica" ? 2 : 1, await db.Set<SeguimientoFila>().CountAsync());
        var documento = await http.GetAsync("/swagger/v1/swagger.json");
        var swagger = await documento.Content.ReadAsStringAsync();
        Assert.True(documento.IsSuccessStatusCode, swagger);
        Assert.Contains(ruta, swagger);
        var u = db.Becas.Local.Single(x => x.Id == id).UniversidadId;
        if (estado == "Agotada")
        {
            api.ObtenerReporte(u, "doc", "2026-2", Arg.Any<CancellationToken>()).Returns(new RespuestaAcademica(EstadoConsulta.Fallo));
            var trabajo = scope.ServiceProvider.GetRequiredService<ProcesoDeConsultasAcademicas>();
            for (var intento = 1; intento <= 3; intento++)
            {
                await trabajo.Ejecutar(default);
                await trabajo.Ejecutar(default);
                var registro = await db.Set<ConsultaUniversitaria>().AsNoTracking().SingleAsync();
                Assert.Equal(intento, registro.Intentos);
                Assert.Equal(intento == 3 ? 1 : 0, await db.OutboxMensajes.CountAsync(x => x.Tipo == "ConsultaAUniversidadFallida"));
                if (intento < 3)
                {
                    Assert.True(registro.Proxima > DateTimeOffset.UtcNow);
                    await db.Set<ConsultaUniversitaria>().ExecuteUpdateAsync(x => x.SetProperty(y => y.Proxima, DateTimeOffset.UtcNow.AddMinutes(-1)));
                }
            }
            await api.Received(3).ObtenerReporte(u, "doc", "2026-2", Arg.Any<CancellationToken>());
            Assert.Empty(await db.Set<ReporteFila>().ToListAsync());
            return;
        }
        if (estado == "Automatica")
        {
            var datos = new DatosAcademicos(8.4m, 4, 0, "Inscrito", new());
            api.ObtenerReporte(u, "doc", "2026-2", Arg.Any<CancellationToken>()).Returns(
                new RespuestaAcademica(EstadoConsulta.Certificada, new(new(1, datos, 10, "ref"))));
            var job = scope.ServiceProvider.GetRequiredService<ProcesoDeConsultasAcademicas>();
            await job.Ejecutar(default);
            await job.Ejecutar(default);
            await api.Received(1).ObtenerReporte(u, "doc", "2026-2", Arg.Any<CancellationToken>());
            await api.Received(1).ObtenerReporte(caida, "doc", "2026-2", Arg.Any<CancellationToken>());
            Assert.Single(await db.Set<ConsultaUniversitaria>().Where(x => x.Estado == "Reintento").ToListAsync());
            Assert.Single(await db.Set<ReporteFila>().ToListAsync());
            Assert.Single(await db.OutboxMensajes.Where(x => x.Tipo == "ProyeccionAcademicaCertificada").ToListAsync());
            return;
        }
        if (estado != "Certificada")
        {
            var proceso = scope.ServiceProvider.GetRequiredService<ProcesoDeConsultasAcademicas>();
            var consulta = await proceso.Reservar(id, pid, default);
            Assert.NotNull(consulta);
            Assert.Null(await proceso.Reservar(id, pid, default));
            var c = new ConfiguracionAcademica(0, 20, [], id, true, true);
            await proceso.Finalizar(consulta!, c, new(Enum.Parse<EstadoConsulta>(estado), null, new string('ñ', 33000)), default);
            if (estado == "Invalida")
                Assert.InRange(System.Text.Encoding.UTF8.GetByteCount((await db.Set<RevisionUniversitaria>().SingleAsync()).Respuesta), 1, 65536);
            Assert.Equal("Activa", (await db.Becas.AsNoTracking().SingleAsync()).Estado);
            Assert.Single(await db.OutboxMensajes.Where(x => x.Tipo == "RegistroDeBitacora").ToListAsync());
            Assert.Equal(estado == "Invalida" ? 1 : 0, await db.Set<RevisionUniversitaria>().CountAsync());
            return;
        }
        scope.ServiceProvider.GetRequiredService<IConfiguration>()[$"GESTION_BECAS_REPORTES_CLIENTES:{u:D}"] = "universidad-de-prueba";
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Integracion", azp: "universidad-de-prueba"));
        var r = new ReporteAcademicoCertificado(1, u, 16, 20, 5, 1, true, "ref", new Dictionary<string, Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ValorAcademico>());
        for (int j = 0; j < 2; j++)
        {

            (await http.PutAsJsonAsync($"/internos/becas/{id}/periodos/{pid}/reporte-certificado", r)).EnsureSuccessStatusCode();
        }
        Assert.Single(await db.Set<ReporteFila>().ToListAsync());
        Assert.Single(await db.OutboxMensajes.Where(x => x.Tipo == "ReporteAcademicoCertificadoPorUniversidad").ToListAsync());
        Assert.Empty(await db.Set<EvaluacionFila>().ToListAsync());
        var registroAuditado = await db.OutboxMensajes.SingleAsync(x => x.Tipo == "RegistroDeBitacora");
        using var json = System.Text.Json.JsonDocument.Parse(registroAuditado.Contenido);
        var actor = json.RootElement.GetProperty("actor");
        Assert.Equal("Sistema", actor.GetProperty("tipo").GetString());
        Assert.Equal($"Universidad {u}", actor.GetProperty("nombre").GetString());
        Assert.Equal("Universidad", actor.GetProperty("rol").GetString());
        Assert.False(actor.TryGetProperty("usuarioId", out _));
        Assert.True(await db.Set<SeguimientoFila>().AnyAsync(x => x.VersionCertificada == 1));
    }
}
