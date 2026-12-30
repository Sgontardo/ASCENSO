using System.Globalization;
using Ascenso.Demo.Areas123;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Infrastructure.Persistence.Repositories;
using DobleBeneficio = Ascenso.Postulaciones.Domain.DobleBeneficio;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Ascenso.Demo.Areas123.Tests;

public sealed class PostgresAreas123Fixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16")
        .Build();

    public CadenasDeConexion Cadenas { get; private set; } = null!;
    public ContextoAreas123 Contexto { get; private set; } = null!;
    public ResumenVerificacion Verificacion { get; private set; } = null!;
    public int ProgramasPrimera { get; private set; }
    public int ProgramasSegunda { get; private set; }
    public int PostulacionesPrimera { get; private set; }
    public int PostulacionesSegunda { get; private set; }
    public int EvaluacionesPrimera { get; private set; }
    public int EvaluacionesSegunda { get; private set; }

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        var admin = new NpgsqlConnectionStringBuilder(_contenedor.GetConnectionString());
        await using (var conexion = new NpgsqlConnection(admin.ConnectionString))
        {
            await conexion.OpenAsync();
            foreach (var baseDatos in new[] { "ascenso_programas", "ascenso_postulacion", "ascenso_evaluacion" })
                await new NpgsqlCommand($"CREATE DATABASE {baseDatos}", conexion).ExecuteNonQueryAsync();
        }

        string CadenaPara(string baseDatos) =>
            new NpgsqlConnectionStringBuilder(admin.ConnectionString) { Database = baseDatos }.ConnectionString;

        Cadenas = new CadenasDeConexion(
            CadenaPara("ascenso_programas"),
            CadenaPara("ascenso_postulacion"),
            CadenaPara("ascenso_evaluacion"));
        Contexto = ContextoAreas123.CrearAislado();

        await HerramientaAreas123.MigrarAsync(Cadenas, Contexto);
        await HerramientaAreas123.SembrarAsync(Cadenas, Contexto);
        (ProgramasPrimera, PostulacionesPrimera, EvaluacionesPrimera) = await ContarAsync();
        await HerramientaAreas123.SembrarAsync(Cadenas, Contexto);
        (ProgramasSegunda, PostulacionesSegunda, EvaluacionesSegunda) = await ContarAsync();
        Verificacion = await HerramientaAreas123.VerificarAsync(Cadenas, Contexto);
    }

    public async Task DisposeAsync() => await _contenedor.DisposeAsync();

    private async Task<(int Programas, int Postulaciones, int Evaluaciones)> ContarAsync()
    {
        await using var programas = Contexto.CrearContextoProgramas(Cadenas.Programas);
        await using var postulaciones = Contexto.CrearContextoPostulacion(Cadenas.Postulacion);
        await using var evaluaciones = Contexto.CrearContextoEvaluacion(Cadenas.Evaluacion);
        return (
            await programas.Programas.CountAsync(),
            await postulaciones.Postulaciones.CountAsync(),
            await evaluaciones.Evaluaciones.CountAsync());
    }
}

// El adaptador de Programas mantiene la clave del contexto en estado estático del proceso.
[Collection("Cifrado de Programas")]
public sealed class SembradoAreas123Tests : IClassFixture<PostgresAreas123Fixture>
{
    private readonly PostgresAreas123Fixture _fixture;

    public SembradoAreas123Tests(PostgresAreas123Fixture fixture) => _fixture = fixture;

    [Fact]
    public void Sembrado_DobleCargaEnPostgres16_MantieneConteosYVerificacionValida()
    {
        // Arrange
        var resumen = _fixture.Verificacion;

        // Act
        var conteosEstables = _fixture.ProgramasPrimera == _fixture.ProgramasSegunda
            && _fixture.PostulacionesPrimera == _fixture.PostulacionesSegunda
            && _fixture.EvaluacionesPrimera == _fixture.EvaluacionesSegunda;

        // Assert
        resumen.Errores.Should().BeEmpty(string.Join("; ", resumen.Errores));
        resumen.EsValida.Should().BeTrue();
        conteosEstables.Should().BeTrue();
        resumen.Programas.Should().Be(2);
        resumen.Postulaciones.Should().Be(10);
        resumen.Evaluaciones.Should().Be(12);
        resumen.PosicionesRanking.Should().Be(4);
        resumen.EntradasListaEspera.Should().Be(2);
    }

