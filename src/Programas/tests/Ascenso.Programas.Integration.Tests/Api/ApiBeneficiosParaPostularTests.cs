using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ApiBeneficiosParaPostularTests(ApiDePrueba api) : IClassFixture<ApiDePrueba>
{
    [Fact]
    public async Task HU02ExponeLaConfiguracionYLosBeneficiosVigentesSoloAlServicio()
    {
        var universidad = await api.RegistrarUniversidadAsync();
        var programa = await api.RegistrarProgramaVigenteAsync(5_000m, 3, null, true, universidad);
        var numero = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0).ToString(CultureInfo.InvariantCulture);
        var identificacion = $"v-{numero}";
        var periodo = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var beca = Beca(identificacion, "Suspendida");
        var oferta = Oferta(ahora);
        var vencida = Oferta(ahora.AddDays(-30));

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
            db.HistorialBecas.AddRange(beca, Beca(identificacion, "Revocada"), Beca($"E-{numero}", "Activa"));
            db.HistorialPostulaciones.AddRange(Postulacion(oferta), Postulacion(vencida));
            db.Ofertas.AddRange(oferta, vencida);
            await db.SaveChangesAsync();
        }

        using var integracion = api.Cliente("Integracion", con2FA: false);
        using var persona = api.Cliente("Postulante", con2FA: false);
        const string ruta = "/api/programas/beneficios-para-postular";
        var consulta = new { identificacion = $"V{numero}" };

        using var accesoPersona = await persona.PostAsJsonAsync(ruta, consulta);
        accesoPersona.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var accesoServicio = await integracion.PostAsJsonAsync(ruta, consulta);
        accesoServicio.StatusCode.Should().Be(HttpStatusCode.OK, await accesoServicio.Content.ReadAsStringAsync());
        var beneficios = await accesoServicio.Content.ReadFromJsonAsync<JsonElement>();
        beneficios.EnumerateArray().Select(b => (
            b.GetProperty("becaId").GetGuid(),
            b.GetProperty("periodoAcademicoId").GetGuid(),
            b.GetProperty("estado").GetString())).Should()
            .BeEquivalentTo(new[] { (beca.BecaId, periodo, "Suspendida"), (oferta.Id, periodo, "Otorgada") });

        var configuracion = await integracion.GetFromJsonAsync<JsonElement>(
            $"/api/programas/{programa.Id}/configuracion-para-postular");
        configuracion.GetProperty("permiteAcumulacion").GetBoolean().Should().BeTrue();
        configuracion.GetProperty("esCompleta").GetBoolean().Should().BeTrue();

        HistorialBecaFila Beca(string documento, string estado) => new()
        {
            BecaId = Guid.NewGuid(), PostulanteId = Guid.NewGuid(), Identificacion = documento,
            ProgramaId = programa.Id, PeriodoAcademicoId = periodo, Cobertura = "Total",
            EsCompleta = true, Estado = estado, OtorgadaEn = ahora, ActualizadaEn = ahora
        };

        OfertaDeBeca Oferta(DateTimeOffset emitidaEn) => OfertaDeBeca.Emitir(Guid.NewGuid(),
            new DatosDeOferta(Guid.NewGuid(), Guid.NewGuid(), programa.Id, Guid.NewGuid(), universidad.Id,
                universidad.Carreras["Ingeniería Informática"], periodo, OrigenDeOferta.Ranking),
            TipoCobertura.Total, 1_000m, Dinero.Crear(1_000m).Valor, 2, [], false, 10,
            ReferenciaDeArchivo.Crear("cartas/prueba-hu02.pdf", "application/pdf", 100).Valor,
            Guid.NewGuid(), emitidaEn).Valor;

        HistorialPostulacionFila Postulacion(OfertaDeBeca emitida) => new()
        {
            PostulacionId = emitida.PostulacionId, PostulanteId = emitida.PostulanteId,
            Identificacion = identificacion, ProgramaId = programa.Id, CicloId = emitida.CicloId,
            PeriodoAcademicoId = periodo, Estado = "Otorgada", RecibidaEn = ahora, ActualizadaEn = ahora
        };
    }
}
