using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Application.Pausas;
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
    [Fact]
    public async Task LineaDeTiempo_autoriza_y_recupera_version_exacta_sin_escribir()
    {
        const string lista = "/api/seguimiento/mi-beca";
        const string ruta = lista + "/linea-de-tiempo";
        var titular = Guid.NewGuid();
        var personal = Guid.NewGuid();
        var acceso = Substitute.For<IContextoDePersonal>();
        var lector = Substitute.For<ILectorDeJustificante>();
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
        var periodo = Guid.NewGuid();
        async Task Alta(Guid id)
        {
            var alta = await sp.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(Guid.NewGuid(), id,
                Guid.NewGuid(), Guid.NewGuid(), titular, null, Guid.NewGuid(), Guid.NewGuid(), periodo,
                "2026-1", 1200m, "USD", 4, false));
            Assert.True(alta.EsExito);
        }
        Assert.Equal(401, (int)(await http.GetAsync(ruta)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", titular));
        Assert.Empty((await http.GetFromJsonAsync<JsonElement[]>(lista))!);
        Assert.Equal(404, (int)(await http.GetAsync(ruta)).StatusCode);
        var id = Guid.NewGuid();
        await Alta(id);
        var seg = Guid.NewGuid();
        var reporte = Guid.NewGuid();
        var pausa = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var fecha = DateOnly.FromDateTime(ahora.Date);
        db.Add(new SeguimientoFila { Id = seg, BecaId = id, PeriodoAcademicoId = periodo, Periodo = "2026-1", Limite = fecha });
        var archivo = $"becas/{id}/periodos/{periodo}/{Guid.NewGuid():N}.pdf";
        var medico = $"becas/{id}/periodos/{periodo}/pausas/{pausa}/justificante.pdf";
        lector.Leer(archivo, Arg.Any<CancellationToken>()).Returns(Result.Exito(new Constancia("campo","archivo.pdf","application/pdf","%PDF-1"u8.ToArray())));
        lector.Leer(medico, Arg.Any<CancellationToken>()).Returns(Result.Exito(new Constancia("campo","archivo.pdf","application/pdf","%PDF-2"u8.ToArray())));
        db.Add(new ReporteFila { Id = reporte, SeguimientoId = seg, Version = 1, EsVigente = false,
            Datos = JsonSerializer.Serialize(new { Constancias = new { notas = archivo } }) });
        db.Add(new ReporteFila { Id = Guid.NewGuid(), SeguimientoId = seg, Version = 2, EsVigente = true, Datos = "{}" });
        db.Add(new SolicitudDePausa(pausa, id, periodo, "privado", fecha, fecha.AddDays(2), medico, 30,
            personal, false, titular, ahora, EstadoSolicitudDePausa.Aprobada));
        void Evento(Guid agregado, string tipo, object datos, int orden) => db.Bitacora.Add(new BitacoraFila
        {
            Id=Guid.NewGuid(), EventoId=Guid.NewGuid(), AgregadoId=agregado, TipoDeEvento=tipo,
            ActorId=personal, ActorRol="Coordinador", Justificacion="Interna", OcurridoEn=ahora.AddDays(orden),
            RegistradoEn=ahora, Datos=JsonSerializer.Serialize(datos)
        });
        Evento(seg,"ReporteAcademicoRecibido",new { becaId=id, reporteId=reporte, version=1 },1);
        Evento(id,"PausaAprobada",new { solicitudId=pausa },2);
        Evento(id,"BecaSuspendida",new { motivo="Revisión", accionEsperada="Entregar constancia" },3);
        Evento(id,"BecaReactivada",new { periodoVigente="2026-2" },4);
        await db.SaveChangesAsync();
        var antes = (await db.Bitacora.CountAsync(), await db.OutboxMensajes.CountAsync());
        var respuesta = await http.GetAsync(ruta);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(json.GetProperty("vistaParcial").GetBoolean());
        Assert.DoesNotContain("Interna",json.ToString());
        Assert.DoesNotContain("privado",json.ToString());
        Assert.DoesNotContain(archivo,json.ToString());
        var hitos = json.GetProperty("hitos").EnumerateArray().ToArray();
        Assert.Equal(new[] {"BecaOtorgada","BecaActivada","ReporteAcademicoRecibido","PausaAprobada","BecaSuspendida","BecaReactivada"},
            hitos.Select(x=>x.GetProperty("tipo").GetString()));
        string Enlace(JsonElement h) => h.GetProperty("documentos")[0].GetProperty("enlace").GetString()!;
        var enlace = Enlace(hitos[2]);
        Assert.Equal("%PDF-1", await http.GetStringAsync(enlace));
        Assert.Equal("%PDF-2", await http.GetStringAsync(Enlace(hitos[3])));
        Assert.Equal(403,(int)(await http.GetAsync(enlace.Replace(hitos[2].GetProperty("eventoId").GetString()!, Guid.NewGuid().ToString()))).StatusCode);
        var filtrada = await http.GetFromJsonAsync<JsonElement>(ruta+"?periodo=2026-2");
        Assert.Equal(1,filtrada.GetProperty("hitos").GetArrayLength());
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", Guid.NewGuid()));
        foreach (var destino in new[]{ruta+"?becaId="+id,ruta+"?becaId="+Guid.NewGuid(),enlace})
            Assert.Equal(403,(int)(await http.GetAsync(destino)).StatusCode);
        var fundacion = $"/api/seguimiento/becas/{id}/linea-de-tiempo";
        foreach (var rol in new[]{"Coordinador","Direccion","AdministradorFinanciero"})
        {
            acceso.Obtener(personal, rol, Arg.Any<CancellationToken>()).Returns(Result.Exito(
                new ContextoPersonal(personal,"Interno",true,rol,"Todos",[],[],[])));
            http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt(rol,personal));
            Assert.Equal(403,(int)(await http.GetAsync(fundacion)).StatusCode);
            http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt(rol,personal,otp:true));
            var vista = await http.GetFromJsonAsync<JsonElement>(fundacion);
            Assert.Contains("Interna",vista.ToString());
            var docs = vista.GetProperty("hitos")[3].GetProperty("documentos");
            Assert.Equal(rol=="Coordinador"?1:0,docs.GetArrayLength());
            var medicoUrl = Enlace(hitos[3]).Split('?')[0].Replace(ruta,fundacion);
            Assert.Equal(rol=="Coordinador"?200:403,(int)(await http.GetAsync(medicoUrl)).StatusCode);
        }
        Assert.Equal(antes,(await db.Bitacora.CountAsync(),await db.OutboxMensajes.CountAsync()));
        await Alta(Guid.NewGuid());
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", titular));
        Assert.Equal(400,(int)(await http.GetAsync(ruta)).StatusCode);
        Assert.Equal(2,(await http.GetFromJsonAsync<JsonElement[]>(lista))!.Length);
        Assert.Equal(200,(int)(await http.GetAsync(ruta+"?becaId="+id)).StatusCode);
    }
}
