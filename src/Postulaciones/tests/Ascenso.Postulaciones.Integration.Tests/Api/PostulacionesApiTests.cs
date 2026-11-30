using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class PostulacionesApiTests(BaseDeDatosFixture bd)
{
    private static readonly Guid Universidad = ConveniosSimuladoAdapter.UniversidadDemoId;
    private static readonly Guid Carrera = ConveniosSimuladoAdapter.CarreraDemoId;
    private readonly Guid _programa = Guid.NewGuid();
    private readonly Guid _coordinador = Guid.NewGuid();
    private readonly Reloj _reloj = new();
    private readonly Guid _beca = Guid.NewGuid();

    [Fact]
    public async Task PublicaConsultaYEnviaUnaSolaVezConCopiaCifradaYEventos()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: true);
        var ciclo = await PublicarAsync(servidor);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        var perfilId = await RegistrarPerfilAsync(titular);
        using var otro = Cliente(servidor, Guid.NewGuid(), "Postulante");
        await RegistrarPerfilAsync(otro);

        var consulta = await titular.GetFromJsonAsync<JsonElement>($"/convocatorias/{ciclo.Id}");
        Assert.True(consulta.GetProperty("puedePostular").GetBoolean());
        var rutaDeInicio = $"/ciclos/{ciclo.Id}/postulaciones";
        var inicios = await Task.WhenAll(titular.PostAsync(rutaDeInicio, null), titular.PostAsync(rutaDeInicio, null));
        var alta = Assert.Single(inicios, r => r.StatusCode == HttpStatusCode.Created);
        var duplicada = Assert.Single(inicios, r => r.StatusCode == HttpStatusCode.Conflict);
        var borrador = (await alta.Content.ReadFromJsonAsync<PostulacionDto>())!;
        var conflicto = await duplicada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(borrador.Id, conflicto.GetProperty("errores").GetProperty("postulacionId")[0].GetGuid());
        Assert.Equal("No enviada", borrador.EstadoVisible);
        Assert.Equal(new AvanceDocumental(0, 1), borrador.Obligatorios);
        Assert.Equal(_beca, borrador.BecaAcumuladaId);

        var ruta = $"/mis-postulaciones/{borrador.Id}";
        var envio = $"/postulaciones/{borrador.Id}/envio";
        using var coordinador = servidor.CreateClient();
        coordinador.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(
            _coordinador.ToString(), ["Coordinador de programa"], programas: [_programa], segundoFactor: true));
        var rutaPerfil = $"/postulantes/{perfilId}";
        var perfilEnPreparacion = await coordinador.GetFromJsonAsync<JsonElement>(rutaPerfil);
        Assert.Equal(JsonValueKind.Null, perfilEnPreparacion.GetProperty("ingresoFamiliar").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.GetAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.PostAsync(envio, null)).StatusCode);

        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var obligatorio = Assert.Single(borrador.Documentos, d => d.Obligatorio);
        db.VersionesDeDocumento.Add(new VersionDeDocumentoRegistro
        {
            Id = Guid.NewGuid(), DocumentoId = obligatorio.Id, Numero = 1, ReferenciaArchivo = "prueba/anterior.pdf",
            CargadaEn = _reloj.AhoraUtc, Vigente = false
        });
        await db.SaveChangesAsync();
        var incompleta = await titular.PostAsync(envio, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, incompleta.StatusCode);
        Assert.Equal("ConstanciaAcademica", (await incompleta.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("errores").GetProperty("documentosFaltantes")[0].GetString());
        db.VersionesDeDocumento.Add(new VersionDeDocumentoRegistro
        {
            Id = Guid.NewGuid(), DocumentoId = obligatorio.Id, Numero = 2, ReferenciaArchivo = "prueba/constancia.pdf",
            CargadaEn = _reloj.AhoraUtc, Vigente = true
        });
        await db.SaveChangesAsync();
        Assert.Equal(new AvanceDocumental(1, 1), (await titular.GetFromJsonAsync<PostulacionDto>(ruta))!.Obligatorios);

        await db.Postulantes.Where(p => p.Id == perfilId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CarreraId, Guid.NewGuid()));
        var inelegible = await titular.PostAsync(envio, null);
        Assert.Equal("Postulacion.NoElegible", (await inelegible.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        await db.Postulantes.Where(p => p.Id == perfilId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CarreraId, Carrera));

        _reloj.AhoraUtc = ciclo.Cierre;
        var fueraDeVentana = await titular.PostAsync(envio, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fueraDeVentana.StatusCode);
        Assert.Contains("El ciclo cerró el", (await fueraDeVentana.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mensaje").GetString());
        _reloj.AhoraUtc = ciclo.Apertura;
        var envios = await Task.WhenAll(titular.PostAsync(envio, null), titular.PostAsync(envio, null));
        var aceptado = Assert.Single(envios, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(envios, r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        var recibida = (await aceptado.Content.ReadFromJsonAsync<PostulacionDto>())!;
        Assert.Equal("Recibida", recibida.Estado);
        Assert.Matches("^POS-2038-[0-9]{6}$", recibida.Numero!);
        Assert.Equal(_reloj.AhoraUtc, recibida.RecibidaEn);
        Assert.Equal(_beca, recibida.BecaAcumuladaId);
        Assert.Equal(HttpStatusCode.Conflict, (await titular.PostAsync(rutaDeInicio, null)).StatusCode);
        var perfilTrasEnvio = await coordinador.GetFromJsonAsync<JsonElement>(rutaPerfil);
        Assert.Equal(609.25m, perfilTrasEnvio.GetProperty("ingresoFamiliar").GetDecimal());

        await db.Postulantes.Where(p => p.Id == perfilId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CarreraId, Guid.NewGuid()));
        var cifrada = await db.CopiasDePerfil.SingleAsync(c => c.PostulacionId == borrador.Id);
        Assert.StartsWith("v1.", cifrada.CopiaCifrada);
        var cifrador = alcance.ServiceProvider.GetRequiredService<ICifradorDeDatos>();
        using var copia = JsonDocument.Parse(cifrador.Descifrar(cifrada.CopiaCifrada));
        Assert.Equal(Carrera, copia.RootElement.GetProperty("carreraId").GetGuid());
        Assert.Equal(609.25m, copia.RootElement.GetProperty("ingresoFamiliar").GetDecimal());
        Assert.Equal(1, await db.Postulaciones.CountAsync(p => p.CicloId == ciclo.Id));
        Assert.Equal(1, await db.CambiosDePostulacion.CountAsync(p => p.PostulacionId == borrador.Id));
        Assert.Equal(1, await db.Outbox.CountAsync(m => m.ProgramaId == _programa && m.Nombre == "PostulacionIniciada"));
        var evento = await db.Outbox.SingleAsync(m => m.ProgramaId == _programa && m.Nombre == "PostulacionRecibida");
        using var datos = JsonDocument.Parse(evento.DatosJson);
        Assert.Equal(recibida.Numero, datos.RootElement.GetProperty("numero").GetString());
        Assert.Equal("Beca HU-05", datos.RootElement.GetProperty("nombrePrograma").GetString());
        Assert.True(datos.RootElement.TryGetProperty("proximoPaso", out _));
        Assert.False(datos.RootElement.TryGetProperty("ingresoFamiliar", out _));
        Assert.Equal(1, await db.Bitacora.CountAsync(m => m.EntidadId == borrador.Id && m.Evento == evento.Nombre));
    }

    [Fact]
    public async Task BloqueaPorBecaDelMismoPeriodoYRespetaElInstanteDeCierreSinPlanificador()
    {
        using var api = new ApiDePrueba(bd);
        using var servidor = Preparar(api, acumula: false);
        var ciclo = await PublicarAsync(servidor, inmediata: false);
        using var titular = Cliente(servidor, Guid.NewGuid(), "Postulante");
        var ruta = $"/ciclos/{ciclo.Id}/postulaciones";
        var sinPerfil = await titular.PostAsync(ruta, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sinPerfil.StatusCode);
        Assert.Equal("Postulacion.RequierePerfil",
            (await sinPerfil.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());

        var perfilId = await RegistrarPerfilAsync(titular);
        var futura = await titular.PostAsync(ruta, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, futura.StatusCode);
        Assert.Contains("El ciclo abre el", await futura.Content.ReadAsStringAsync());

        _reloj.AhoraUtc = ciclo.Apertura;
        var bloqueada = await titular.PostAsync(ruta, null);
        Assert.Equal("DobleBeneficio.Bloqueado", (await bloqueada.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
        await using var alcance = servidor.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        Assert.Equal(1, await db.Bitacora.CountAsync(m => m.EntidadId == perfilId && m.Evento == "PostulacionBloqueadaPorDobleBeneficio"));

        _reloj.AhoraUtc = ciclo.Cierre;
        var vencida = await titular.PostAsync(ruta, null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, vencida.StatusCode);
        Assert.Contains("El ciclo cerró el", (await vencida.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mensaje").GetString());
        Assert.False(await db.Postulaciones.AnyAsync(p => p.CicloId == ciclo.Id));
    }

    private WebApplicationFactory<Program> Preparar(ApiDePrueba api, bool acumula) =>
        api.WithWebHostBuilder(builder => builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<IReloj>(_reloj);
            s.AddSingleton<IProgramasParaCiclos>(new ProgramaDeCiclo(_programa, _coordinador));
            s.AddSingleton<IProgramas>(new ProgramaDobleBeneficio(acumula));
            s.AddSingleton<IHistorialDeBecas>(new Historial(_beca));
        }));

    private async Task<CicloDetalleDto> PublicarAsync(WebApplicationFactory<Program> api, bool inmediata = true)
    {
        using var coordinador = Cliente(api, _coordinador, "Coordinador de programa");
        var respuesta = await coordinador.PostAsJsonAsync($"/programas/{_programa}/ciclos", new DatosDeCiclo(
            PeriodosParaCiclosSimulado.PeriodoId, _reloj.AhoraUtc.AddHours(1), _reloj.AhoraUtc.AddDays(1),
            _reloj.AhoraUtc.AddDays(2), 3, null, null, [new("ConstanciaAcademica", true), new("Referencia", false)], inmediata));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<CicloDetalleDto>())!;
    }

    private static HttpClient Cliente(WebApplicationFactory<Program> api, Guid cuenta, string rol)
    {
        var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(cuenta.ToString(), [rol], segundoFactor: true));
        return cliente;
    }

    private static async Task<Guid> RegistrarPerfilAsync(HttpClient cliente)
    {
        var registro = await cliente.PostAsJsonAsync("/perfil", new
        {
            tipoIdentificacion = "V", numeroIdentificacion = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray()).ToString(),
            correo = "hu05@correo.com", telefono = "04121234567", direccion = "Dirección de prueba",
            universidadId = Universidad, carreraId = Carrera, condicionAcademica = "Matriculado", ingresoFamiliar = 609.25m, integrantes = 2
        });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        return (await registro.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private sealed class Reloj : IReloj
    {
        public DateTimeOffset AhoraUtc { get; set; } = new(2038, 4, 1, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class ProgramaDeCiclo(Guid programa, Guid coordinador) : IProgramasParaCiclos
    {
        public Task<ProgramaParaCiclo?> ObtenerAsync(Guid id, CancellationToken ct) => Task.FromResult<ProgramaParaCiclo?>(
            id == programa ? new(id, coordinador, "Vigente", 6, 6, 0, 0,
                new([Universidad], [Carrera], "Parcial", "4 periodos", [new(Universidad, [Carrera])], NombrePrograma: "Beca HU-05")) : null);
    }

    private sealed class ProgramaDobleBeneficio(bool acumula) : IProgramas
    {
        public Task<ProgramaResumenDto?> ObtenerProgramaAsync(Guid programaId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ProgramaResumenDto?>(new(programaId, "Beca HU-05", TipoCobertura.Parcial, acumula, "Vigente"));
    }

    private sealed class Historial(Guid beca) : IHistorialDeBecas
    {
        public Task<IReadOnlyList<BecaExistente>> BecasPorIdentificacionAsync(Identificacion identificacion,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<BecaExistente>>(
            [new(beca, Guid.NewGuid(), "Otra beca", "2026-1", TipoCobertura.Parcial, EstadoBeca.Activa, PeriodosParaCiclosSimulado.PeriodoId)]);
    }
}
