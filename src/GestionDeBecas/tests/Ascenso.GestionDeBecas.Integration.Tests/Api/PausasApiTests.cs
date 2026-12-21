using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

public partial class GestionDeBecasApiTests
{
    [Fact]
    public async Task Pausas_del_titular_con_concurrencia_privacidad_y_caida_de_programas()
    {
        const string ruta = "/api/seguimiento/mi-beca/pausas";
        var titular = Guid.NewGuid();
        var coordinador = Guid.NewGuid();
        var programa = Substitute.For<IConfiguracionDelPrograma>();
        int? maximo = 122;
        programa.Obtener(default, default, default).ReturnsForAnyArgs(_ => Result.Exito(
            new ConfiguracionAcademica(0, 20, [], coordinador, DuracionMaximaDePausaEnDias: maximo)));
        var archivos = Substitute.For<IAlmacenDeArchivos>();
        await using var fabrica = await CrearHostAsync();
        await using var host = fabrica.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.AddSingleton(programa);
            s.AddSingleton(archivos);
        }));
        using var http = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<GestionDeBecasDbContext>();
        var id = Guid.NewGuid();
        async Task Alta(Guid beca)
        {
            var r = await sp.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(Guid.NewGuid(), beca,
                Guid.NewGuid(), Guid.NewGuid(), titular, null, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                "2026-1", 1200m, "USD", 4, false));
            Assert.True(r.EsExito);
        }
        await Alta(id);
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(sp.GetRequiredService<Ascenso.GestionDeBecas.Application.Abstracciones.IReloj>().Ahora,
            sp.GetRequiredService<TimeZoneInfo>()).DateTime);
        async Task<int> Pedir(int dias, string? contenido = "%PDF-1.7")
        {
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent("diagnostico privado"), "motivo");
            form.Add(new StringContent(hoy.ToString("yyyy-MM-dd")), "inicio");
            form.Add(new StringContent(hoy.AddDays(dias-1).ToString("yyyy-MM-dd")), "fin");
            if (contenido != null)
            {
                var archivo = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(contenido));
                archivo.Headers.ContentType = new("application/pdf");
                form.Add(archivo, "justificante", "secreto.pdf");
            }
            return (int)(await http.PostAsync(ruta, form)).StatusCode;
        }
        Assert.Equal(401, (int)(await http.GetAsync(ruta)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Coordinador", titular));
        Assert.Equal(403, (int)(await http.GetAsync(ruta)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", titular));
        Assert.Equal(400, await Pedir(2, null));
        Assert.Equal(400, await Pedir(2, "falso"));
        Assert.Equal(400, await Pedir(123));
        maximo = null;
        Assert.Equal(503, await Pedir(2));
        maximo = 122;
        var respuestas = await Task.WhenAll(Pedir(122), Pedir(122));
        Assert.Equal(new[] {201,409}, respuestas.Order().ToArray());
        await archivos.Received().Subir(Arg.Is<string>(x => x.StartsWith($"becas/{id}/periodos/") && !x.Contains("secreto")),
            Arg.Any<Constancia>(), Arg.Any<CancellationToken>());
        maximo = null;
        var consulta = await http.GetFromJsonAsync<JsonElement>(ruta);
        Assert.Equal(JsonValueKind.Null, consulta.GetProperty("duracionMaximaDePausaEnDias").ValueKind);
        var solicitud = consulta.GetProperty("solicitudes")[0];
        Assert.Equal("Pendiente", solicitud.GetProperty("estado").GetString());
        var retiro = ruta + "/" + solicitud.GetProperty("solicitudId").GetGuid();
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", Guid.NewGuid()));
        Assert.Equal(404, (int)(await http.GetAsync(ruta + "?becaId=" + id)).StatusCode);
        Assert.Equal(404, (int)(await http.DeleteAsync(retiro)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", titular));
        Assert.Equal(204, (int)(await http.DeleteAsync(retiro)).StatusCode);
        Assert.Equal(409, (int)(await http.DeleteAsync(retiro)).StatusCode);
        Assert.Equal("Activa", await db.Becas.Select(x => x.Estado).SingleAsync());
        foreach (var tipo in new[] {"PausaSolicitada","SolicitudDePausaRetirada"})
        {
            var evento = await db.OutboxMensajes.SingleAsync(x => x.Tipo == tipo);
            var json = JsonSerializer.Deserialize<JsonElement>(evento.Contenido);
            Assert.Equal(coordinador, json.GetProperty("coordinadorId").GetGuid());
            if (tipo == "PausaSolicitada") Assert.True(json.GetProperty("urgente").GetBoolean());
            var registro = await db.Bitacora.SingleAsync(x => x.EventoId == evento.Id);
            Assert.Equal(titular, registro.ActorId);
            var auditorias = await db.OutboxMensajes.Where(x => x.Tipo == "RegistroDeBitacora").Select(x => x.Contenido).ToListAsync();
            Assert.Contains(auditorias, x => x.Contains(evento.Id.ToString()));
            foreach (var texto in auditorias.Append(evento.Contenido))
            {
                Assert.DoesNotContain("diagnostico", texto);
                Assert.DoesNotContain(".pdf", texto);
                Assert.DoesNotContain("justificante", texto);
            }
        }
        await Alta(Guid.NewGuid());
        Assert.Equal(400, (int)(await http.GetAsync(ruta)).StatusCode);
        Assert.Equal(200, (int)(await http.GetAsync(ruta + "?becaId=" + id)).StatusCode);
    }
}
