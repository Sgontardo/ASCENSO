using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

/// <summary>
/// Persistencia del ciclo de evaluación y su rúbrica (HU-15, D-A2-05) y lectura de la rúbrica del ciclo
/// anterior (RD-45), contra PostgreSQL real.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class RubricaPersistenciaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public RubricaPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    private static DefinicionDeRubrica Definicion(decimal umbral, decimal? minimo, params (string Nombre, decimal Peso)[] criterios) =>
        new(criterios.Select(c => new DefinicionDeCriterio(c.Nombre, $"Cómo puntuar {c.Nombre}", c.Peso, 0m, 10m)).ToList(),
            umbral, minimo);

    private static DefinicionDeRubrica Valida() =>
        Definicion(20m, 60m, ("Mérito académico", 40m), ("Necesidad socioeconómica", 33.33m), ("Ensayo", 26.67m));

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    /// <summary>Guarda un ciclo nuevo del programa; con definición, deja su rúbrica Vigente (y Congelada si se pide).</summary>
    private async Task<CicloId> CicloGuardado(
        ProgramaId programa, DateTimeOffset apertura, DefinicionDeRubrica? definicion = null, bool congelar = false)
    {
        var ciclo = CicloDeEvaluacion.Abrir(CicloId.Nuevo(), programa, apertura);
        if (definicion is not null)
            ciclo.GuardarRubrica(definicion, Ahora).EsExito.Should().BeTrue();
        if (congelar)
            ciclo.RegistrarAsignacion(FechaLimite.Crear(Ahora.AddDays(15), Ahora).Valor, Ahora).EsExito.Should().BeTrue();

        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.ComoCoordinador(programa);
        alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(ciclo);
        await Confirmar(alcance.ServiceProvider);
        return ciclo.Id;
    }

    private async Task<CicloDeEvaluacion?> Recargar(CicloId id)
    {
        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.ComoCoordinador();
        return await alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(id);
    }

    [Fact]
    public async Task ElCiclo_SeGuardaYSeRecupera_ConLaRubricaCompleta_YLosCriteriosEnOrden()
    {
        var programa = ProgramaId.Nuevo();
        var id = await CicloGuardado(programa, Apertura, Valida());

        var ciclo = await Recargar(id);

        ciclo.Should().NotBeNull();
        ciclo!.ProgramaId.Should().Be(programa);
        ciclo.AperturaDelCiclo.Should().Be(Apertura);
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        ciclo.Rubrica.Umbral!.Puntos.Should().Be(20m);
        ciclo.Rubrica.PuntajeMinimo!.Valor.Should().Be(60m);
        var criterios = ciclo.Rubrica.Criterios.OrderBy(c => c.Orden).ToList();
        criterios.Select(c => c.Nombre).Should().Equal("Mérito académico", "Necesidad socioeconómica", "Ensayo");
        criterios.Select(c => c.Peso.Valor).Should().Equal(40m, 33.33m, 26.67m);
        criterios.Select(c => c.Orden).Should().Equal(1, 2, 3);
        criterios[2].Descripcion.Should().Be("Cómo puntuar Ensayo");
        criterios[2].Rango.Should().Be(RangoDePuntuacion.Crear(0m, 10m).Valor);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task UnCicloSinRubricaGuardada_SeRecuperaEnBorrador_SinPuntajeMinimo()
    {
        var id = await CicloGuardado(ProgramaId.Nuevo(), Apertura);

        var ciclo = await Recargar(id);

        ciclo!.Rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        ciclo.Rubrica.Criterios.Should().BeEmpty();
        ciclo.Rubrica.Umbral.Should().BeNull();
        ciclo.Rubrica.PuntajeMinimo.Should().BeNull();
    }

    [Fact]
    public async Task FA_3_Modificar_ReemplazaLosCriterios()
    {
        var programa = ProgramaId.Nuevo();
        var id = await CicloGuardado(programa, Apertura, Valida());

        await using (var servicios = _bd.CrearServicios())
        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var ciclo = await alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(id);
            ciclo!.GuardarRubrica(Definicion(15m, null, ("Ensayo", 50m), ("Entrevista", 50m)), Ahora)
                .EsExito.Should().BeTrue();
            await Confirmar(alcance.ServiceProvider);
        }

        var recargado = await Recargar(id);
        recargado!.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        recargado.Rubrica.Criterios.OrderBy(c => c.Orden).Select(c => c.Nombre).Should().Equal("Ensayo", "Entrevista");
        recargado.Rubrica.Umbral!.Puntos.Should().Be(15m);
        recargado.Rubrica.PuntajeMinimo.Should().BeNull();
    }

    [Fact]
    public async Task CA_15_4_ElCongelamiento_SePersiste()
    {
        var programa = ProgramaId.Nuevo();
        var id = await CicloGuardado(programa, Apertura, Valida());

        await using (var servicios = _bd.CrearServicios())
        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var ciclo = await alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(id);
            ciclo!.RegistrarAsignacion(FechaLimite.Crear(Ahora.AddDays(15), Ahora).Valor, Ahora).EsExito.Should().BeTrue();
            await Confirmar(alcance.ServiceProvider);
        }

        (await Recargar(id))!.Rubrica.Estado.Should().Be(EstadoRubrica.Congelada);
    }

    [Fact]
    public async Task RD_41_ModificarYCongelarALaVez_ProducenConflictoDeConcurrencia()
    {
        var programa = ProgramaId.Nuevo();
        var id = await CicloGuardado(programa, Apertura, Valida());
        await using var servicios = _bd.CrearServicios();
        await using var alcanceA = servicios.ComoCoordinador(programa);
        await using var alcanceB = servicios.ComoCoordinador(programa);
        var cicloA = await alcanceA.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(id);
        var cicloB = await alcanceB.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(id);

        cicloA!.RegistrarAsignacion(FechaLimite.Crear(Ahora.AddDays(15), Ahora).Valor, Ahora).EsExito.Should().BeTrue();
        await Confirmar(alcanceA.ServiceProvider);

        cicloB!.GuardarRubrica(Definicion(20m, null, ("Ensayo", 100m)), Ahora).EsExito.Should().BeTrue();
        var segundo = () => Confirmar(alcanceB.ServiceProvider);

        await segundo.Should().ThrowAsync<ConflictoDeConcurrenciaException>();
        var recargado = await Recargar(id);
        recargado!.Rubrica.Estado.Should().Be(EstadoRubrica.Congelada);
        recargado.Rubrica.Criterios.Should().HaveCount(3);
    }

    [Fact]
    public async Task Lectura_DeLaRubricaDelCiclo()
    {
        var programa = ProgramaId.Nuevo();
        var id = await CicloGuardado(programa, Apertura, Valida());

        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.ComoCoordinador(programa);
        var lectura = alcance.ServiceProvider.GetRequiredService<ILecturaDeRubricas>();

        var dto = await lectura.ObtenerRubrica(id);

        dto.Should().NotBeNull();
        dto!.CicloId.Should().Be(id.Valor);
        dto.ProgramaId.Should().Be(programa.Valor);
        dto.Estado.Should().Be("Vigente");
        dto.Criterios.Select(c => c.Nombre).Should().Equal("Mérito académico", "Necesidad socioeconómica", "Ensayo");
        dto.Criterios.Should().OnlyContain(c => c.CriterioId != Guid.Empty && c.Minimo == 0m && c.Maximo == 10m);
        dto.UmbralDeDiscrepancia.Should().Be(20m);
        dto.PuntajeMinimoDeAprobacion.Should().Be(60m);
        (await lectura.ObtenerRubrica(CicloId.Nuevo())).Should().BeNull();
    }

    [Fact]
    public async Task RD_45_LaRubricaAnterior_EsLaDelCicloMasRecienteDelPrograma_ConRubricaVigenteOCongelada()
    {
        var programa = ProgramaId.Nuevo();
        var otroPrograma = ProgramaId.Nuevo();
        var actual = Apertura;

        await CicloGuardado(programa, actual.AddYears(-2), Definicion(30m, null, ("Antiguo", 100m)), congelar: true);
        var esperado = await CicloGuardado(programa, actual.AddYears(-1), Valida(), congelar: true);
        await CicloGuardado(programa, actual.AddMonths(-1)); // más reciente, pero en Borrador
        await CicloGuardado(programa, actual.AddMonths(1), Definicion(10m, null, ("Posterior", 100m)));
        await CicloGuardado(otroPrograma, actual.AddDays(-1), Definicion(10m, null, ("Ajeno", 100m)));

        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.ComoCoordinador(programa);
        var lectura = alcance.ServiceProvider.GetRequiredService<ILecturaDeRubricas>();

        var anterior = await lectura.ObtenerRubricaAnterior(programa, actual);

        anterior.Should().NotBeNull();
        anterior!.CicloId.Should().Be(esperado.Valor);
        anterior.Estado.Should().Be("Congelada");
        anterior.Criterios.Select(c => c.Peso).Should().Equal(40m, 33.33m, 26.67m);
        anterior.UmbralDeDiscrepancia.Should().Be(20m);
        anterior.PuntajeMinimoDeAprobacion.Should().Be(60m);
        (await lectura.HayRubricaAnterior(programa, actual)).Should().BeTrue();
    }

    [Fact]
    public async Task RD_45_SinCiclosAnterioresConRubrica_NoHayRubricaAnterior()
    {
        var programa = ProgramaId.Nuevo();
        await CicloGuardado(programa, Apertura.AddMonths(-1)); // Borrador
        await CicloGuardado(programa, Apertura.AddMonths(1), Valida()); // posterior

        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.ComoCoordinador(programa);
        var lectura = alcance.ServiceProvider.GetRequiredService<ILecturaDeRubricas>();

        (await lectura.ObtenerRubricaAnterior(programa, Apertura)).Should().BeNull();
        (await lectura.HayRubricaAnterior(programa, Apertura)).Should().BeFalse();
    }
}
