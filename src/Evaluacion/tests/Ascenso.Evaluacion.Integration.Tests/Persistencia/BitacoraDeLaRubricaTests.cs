using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rubricas.GuardarRubrica;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

/// <summary>
/// Requisito "Bitácora de la rúbrica" (RF-35, RN-03, D-A2-03): guardar, modificar y congelar dejan su fila en la
/// bitácora y su mensaje en el outbox, en la misma transacción; un guardado rechazado no deja nada.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class BitacoraDeLaRubricaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public BitacoraDeLaRubricaTests(BaseDeDatosFixture bd) => _bd = bd;

    /// <summary>Servicios reales con un catálogo de ciclos que conoce un único ciclo del programa.</summary>
    private ServiceProvider Servicios(ProgramaId programa, CicloId ciclo)
    {
        var catalogo = Substitute.For<ICatalogoDeCiclos>();
        catalogo.Obtener(ciclo, Arg.Any<CancellationToken>()).Returns(new CicloDePostulacion(ciclo, programa, Apertura));
        return _bd.CrearServicios(s =>
        {
            s.RemoveAll<ICatalogoDeCiclos>();
            s.AddSingleton(catalogo);
        });
    }

    private static GuardarRubricaDelCiclo Guardar(ProgramaId programa, CicloId ciclo, params decimal[] pesos) => new(
        programa.Valor, ciclo.Valor,
        pesos.Select((p, i) => new CriterioSolicitado($"Criterio {i + 1}", "Descripción", p, 0m, 10m)).ToList(),
        20m, 60m);

    private static async Task<Result<Application.Rubricas.RubricaDto>> Enviar(
        ServiceProvider servicios, ProgramaId programa, GuardarRubricaDelCiclo comando)
    {
        await using var alcance = servicios.ComoCoordinador(programa);
        return await alcance.ServiceProvider.GetRequiredService<ISender>().Send(comando);
    }

    private static async Task<List<RegistroDeBitacora>> BitacoraDe(ServiceProvider servicios, ProgramaId programa)
    {
        await using var alcance = servicios.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Bitacora.AsNoTracking().Where(b => b.ProgramaId == programa.Valor).OrderBy(b => b.Id).ToListAsync();
    }

    [Fact]
    public async Task GuardarModificarYCongelar_DejanSusTresEventos_EnBitacoraYOutbox()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = CicloId.Nuevo();
        await using var servicios = Servicios(programa, ciclo);

        (await Enviar(servicios, programa, Guardar(programa, ciclo, 40m, 40m, 20m))).EsExito.Should().BeTrue();
        (await Enviar(servicios, programa, Guardar(programa, ciclo, 50m, 50m))).EsExito.Should().BeTrue();

        UsuarioId coordinador;
        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            // La HU-16 lo hará con su comando; aquí basta con el agregado y la unidad de trabajo.
            coordinador = alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().Id;
            var cicloDeEvaluacion = await alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(ciclo);
            cicloDeEvaluacion!.RegistrarAsignacion(FechaLimite.Crear(DateTimeOffset.UtcNow.AddDays(15), DateTimeOffset.UtcNow).Valor, DateTimeOffset.UtcNow).EsExito.Should().BeTrue();
            var unidad = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            await using var transaccion = await unidad.IniciarTransaccionAsync();
            await unidad.ConfirmarAsync();
            await transaccion.CompletarAsync();
        }

        var bitacora = await BitacoraDe(servicios, programa);
        bitacora.Select(b => b.Evento).Should().Equal(
            nameof(RubricaGuardada), nameof(RubricaModificada), nameof(RubricaCongelada));
        bitacora.Should().OnlyContain(b => b.Agregado == nameof(CicloDeEvaluacion) && b.ActorRol == "Coordinador");
        bitacora[2].ActorId.Should().Be(coordinador.Valor);
        using (var guardada = JsonDocument.Parse(bitacora[0].Datos))
        {
            guardada.RootElement.GetProperty("cicloId").GetGuid().Should().Be(ciclo.Valor);
            guardada.RootElement.GetProperty("umbralDeDiscrepancia").GetDecimal().Should().Be(20m);
            guardada.RootElement.GetProperty("puntajeMinimoDeAprobacion").GetDecimal().Should().Be(60m);
            guardada.RootElement.GetProperty("criterios").EnumerateArray()
                .Select(c => c.GetProperty("peso").GetDecimal()).Should().Equal(40m, 40m, 20m);
        }
        using (var modificada = JsonDocument.Parse(bitacora[1].Datos))
            modificada.RootElement.GetProperty("criterios").EnumerateArray()
                .Select(c => c.GetProperty("peso").GetDecimal()).Should().Equal(50m, 50m);

        await using var consulta = servicios.CreateAsyncScope();
        var ids = bitacora.Select(b => b.EventoId).ToList();
        var outbox = await consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Outbox.AsNoTracking().Where(o => ids.Contains(o.Id)).ToListAsync();
        outbox.Should().HaveCount(3).And.OnlyContain(o => o.ProcesadoEn == null);
    }

    [Fact]
    public async Task GuardarSinCambios_NoDejaUnaSegundaFila()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = CicloId.Nuevo();
        await using var servicios = Servicios(programa, ciclo);

        await Enviar(servicios, programa, Guardar(programa, ciclo, 40m, 40m, 20m));
        (await Enviar(servicios, programa, Guardar(programa, ciclo, 40m, 40m, 20m))).EsExito.Should().BeTrue();

        (await BitacoraDe(servicios, programa)).Should().ContainSingle().Which.Evento.Should().Be(nameof(RubricaGuardada));
    }

    [Fact]
    public async Task CA_15_2_GuardadoRechazado_NoDejaBitacoraNiOutbox_NiCreaElCiclo()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = CicloId.Nuevo();
        await using var servicios = Servicios(programa, ciclo);

        var resultado = await Enviar(servicios, programa, Guardar(programa, ciclo, 40m, 40m, 15m));

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPesosNoSumanCien);
        (await BitacoraDe(servicios, programa)).Should().BeEmpty();
        await using var consulta = servicios.CreateAsyncScope();
        var db = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db.Ciclos.AnyAsync(c => c.Id == ciclo)).Should().BeFalse();
        var outbox = await db.Outbox.AsNoTracking().Select(o => o.Contenido).ToListAsync();
        outbox.Should().NotContain(contenido => contenido.Contains(ciclo.Valor.ToString()));
    }
}
