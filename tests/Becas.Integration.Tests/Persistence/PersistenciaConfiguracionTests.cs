using Becas.Domain.Programas;
using Becas.Infrastructure.Persistence;
using Becas.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Becas.Integration.Tests.Persistence;

/// <summary>
/// HU-27 tareas 4.1 y 4.2: la configuración del programa se guarda y se recupera completa.
/// </summary>
public class PersistenciaConfiguracionTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<BecasDbContext> _options;
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    public PersistenciaConfiguracionTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<BecasDbContext>().UseSqlite(_connection).Options;
        using var context = new BecasDbContext(_options);
        context.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private BecasDbContext Contexto() => new(_options);

    private static ProgramaDeBeca Programa(Guid coordinadorId) => ProgramaDeBeca.Registrar(
        NombrePrograma.Crear("Beca Configurable " + Guid.NewGuid().ToString()[..6]).Valor, null, Guid.NewGuid(),
        Cobertura.Total(), Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, true, coordinadorId,
        [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(50_000m).Valor)], Ahora).Valor;

    private static ConfiguracionDelPrograma ConfiguracionCompleta(Guid universidad, Guid ingenieria, Guid derecho)
        => ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion(
            [UniversidadElegible.Crear(universidad, [ingenieria, derecho]).Valor],
            [
                CondicionDePermanencia.Crear("Promedio mínimo", TipoDeDato.Numero, 15m, null, true, Consecuencia.Suspension, true).Valor,
                CondicionDePermanencia.Crear("Reporte firmado", TipoDeDato.Archivo, null, null, true, Consecuencia.LlamadoDeAtencion, false).Valor
            ],
            ReglasDeRenovacion.Crear(14.5m, 30, true).Valor,
            PlazosDelPrograma.Crear(10, 15, 180, 20, 5).Valor,
            "Obligaciones del becario."), exigeCompromiso: true).Valor;

    [Fact]
    public async Task GuardarYRecuperar_CA271_ConfiguracionCompleta_PersisteTodosLosApartados()
    {
        var coordinador = Guid.NewGuid();
        var (universidad, ingenieria, derecho) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var programa = Programa(coordinador);

        await using (var ctx = Contexto())
        {
            await new ProgramaRepository(ctx).AgregarAsync(programa);
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = Contexto())
        {
            var cargado = (await new ProgramaRepository(ctx).ObtenerPorIdAsync(programa.Id))!;
            cargado.GuardarConfiguracion(ConfiguracionCompleta(universidad, ingenieria, derecho), coordinador, Ahora).EsExito.Should().BeTrue();
            cargado.EnviarAAprobacion(coordinador, Ahora).EsExito.Should().BeTrue();
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = Contexto())
        {
            var recuperado = (await new ProgramaRepository(ctx).ObtenerPorIdAsync(programa.Id))!;
            var c = recuperado.Configuracion!;

            recuperado.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
            c.Universidades.Should().ContainSingle().Which.CarreraIds.Should().BeEquivalentTo([ingenieria, derecho]);
            c.Condiciones.Should().HaveCount(2);
            c.Condiciones.Single(x => x.EsPromedioMinimo).Minimo.Should().Be(15m);
            c.Condiciones.Single(x => !x.EsPromedioMinimo).Consecuencia.Should().Be(Consecuencia.LlamadoDeAtencion);
            c.Renovacion!.PromedioMinimo.Should().Be(14.5m);
            c.Renovacion.ExcepcionAConclusionAutomatica.Should().BeTrue();
            c.Plazos!.DiasParaEntregarCompromiso.Should().Be(15);
            c.Plazos.DiasDeAntelacionDeRecordatorios.Should().Be(5);
            c.TextoDelCompromiso.Should().Be("Obligaciones del becario.");
            recuperado.VerificarCompletitud().EstaCompleta.Should().BeTrue();
        }
    }

    [Fact]
    public async Task GuardarYRecuperar_FA1_ConfiguracionIncompleta_ConservaLoVacio()
    {
        var coordinador = Guid.NewGuid();
        var programa = Programa(coordinador);
        var incompleta = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion(
            [UniversidadElegible.Crear(Guid.NewGuid(), []).Valor], [], null, PlazosDelPrograma.Crear(0, null, null, null, null).Valor, null),
            exigeCompromiso: true).Valor;
        programa.GuardarConfiguracion(incompleta, coordinador, Ahora);

        await using (var ctx = Contexto())
        {
            await new ProgramaRepository(ctx).AgregarAsync(programa);
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = Contexto())
        {
            var c = (await new ProgramaRepository(ctx).ObtenerPorIdAsync(programa.Id))!.Configuracion!;
            c.Universidades.Should().ContainSingle().Which.CarreraIds.Should().BeEmpty();
            c.Condiciones.Should().BeEmpty();
            c.Renovacion.Should().BeNull();
            c.Plazos!.DiasParaResponderOferta.Should().Be(0);
            c.TextoDelCompromiso.Should().BeNull();
        }
    }

    [Fact]
    public async Task ProgramaSinConfiguracion_SeRecuperaConConfiguracionNula()
    {
        var programa = Programa(Guid.NewGuid());
        await using (var ctx = Contexto())
        {
            await new ProgramaRepository(ctx).AgregarAsync(programa);
            await ctx.SaveChangesAsync();
        }

        await using var lectura = Contexto();
        (await new ProgramaRepository(lectura).ObtenerPorIdAsync(programa.Id))!.Configuracion.Should().BeNull();
    }

    [Fact]
    public async Task GuardarDeNuevo_ReemplazaLaConfiguracionAnterior()
    {
        var coordinador = Guid.NewGuid();
        var programa = Programa(coordinador);
        programa.GuardarConfiguracion(ConfiguracionCompleta(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()), coordinador, Ahora);
        await using (var ctx = Contexto())
        {
            await new ProgramaRepository(ctx).AgregarAsync(programa);
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = Contexto())
        {
            var cargado = (await new ProgramaRepository(ctx).ObtenerPorIdAsync(programa.Id))!;
            var nueva = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion([], [], null, null, null), true).Valor;
            cargado.GuardarConfiguracion(nueva, coordinador, Ahora);
            await ctx.SaveChangesAsync();
        }

        await using var lectura = Contexto();
        (await new ProgramaRepository(lectura).ObtenerPorIdAsync(programa.Id))!.Configuracion!.Universidades.Should().BeEmpty();
    }
}
