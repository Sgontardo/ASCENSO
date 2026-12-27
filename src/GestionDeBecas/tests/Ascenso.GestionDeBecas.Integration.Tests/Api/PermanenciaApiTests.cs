using System.Net;
using System.Net.Http.Json;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Microsoft.Extensions.Configuration;
namespace Ascenso.GestionDeBecas.Integration.Tests.Api;
public partial class GestionDeBecasApiTests
{
    [Theory]
    [InlineData("Cumple")]
    [InlineData("LlamadoDeAtencion")]
    [InlineData("Suspension")]
    [InlineData("Revocacion")]
    public Task PermanenciaApi_AlConsultarPermanenciaHu54_DevuelveEvaluacion(string esperado) => VerificarEntrega(false, [
        new("Nota",1,true,true,15),
        new("Reprobadas",1,true,Maximo:1,CampoAcademico:"Reprobadas",Consecuencia:ConsecuenciaDePermanencia.Revocacion),
        new("Horas",1,true,Minimo:esperado=="Cumple" ? 15 : 40,
            Consecuencia:esperado=="Cumple" ? null : Enum.Parse<ConsecuenciaDePermanencia>(esperado))], esperado);

    async Task VerificarPermanencia(HttpClient http, IConfiguration config, GestionDeBecasDbContext db, Guid id, Guid pid, Guid persona, string esperado)
    {
        const string ruta = "/api/seguimiento/mi-beca/permanencia/2026-2";
        var r = (await http.GetFromJsonAsync<MiPermanencia>(ruta))!;
        Assert.Equal("Activa",(await db.Becas.AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(esperado=="Cumple" ? "Cumple" : "NoCumple",r.Resultado);
        Assert.Equal(esperado=="Cumple" ? null : esperado,r.Consecuencia);
        Assert.Equal(esperado is "Suspension" or "Revocacion" ? "Pendiente" : null,r.EstadoPropuesta);
        if (esperado!="Cumple")
        {
            var falta = Assert.Single(r.CondicionesIncumplidas);
            Assert.Equal("15",falta.Obtenido);
            Assert.Contains("40",falta.Esperado);
            Assert.NotEmpty(r.SiguientePaso);
        }
        Assert.Single(await db.Set<EvaluacionFila>().ToListAsync());
        Assert.Equal(esperado=="LlamadoDeAtencion" ? 3 : 2,await db.Bitacora.CountAsync());
        Assert.Equal(await db.Bitacora.CountAsync(),await db.OutboxMensajes.CountAsync(x=>x.Tipo=="RegistroDeBitacora"));
        http.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized,(await http.GetAsync(ruta)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer",EmitirJwt("Becario"));
        Assert.Equal(HttpStatusCode.Forbidden,(await http.GetAsync(ruta+"?becaId="+id)).StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Integracion"));
        Assert.Equal(HttpStatusCode.Forbidden,(await http.GetAsync(ruta)).StatusCode);
        if (esperado=="Cumple")
        {
            var otra = Guid.NewGuid();
            db.Becas.Add(new BecaFila
            {
                Id = otra, OfertaId = Guid.NewGuid(), ProgramaId = Guid.NewGuid(), UniversidadId = Guid.NewGuid(),
                BecarioId = Guid.NewGuid(), PersonaId = persona, PeriodoAcademicoId = pid, PeriodoActual = "2026-2",
                Estado = "Activa", DuracionEnPeriodos = 4, PeriodosCubiertos = 1, MontoAprobadoDelPeriodo = 100
            });
            db.Add(new SeguimientoFila { Id=Guid.NewGuid(), BecaId=otra, PeriodoAcademicoId=pid, Periodo="2026-2", Limite=new(2027,1,1) });
            await db.SaveChangesAsync();
            http.DefaultRequestHeaders.Authorization = new("Bearer",EmitirJwt("Becario",persona));
            Assert.Equal(HttpStatusCode.BadRequest,(await http.GetAsync(ruta)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,(await http.GetAsync(ruta+"?becaId="+otra)).StatusCode);
            Assert.Equal(HttpStatusCode.OK,(await http.GetAsync(ruta+"?becaId="+id)).StatusCode);
        }
        if (esperado!="Suspension") return;
        var registro = await db.Bitacora.SingleAsync(x => x.TipoDeEvento == "PermanenciaIncumplida");
        Assert.Equal("Sistema",registro.ActorRol);
        Assert.Contains("Horas",registro.Datos);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM bitacora WHERE id={registro.Id}"));
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE bitacora SET justificacion='cambio' WHERE id={registro.Id}"));
        var u = db.Becas.Local.Single().UniversidadId;
        config[$"GESTION_BECAS_REPORTES_CLIENTES:{u:D}"] = "universidad-de-prueba";
        http.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Integracion", azp:"universidad-de-prueba"));
        var cert = new ReporteAcademicoCertificado(1,u,13,20,5,2,true,"ref",
            new Dictionary<string,ValorAcademico>{{"Horas",new(Numero:40)}});
        for(int j=0;j<2;j++)
            (await http.PutAsJsonAsync($"/internos/becas/{id}/periodos/{pid}/reporte-certificado",cert)).EnsureSuccessStatusCode();
        Assert.Equal(2,await db.Set<EvaluacionFila>().CountAsync());
        Assert.Single(await db.Set<ConsecuenciaPropuesta>().Where(x=>x.Estado=="NoAplicable").ToListAsync());
        Assert.Single(await db.OutboxMensajes.Where(x=>x.Tipo=="DiscrepanciaDeReporteDetectada").ToListAsync());
        http.DefaultRequestHeaders.Authorization = new("Bearer",EmitirJwt("Becario",persona));
        var nuevo = (await http.GetFromJsonAsync<MiPermanencia>(ruta))!;
        Assert.Equal("Revocacion",nuevo.Consecuencia);
        Assert.Equal("Universidad",nuevo.OrigenReporte);
        Assert.Equal(2,nuevo.CondicionesIncumplidas.Length);
    }
}
