using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Evaluacion.Application.Evaluaciones.UsuarioDesactivado;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// CA-75.5 por HTTP: POST /internos/eventos consume UsuarioDesactivado desde Administración, desactiva al usuario en
/// todos sus comités activos, libera la jefatura, anula las evaluaciones pendientes y conserva las Enviada; es
/// idempotente por eventoId y exige JWT Integracion/ServicioInterno o Coordinador con 2FA.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class UsuarioDesactivadoApiTests : IDisposable
{
    private const string Ruta = "/internos/eventos";
    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly UsuarioId _usuario = UsuarioId.Nuevo();

    public UsuarioDesactivadoApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
    }

    public void Dispose() => _api.Dispose();

    private async Task<(ProgramaId ProgramaA, ProgramaId ProgramaB, EvaluacionId Asignada, EvaluacionId EnBorrador,
        EvaluacionId Enviada)> Sembrar()
    {
        var programaA = ProgramaId.Nuevo();
        var programaB = ProgramaId.Nuevo();
        var otro = new MiembroCandidato(UsuarioId.Nuevo(), "Colega del comité", TipoDeMiembro.Interno);
        var ahora = DateTimeOffset.UtcNow;

        var comiteA = ComiteEvaluador.Conformar(programaA);
        comiteA.AgregarMiembro(new MiembroCandidato(_usuario, "Evaluador Desactivado", TipoDeMiembro.Interno), ahora);
        comiteA.AgregarMiembro(otro, ahora);
        comiteA.DesignarJefatura(_usuario, ahora);
        comiteA.LimpiarEventos();

        var comiteB = ComiteEvaluador.Conformar(programaB);
        comiteB.AgregarMiembro(new MiembroCandidato(_usuario, "Evaluador Desactivado", TipoDeMiembro.Interno), ahora);
        comiteB.AgregarMiembro(otro, ahora);
        comiteB.LimpiarEventos();

        var asignada = Evaluacion.Restaurar(EvaluacionId.Nuevo(), CicloId.Nuevo(), programaA,
            PostulacionId.Nuevo(), _usuario, EstadoEvaluacion.Asignada, PostulanteId.Nuevo());
        var enBorrador = Evaluacion.Restaurar(EvaluacionId.Nuevo(), CicloId.Nuevo(), programaB,
            PostulacionId.Nuevo(), _usuario, EstadoEvaluacion.EnBorrador, PostulanteId.Nuevo());
        var enviada = Evaluacion.Restaurar(EvaluacionId.Nuevo(), CicloId.Nuevo(), programaA,
            PostulacionId.Nuevo(), _usuario, EstadoEvaluacion.Enviada, PostulanteId.Nuevo());

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        db.Comites.AddRange(comiteA, comiteB);
        db.Evaluaciones.AddRange(asignada, enBorrador, enviada);
        await db.SaveChangesAsync();
        return (programaA, programaB, asignada.Id, enBorrador.Id, enviada.Id);
    }

    private static string TokenDeServicio() =>
        ApiDePrueba.Token(UsuarioId.Nuevo(), ["ServicioInterno"], Array.Empty<ProgramaId>(), conSegundoFactor: false);

    [Fact]
    public async Task CA_75_5_DesactivaEnDosComites_AnulaPendientes_ConservaEnviada_YEsIdempotente()
    {
        var (programaA, programaB, asignada, enBorrador, enviada) = await Sembrar();
        var eventoId = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var cliente = _api.ConToken(TokenDeServicio());
        var sobre = new
        {
            eventoId,
            tipo = "UsuarioDesactivado",
            origen = "Ascenso.Administracion",
            ocurridoEn = ahora,
            correlacion = "corr-desactivado",
            contenido = new { usuarioId = _usuario.Valor.ToString(), motivo = "Baja definitiva", ocurridoEn = ahora }
        };

        var respuesta = await cliente.PostAsJsonAsync(Ruta, sobre);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = (await respuesta.Content.ReadFromJsonAsync<UsuarioDesactivadoProcesadoDto>())!;
        dto.YaProcesado.Should().BeFalse();
        dto.ComitesDesactivados.Should().Be(2);
        dto.EvaluacionesAnuladas.Should().Be(2);

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            var comites = await db.Comites.AsNoTracking()
                .Where(c => c.ProgramaId == programaA || c.ProgramaId == programaB).ToListAsync();
            comites.Should().HaveCount(2);
            comites.SelectMany(c => c.Miembros).Where(m => m.UsuarioId == _usuario)
                .Should().OnlyContain(m => !m.EstaActivo);
            comites.Single(c => c.ProgramaId == programaA).JefaturaId.Should().BeNull();

            var evaluaciones = await db.Evaluaciones.AsNoTracking()
                .Where(e => e.Id == asignada || e.Id == enBorrador || e.Id == enviada).ToListAsync();
            var anuladaAsignada = evaluaciones.Single(e => e.Id == asignada);
            anuladaAsignada.Estado.Should().Be(EstadoEvaluacion.Anulada);
            anuladaAsignada.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.MiembroDesactivado);
            var anuladaBorrador = evaluaciones.Single(e => e.Id == enBorrador);
            anuladaBorrador.Estado.Should().Be(EstadoEvaluacion.Anulada);
            anuladaBorrador.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.MiembroDesactivado);
            evaluaciones.Single(e => e.Id == enviada).Estado.Should().Be(EstadoEvaluacion.Enviada);

            var bitacora = await db.Bitacora.AsNoTracking()
                .Where(b => b.ProgramaId == programaA.Valor || b.ProgramaId == programaB.Valor).ToListAsync();
            bitacora.Count(b => b.Evento == nameof(EvaluacionAnulada)).Should().Be(2);
            bitacora.Count(b => b.Evento == nameof(MiembroDesactivadoDelComite)).Should().Be(2);
            var idsEventos = bitacora.Select(b => b.EventoId).ToList();
            var outbox = await db.Outbox.AsNoTracking().Where(o => idsEventos.Contains(o.Id)).ToListAsync();
            outbox.Should().HaveCount(bitacora.Count);
            var filasIniciales = bitacora.Count;
            var outboxInicial = outbox.Count;

            var repetido = await cliente.PostAsJsonAsync(Ruta, sobre);
            repetido.StatusCode.Should().Be(HttpStatusCode.OK);
            var dtoRepetido = (await repetido.Content.ReadFromJsonAsync<UsuarioDesactivadoProcesadoDto>())!;
            dtoRepetido.YaProcesado.Should().BeTrue();
            dtoRepetido.ComitesDesactivados.Should().Be(0);
            dtoRepetido.EvaluacionesAnuladas.Should().Be(0);

            var bitacoraDespues = await db.Bitacora.AsNoTracking()
                .Where(b => b.ProgramaId == programaA.Valor || b.ProgramaId == programaB.Valor).CountAsync();
            bitacoraDespues.Should().Be(filasIniciales);
            var outboxDespues = await db.Outbox.AsNoTracking().Where(o => idsEventos.Contains(o.Id)).CountAsync();
            outboxDespues.Should().Be(outboxInicial);
        }
    }

    [Fact]
    public async Task Autorizacion_401Anonimo_200IntegracionYServicioInterno_400SobreInvalido()
    {
        var ahora = DateTimeOffset.UtcNow;
        var sobre = () => new
        {
            eventoId = Guid.NewGuid(),
            tipo = "UsuarioDesactivado",
            origen = "Ascenso.Administracion",
            ocurridoEn = ahora,
            correlacion = "corr-1",
            contenido = new { usuarioId = Guid.NewGuid().ToString() }
        };

        (await _api.CreateClient().PostAsJsonAsync(Ruta, sobre())).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);

        var integracion = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), ["Integracion"], Array.Empty<ProgramaId>(), conSegundoFactor: false));
        (await integracion.PostAsJsonAsync(Ruta, sobre())).StatusCode.Should().Be(HttpStatusCode.OK);

        var servicioInterno = _api.ConToken(TokenDeServicio());
        (await servicioInterno.PostAsJsonAsync(Ruta, sobre())).StatusCode.Should().Be(HttpStatusCode.OK);

        var sinUsuario = await servicioInterno.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "UsuarioDesactivado",
            contenido = new { }
        });
        sinUsuario.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var usuarioVacio = await servicioInterno.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "UsuarioDesactivado",
            contenido = new { usuarioId = Guid.Empty.ToString() }
        });
        usuarioVacio.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var usuarioInvalido = await servicioInterno.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "UsuarioDesactivado",
            contenido = new { usuarioId = "no-es-un-uuid" }
        });
        usuarioInvalido.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AceptaUsuarioIdComoObjetoValor_YDespachaElComando()
    {
        var usuario = UsuarioId.Nuevo();
        var respuesta = await _api.ConToken(TokenDeServicio()).PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "UsuarioDesactivado",
            origen = "Ascenso.Administracion",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "corr-valor",
            contenido = new { usuarioId = new { valor = usuario.Valor }, motivo = (string?)null }
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        cuerpo.GetProperty("yaProcesado").GetBoolean().Should().BeFalse();
        cuerpo.GetProperty("comitesDesactivados").GetInt32().Should().Be(0);
        cuerpo.GetProperty("evaluacionesAnuladas").GetInt32().Should().Be(0);
    }
}