    [Fact]
    public async Task Sembrado_YReparacionDeVista_ElCoordinadorPuedeListarSusProgramas()
    {
        await using (var db = _fixture.Contexto.CrearContextoProgramas(_fixture.Cadenas.Programas))
        {
            var vista = new VistaDePresupuesto(db);
            var filas = await vista.ListarAsync(_fixture.Contexto.Identidades.CoordinadorId);
            filas.Should().HaveCount(2);
            // Simula una base existente sembrada antes de que se proyectara el presupuesto.
            await db.VistaDePresupuesto.Where(f => f.ProgramaId == _fixture.Contexto.ProgramaId).ExecuteDeleteAsync();
        }

        await HerramientaAreas123.RepararVistaProgramasAsync(_fixture.Cadenas, _fixture.Contexto);
        await HerramientaAreas123.RepararVistaProgramasAsync(_fixture.Cadenas, _fixture.Contexto);

        await using var reparado = _fixture.Contexto.CrearContextoProgramas(_fixture.Cadenas.Programas);
        var programas = await new VistaDePresupuesto(reparado).ListarAsync(_fixture.Contexto.Identidades.CoordinadorId);
        programas.Should().HaveCount(2);
        programas.Should().Contain(p => p.ProgramaId == _fixture.Contexto.ProgramaId && p.CupoDisponible > 0);
        (await reparado.Programas.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Sembrado_Area1_DescifraDatosSocioeconomicosYConservaEstadosYDocumentos()
    {
        // Arrange
        await using var db = _fixture.Contexto.CrearContextoPostulacion(_fixture.Cadenas.Postulacion);

        // Act
        var perfil = await db.Postulantes.AsNoTracking()
            .SingleAsync(p => p.CuentaId == _fixture.Contexto.Identidades.PostulanteCuentaId.ToString());
        var ingreso = decimal.Parse(
            _fixture.Contexto.CifradorDePostulaciones.Descifrar(perfil.IngresoFamiliarCifrado),
            CultureInfo.InvariantCulture);
        var integrantes = int.Parse(
            _fixture.Contexto.CifradorDePostulaciones.Descifrar(perfil.IntegrantesCifrado),
            CultureInfo.InvariantCulture);
        var estados = await db.Postulaciones.AsNoTracking().Select(p => p.Estado).Distinct().ToListAsync();
        var estadosDocumentos = await db.VersionesDeDocumento.AsNoTracking().Select(v => v.Estado).Distinct().ToListAsync();

        // Assert
        perfil.IngresoFamiliarCifrado.Should().StartWith("v1.");
        perfil.IntegrantesCifrado.Should().StartWith("v1.");
        ingreso.Should().Be(850.5m);
        integrantes.Should().Be(5);
        estados.Should().Contain(new[]
        {
            EstadoPostulacion.EnPreparacion,
            EstadoPostulacion.Recibida,
            EstadoPostulacion.EnVerificacion,
            EstadoPostulacion.EnEvaluacion,
            EstadoPostulacion.NoElegible
        });
        estadosDocumentos.Should().Contain(EstadoDocumento.Aprobado).And.Contain(EstadoDocumento.Rechazado);
    }

    [Fact]
    public async Task Sembrado_Area3_MantieneProgramaVigenteCompromisoYReservaActivaSinDuplicados()
    {
        // Arrange
        await using var db = _fixture.Contexto.CrearContextoProgramas(_fixture.Cadenas.Programas);

        // Act
        var programa = await db.Programas.AsNoTracking()
            .Include(p => p.Aportes)
            .Include(p => p.Reservas)
            .SingleAsync(p => p.Id == _fixture.Contexto.ProgramaId);
        var ofertas = await db.Ofertas.AsNoTracking()
            .Where(o => o.ProgramaId == _fixture.Contexto.ProgramaId)
            .ToListAsync();
        var compromiso = await db.Compromisos.AsNoTracking()
            .Include("_versiones")
            .SingleAsync(c => c.Id == Ids.CompromisoId);
        var estadoBeca = await db.EstadosDeBeca.AsNoTracking().SingleAsync(e => e.BecaId == Ids.BecaId);

        // Assert
        programa.Estado.Should().Be(EstadoPrograma.Vigente);
        programa.Configuracion.Should().NotBeNull();
        programa.Aportes.Should().ContainSingle();
        programa.Reservas.Should().HaveCount(2);
        ofertas.Should().HaveCount(2);
        ofertas.Should().Contain(o => o.Estado == EstadoOferta.Emitida);
        ofertas.Should().Contain(o => o.Estado == EstadoOferta.Aceptada && o.BecaId == Ids.BecaId);
        compromiso.Estado.Should().Be(EstadoCompromiso.EnRevision);
        compromiso.Versiones.Should().ContainSingle();
        estadoBeca.Estado.Should().Be("Activa");
        (await db.Becarios.AsNoTracking().AnyAsync(b => b.Id == Ids.BecarioId)).Should().BeTrue();
    }

    [Fact]
    public async Task Sembrado_Hu02_BecarioRealCoincideConHistorialYProgramaNoAcumula()
    {
        await using var postulaciones = _fixture.Contexto.CrearContextoPostulacion(_fixture.Cadenas.Postulacion);
        await using var programas = _fixture.Contexto.CrearContextoProgramas(_fixture.Cadenas.Programas);
        var perfil = await postulaciones.Postulantes.AsNoTracking()
            .SingleAsync(p => p.CuentaId == _fixture.Contexto.Identidades.BecarioCuentaId.ToString());
        var historial = await programas.HistorialBecas.AsNoTracking().SingleAsync(h => h.BecaId == Ids.BecaId);
        var programa = await programas.Programas.AsNoTracking().SingleAsync(p => p.Id == _fixture.Contexto.ProgramaId);

        $"{perfil.TipoIdentificacion}-{perfil.NumeroIdentificacion}".Should().Be(historial.Identificacion);
        historial.PostulanteId.Should().Be(perfil.Id);
        historial.PeriodoAcademicoId.Should().Be(_fixture.Contexto.PeriodoActual.Id);
        historial.Estado.Should().Be("Activa");
        programa.PermiteAcumulacion.Should().BeFalse();
    }

    [Fact]
    public async Task Sembrado_Hu02_CicloNuevoPermiteControlYBloqueaBecarioSinPostulacionesPrevias()
    {
        await using var postulaciones = _fixture.Contexto.CrearContextoPostulacion(_fixture.Cadenas.Postulacion);
        await using var programas = _fixture.Contexto.CrearContextoProgramas(_fixture.Cadenas.Programas);
        var contexto = _fixture.Contexto;
        var ciclo = await postulaciones.Ciclos.AsNoTracking().SingleAsync(c => c.Id == Ids.CicloHu02Id);
        var programa = await programas.Programas.AsNoTracking().Include(p => p.Aportes)
            .SingleAsync(p => p.Id == Ids.ProgramaHu02Id);
        var becario = await postulaciones.Postulantes.AsNoTracking()
            .SingleAsync(p => p.CuentaId == contexto.Identidades.BecarioCuentaId.ToString());
        var control = await postulaciones.Postulantes.AsNoTracking()
            .SingleAsync(p => p.CuentaId == contexto.Identidades.PostulanteCuentaId.ToString());
        var historial = await programas.HistorialBecas.AsNoTracking()
            .Where(h => h.PostulanteId == becario.Id || h.PostulanteId == control.Id).ToListAsync();

        programa.Estado.Should().Be(EstadoPrograma.Vigente);
        programa.Configuracion.Should().NotBeNull();
        programa.PermiteAcumulacion.Should().BeFalse();
        programa.Cobertura.Should().Be(new CoberturaParcial(80));
        programa.Aportes.Should().ContainSingle(a => a.Id == Ids.AporteHu02Id);
        programa.Id.Should().NotBe(contexto.ProgramaId);
        ciclo.ProgramaId.Should().Be(programa.Id);
        ciclo.PeriodoAcademicoId.Should().Be(contexto.PeriodoActual.Id);
        ciclo.Estado.Should().Be(Ascenso.Postulaciones.Domain.Ciclos.EstadoCiclo.Abierto);
        ciclo.Apertura.Should().BeBefore(contexto.Ahora);
        ciclo.Cierre.Should().BeAfter(contexto.Ahora);
        ciclo.Cupo.Should().Be(2);
        using var elegibilidad = System.Text.Json.JsonDocument.Parse(ciclo.Elegibilidad);
        elegibilidad.RootElement.GetProperty("nombrePrograma").GetString().Should().Be(contexto.Manifiesto.Hu02.Nombre);
        (await postulaciones.Ciclos.CountAsync()).Should().Be(3);
        (await postulaciones.Postulaciones.AnyAsync(p => p.CicloId == ciclo.Id)).Should().BeFalse();
        (await postulaciones.Bitacora.AnyAsync(b => b.Evento == "PostulacionBloqueadaPorDobleBeneficio")).Should().BeFalse();

        DobleBeneficio.BecaExistente[] Beneficios(Guid postulanteId) => historial
            .Where(h => h.PostulanteId == postulanteId)
            .Select(h => new DobleBeneficio.BecaExistente(h.BecaId, h.ProgramaId, contexto.Manifiesto.Programa.Nombre,
                ciclo.PeriodoAcademico, h.EsCompleta ? DobleBeneficio.TipoCobertura.Completa : DobleBeneficio.TipoCobertura.Parcial,
                Enum.Parse<DobleBeneficio.EstadoBeca>(h.Estado), h.PeriodoAcademicoId)).ToArray();
        var destino = new DobleBeneficio.DestinoDePostulacion(programa.Id, ciclo.PeriodoAcademico,
            DobleBeneficio.TipoCobertura.Parcial, programa.PermiteAcumulacion, ciclo.PeriodoAcademicoId);

        var bloqueado = DobleBeneficio.PoliticaDobleBeneficio.Evaluar(Beneficios(becario.Id), destino);
        bloqueado.Permitido.Should().BeFalse();
        bloqueado.ReglaBloqueo.Should().Be(DobleBeneficio.ReglaDobleBeneficio.A);
        bloqueado.BecaCausanteId.Should().Be(Ids.BecaId);
        var permitido = DobleBeneficio.PoliticaDobleBeneficio.Evaluar(Beneficios(control.Id), destino);
        permitido.Permitido.Should().BeTrue();
        permitido.ConAcumulacion.Should().BeFalse();
    }

    [Fact]
    public async Task Sembrado_Area2_RubricaSumaCienYRankingEmitidoConListaVigente()
    {
        // Arrange
        await using var db = _fixture.Contexto.CrearContextoEvaluacion(_fixture.Cadenas.Evaluacion);

        // Act
        var comite = await db.Comites.AsNoTracking()
            .SingleAsync(c => c.ProgramaId == new ProgramaId(_fixture.Contexto.ProgramaId));
        var cicloEnCurso = await db.Ciclos.AsNoTracking()
            .SingleAsync(c => c.Id == new CicloId(Ids.CicloEnCursoId));
        var evaluaciones = await db.Evaluaciones.AsNoTracking()
            .Where(e => e.CicloId == new CicloId(Ids.CicloEnCursoId))
            .ToListAsync();
        var ranking = await db.Rankings.AsNoTracking()
            .SingleAsync(r => r.CicloId == new CicloId(Ids.CicloConsolidadoId));
        var lista = await db.ListasDeEspera.AsNoTracking()
            .SingleAsync(l => l.CicloId == new CicloId(Ids.CicloConsolidadoId));
        var sumaPesos = cicloEnCurso.Rubrica.Criterios.Sum(c => c.Peso.Valor);
        var gruposEnviados = evaluaciones
            .Where(e => e.Estado == EstadoEvaluacion.Enviada && e.Puntaje is not null)
            .GroupBy(e => e.PostulacionId.Valor)
            .ToList();

        // Assert
        comite.JefaturaId!.Value.Valor.Should().Be(_fixture.Contexto.Identidades.Evaluador1Id);
        comite.Miembros.Should().HaveCount(2);
        sumaPesos.Should().Be(100m);
        evaluaciones.Should().HaveCount(4);
        evaluaciones.Count(e => e.Estado == EstadoEvaluacion.Enviada).Should().Be(3);
        evaluaciones.Count(e => e.Estado == EstadoEvaluacion.Asignada).Should().Be(1);
        gruposEnviados.Should().Contain(g =>
            g.Count() >= 2 && g.Max(e => e.Puntaje!.Valor) - g.Min(e => e.Puntaje!.Valor) >
            _fixture.Contexto.Manifiesto.Evaluacion.UmbralDiscrepancia);
        ranking.Estado.Should().Be(EstadoRanking.Emitido);
        ranking.Posiciones.Should().HaveCount(4);
        ranking.Posiciones.Count(p => p.Ubicacion == UbicacionRespectoDelCorte.DentroDelCorte).Should().Be(1);
        lista.EstaCerrada.Should().BeFalse();
        lista.Vigencia.Hasta.Should().BeAfter(DateOnly.FromDateTime(DateTime.UtcNow));
        lista.Entradas.Should().HaveCount(2);
        lista.Entradas.Should().OnlyContain(e => e.Estado == EstadoDeEntradaEnListaDeEspera.EnEspera);
    }

    [Fact]
    public async Task Migraciones_Postgres16_UsaTablasDeHistorialEsperadasPorArea()
    {
        // Arrange
        async Task<List<string>> Tablas(string cadena, string esquema)
        {
            await using var conexion = new NpgsqlConnection(cadena);
            await conexion.OpenAsync();
            await using var comando = new NpgsqlCommand(
                "SELECT table_name FROM information_schema.tables WHERE table_schema = @esquema", conexion);
            comando.Parameters.AddWithValue("esquema", esquema);
            var tablas = new List<string>();
            await using var lector = await comando.ExecuteReaderAsync();
            while (await lector.ReadAsync()) tablas.Add(lector.GetString(0));
            return tablas;
        }

        // Act
        var tablasProgramas = await Tablas(_fixture.Cadenas.Programas, "programas");
        var tablasPostulaciones = await Tablas(_fixture.Cadenas.Postulacion, "postulaciones");
        var tablasEvaluacion = await Tablas(_fixture.Cadenas.Evaluacion, "evaluacion");

        // Assert
        tablasProgramas.Should().Contain("__ef_migrations_history");
        tablasPostulaciones.Should().Contain("__ef_migrations_history");
        tablasEvaluacion.Should().Contain("__historial_migraciones");
        tablasEvaluacion.Should().NotContain("__ef_migrations_history");
    }
}
