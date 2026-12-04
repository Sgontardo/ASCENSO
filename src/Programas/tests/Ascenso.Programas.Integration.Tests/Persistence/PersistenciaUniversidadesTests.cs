using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Repositories;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Programas.Integration.Tests.Persistence;

/// <summary>
/// HU-30 tarea 4.1: universidad completa, datos bancarios cifrados, RIF único, concurrencia, convenios vencidos,
/// programas que usan la universidad y universidades disponibles por fecha (CA-30.1, CA-30.2, CA-30.4).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class PersistenciaUniversidadesTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public PersistenciaUniversidadesTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _reloj.Ahora.Returns(Ahora);
    }

    public Task InitializeAsync() => _bd.LimpiarAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private BecasDbContext Contexto() => new(_bd.Opciones);

    internal static UniversidadAliada Universidad(string rif = "J-00012345-0", int finAnio = 2028, IntegracionAcademica? integracion = null)
        => UniversidadAliada.Registrar(new NuevaUniversidad(
            NombreDeUniversidad.Crear("Universidad Católica Andrés Bello").Valor,
            IdentificacionLegal.Crear(rif).Valor,
            new NuevoConvenio(ResumenDelConvenio.Crear("Convenio marco de becas").Valor,
                ReferenciaDeArchivo.Crear("convenios/u/convenio.pdf", "application/pdf", 2048).Valor,
                VigenciaDelConvenio.Crear(new DateOnly(2026, 1, 1), new DateOnly(finAnio, 12, 31)).Valor),
            [
                new CarreraConCosto(NombreDeCarrera.Crear("Ingeniería Informática").Valor, Guid.NewGuid(), Dinero.Crear(1_200m).Valor),
                new CarreraConCosto(NombreDeCarrera.Crear("Derecho").Valor, Guid.NewGuid(), Dinero.Crear(1_200m).Valor)
            ],
            ContactoDesignado.Crear("María Gómez", "Coordinadora de becas", "becas@ucab.edu.ve", "0212-4074444").Valor,
            DatosBancariosDeLaUniversidad.Crear("Banco Mercantil", TipoDeCuenta.Corriente, "01050123450000001234", "UCAB").Valor,
            integracion), Ahora).Valor;

    private async Task GuardarAsync(params UniversidadAliada[] universidades)
    {
        await using var ctx = Contexto();
        foreach (var u in universidades) await new UniversidadAliadaRepository(ctx).AgregarAsync(u);
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task CA301_GuardarYRecuperar_UniversidadCompleta()
    {
        var integracion = IntegracionAcademica.Crear("https://api.ucab.edu.ve/notas", FormatoDeNotas.Numerica, 0, 20).Valor;
        var universidad = Universidad(integracion: integracion);
        await GuardarAsync(universidad);

        await using var ctx = Contexto();
        var r = (await new UniversidadAliadaRepository(ctx).ObtenerPorIdAsync(universidad.Id))!;
        r.Nombre.Valor.Should().Be("Universidad Católica Andrés Bello");
        r.Identificacion.Valor.Should().Be("J-00012345-0");
        r.Contacto.Correo.Should().Be("becas@ucab.edu.ve");
        r.DatosBancarios.NumeroDeCuenta.Should().Be("01050123450000001234");
        r.Integracion!.EscalaMaxima.Should().Be(20);
        r.ConvenioVigente!.Vigencia.Fin.Should().Be(new DateOnly(2028, 12, 31));
        r.ConvenioVigente.Documento.Ruta.Should().Be("convenios/u/convenio.pdf");
        r.CarrerasActivas.Should().HaveCount(2);
        r.Costos.Should().HaveCount(2).And.OnlyContain(c => c.Monto.Valor == 1_200m);
        r.Version.Should().Be(1);
    }

    [Fact]
    public async Task DatosBancarios_SeGuardanCifrados()
    {
        var universidad = Universidad();
        await GuardarAsync(universidad);

        await using var conexion = new NpgsqlConnection(_bd.CadenaDeConexion);
        await conexion.OpenAsync();
        await using var consulta = new NpgsqlCommand(
            "select datos_bancarios from programas.universidades_aliadas where id = @id", conexion);
        consulta.Parameters.AddWithValue("id", universidad.Id);
        var guardado = (string)(await consulta.ExecuteScalarAsync())!;

        guardado.Should().NotContain("01050123450000001234").And.NotContain("Mercantil");
    }

    [Fact]
    public async Task CA302_RifRepetidoEnAltasSimultaneas_IdentificacionDuplicadaDeUniversidad()
    {
        await using var ctxA = Contexto();
        await using var ctxB = Contexto();
        await new UniversidadAliadaRepository(ctxA).AgregarAsync(Universidad("J-00012345-0"));
        await new UniversidadAliadaRepository(ctxB).AgregarAsync(Universidad("j000123450"));

        await new UnitOfWork(ctxA).SaveChangesAsync();
        var segunda = () => new UnitOfWork(ctxB).SaveChangesAsync();

        (await segunda.Should().ThrowAsync<IdentificacionDuplicadaException>())
            .Which.Error!.Codigo.Should().Be(UniversidadErrors.CodigoIdentificacionDuplicada);
    }

    [Fact]
    public async Task CambiosSimultaneos_ConflictoDeConcurrencia()
    {
        var universidad = Universidad();
        await GuardarAsync(universidad);

        await using var ctxA = Contexto();
        await using var ctxB = Contexto();
        var enA = (await new UniversidadAliadaRepository(ctxA).ObtenerPorIdAsync(universidad.Id))!;
        var enB = (await new UniversidadAliadaRepository(ctxB).ObtenerPorIdAsync(universidad.Id))!;
        enA.RetirarCarrera(enA.CarrerasActivas[0].Id, Ahora).EsExito.Should().BeTrue();
        enB.AgregarCarrera(new CarreraConCosto(NombreDeCarrera.Crear("Civil").Valor, Guid.NewGuid(), Dinero.Crear(9m).Valor), Ahora).EsExito.Should().BeTrue();

        await new UnitOfWork(ctxA).SaveChangesAsync();
        var segunda = () => new UnitOfWork(ctxB).SaveChangesAsync();

        await segunda.Should().ThrowAsync<ConflictoDeConcurrenciaException>();
    }

    [Fact]
    public async Task CA304_IdsConConvenioVencido_SoloLosVigentesConFinPasado()
    {
        var vence2026 = Universidad("J-00000001-0", 2026);
        var vence2028 = Universidad("J-00000002-0", 2028);
        await GuardarAsync(vence2026, vence2028);

        await using var ctx = Contexto();
        var ids = await new UniversidadAliadaRepository(ctx).ObtenerIdsConConvenioVencidoAsync(new DateOnly(2027, 1, 1));

        ids.Should().Equal(vence2026.Id);
    }

    [Fact]
    public async Task ProgramasQueUsanLaUniversidad_LeeLaConfiguracion()
    {
        var universidad = Guid.NewGuid();
        var coordinador = Guid.NewGuid();
        var usa = ProgramaConUniversidad(universidad, coordinador);
        var noUsa = ProgramaConUniversidad(Guid.NewGuid(), coordinador);
        await using (var ctx = Contexto())
        {
            await new ProgramaRepository(ctx).AgregarAsync(usa);
            await new ProgramaRepository(ctx).AgregarAsync(noUsa);
            await ctx.SaveChangesAsync();
        }

        await using var lectura = Contexto();
        (await new ProgramasQueUsanUniversidadReader(lectura).ObtenerAsync(universidad)).Should().Equal(usa.Id);
    }

    [Fact]
    public async Task UniversidadesDisponibles_SoloConConvenioVigenteEnLaFecha_YCarrerasActivas()
    {
        var disponible = Universidad("J-00000001-0", 2028);
        disponible.RetirarCarrera(disponible.CarrerasActivas.Single(c => c.Nombre.Valor == "Derecho").Id, Ahora);
        var vencida = Universidad("J-00000002-0", 2026);
        await GuardarAsync(disponible, vencida);
        _reloj.Ahora.Returns(new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero));

        await using var ctx = Contexto();
        var lista = await new UniversidadesAliadasReader(ctx, _reloj).ObtenerAsync();

        var u = lista.Should().ContainSingle().Subject;
        u.UniversidadId.Should().Be(disponible.Id);
        u.Carreras.Select(c => c.Nombre).Should().Equal("Ingeniería Informática");
    }

    private static ProgramaDeBeca ProgramaConUniversidad(Guid universidad, Guid coordinador)
    {
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca HU30 " + Guid.NewGuid().ToString()[..6]).Valor, null, Guid.NewGuid(),
            Cobertura.Total(), Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, coordinador,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(50_000m).Valor)], Ahora).Valor;
        var configuracion = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion(
            [UniversidadElegible.Crear(universidad, [Guid.NewGuid()]).Valor], [], null, null, null), exigeCompromiso: false).Valor;
        programa.GuardarConfiguracion(configuracion, coordinador, Ahora).EsExito.Should().BeTrue();
        return programa;
    }
}
