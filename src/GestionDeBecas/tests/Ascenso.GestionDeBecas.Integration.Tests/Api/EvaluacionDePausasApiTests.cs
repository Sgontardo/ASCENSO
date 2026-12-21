using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Pausas;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

public partial class GestionDeBecasApiTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Evaluacion_autorizada_privada_y_serializada(bool aprobar)
    {
        const string ruta = "/api/seguimiento/pausas";
        var actor = Guid.NewGuid();
        var acceso = Substitute.For<IAccesoAPausas>();
        var lector = Substitute.For<ILectorDeJustificante>();
        lector.Leer(default!, default).ReturnsForAnyArgs(Result.Exito(new Constancia("justificante","justificante.pdf","application/pdf","%PDF-1.7"u8.ToArray())));
        acceso.VerificarAsync(default, default, default, default).ReturnsForAnyArgs(Result.Exito());
        acceso.VerificarVisibilidadAsync(default, default, default, default).ReturnsForAnyArgs(Result.Exito());
        var conflicto = true;
        acceso.Conflicto(default, default, default).ReturnsForAnyArgs(_ => Result.Exito(conflicto));
        await using var fabrica = await CrearHostAsync();
        await using var host = fabrica.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.AddSingleton(acceso);
            s.AddSingleton(lector);
        }));
        using var http = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<GestionDeBecasDbContext>();
        var id = Guid.NewGuid();
        var titular = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        var alta = await sp.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(Guid.NewGuid(), id,
            Guid.NewGuid(), Guid.NewGuid(), titular, null, Guid.NewGuid(), Guid.NewGuid(), periodo,
            "2026-1", 1200m, "USD", 4, false));
        Assert.True(alta.EsExito);
        var ahora = sp.GetRequiredService<Ascenso.GestionDeBecas.Application.Abstracciones.IReloj>().Ahora;
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(ahora, sp.GetRequiredService<TimeZoneInfo>()).Date);
        var solicitud = Guid.NewGuid();
        db.Add(new SolicitudDePausa(solicitud, id, periodo, "privado", hoy, hoy.AddDays(3),
            "becas/secreto.pdf", 30, actor, false, titular, ahora.ToUniversalTime()));
        await db.SaveChangesAsync();
        var url = ruta + "/" + solicitud;
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Coordinador", actor));
        Assert.Equal(403, (int)(await http.GetAsync(ruta)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Coordinador", actor, otp: true));
        Assert.Empty(await http.GetFromJsonAsync<JsonElement[]>(ruta) ?? throw new Exception());
        Assert.Equal(403, (int)(await http.GetAsync(url + "/justificante")).StatusCode);
        Assert.Equal(403, (int)(await http.PostAsync(url + "/aprobar", null)).StatusCode);
        Assert.Equal(403, (int)(await http.PostAsJsonAsync(url + "/rechazar", new { motivo = "No" })).StatusCode);
        conflicto = false;
        var item = Assert.Single((await http.GetFromJsonAsync<JsonElement[]>(ruta))!);
        Assert.DoesNotContain("secreto", item.ToString());
        Assert.False(item.GetProperty("detalleFinancieroDisponible").GetBoolean());
        var doc = await http.GetAsync(url + "/justificante");
        Assert.True(doc.Headers.CacheControl?.NoStore);
        Assert.Equal("%PDF-1.7", await doc.Content.ReadAsStringAsync());
        Assert.Equal(400, (int)(await http.PostAsJsonAsync(url + "/rechazar", new { motivo = " " })).StatusCode);
        Task<HttpResponseMessage> Decidir() => aprobar ? http.PostAsync(url + "/aprobar", null)
            : http.PostAsJsonAsync(url + "/rechazar", new { motivo = "Incompleta" });
        var respuestas = await Task.WhenAll(Decidir(), Decidir());
        Assert.Equal(new[] {200,409}, respuestas.Select(r => (int)r.StatusCode).Order());
        Assert.Equal(aprobar ? "Suspendida" : "Activa", await db.Becas.Select(x => x.Estado).SingleAsync());
        var mensajes = await db.OutboxMensajes.AsNoTracking().ToListAsync();
        Assert.DoesNotContain(mensajes, m => m.Contenido.Contains("privado") || m.Contenido.Contains("secreto"));
        var tipo = aprobar ? "PausaAprobada" : "PausaRechazada";
        Assert.Single(mensajes.Where(m => m.Tipo == tipo));
        Assert.Contains(mensajes, m => m.Tipo == "RegistroDeBitacora" && m.Contenido.Contains(tipo));
        if (!aprobar) return;
        var e = JsonSerializer.Deserialize<JsonElement>(mensajes.Single(m => m.Tipo == "BecaSuspendida").Contenido);
        Assert.Equal("PausaSolicitada", e.GetProperty("tipo").GetString());
        Assert.False(e.GetProperty("revisionIndefinida").GetBoolean());
        Assert.Equal(hoy.AddDays(3), e.GetProperty("fechaDeRevision").Deserialize<DateOnly>());
        Assert.True(e.GetProperty("versionDeEstado").GetInt64() > e.GetProperty("versionFinancieraAnterior").GetInt64());
    }
}
