using Ascenso.Demo.Areas67.Tests.Apoyo;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Infrastructure.Institucional;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Demo.Areas67.Tests;

public sealed record ConteosAreas67(
    int Periodos,
    int Actuales,
    int Futuros,
    int Notificaciones,
    int Consultas,
    int Politicas,
    int Donantes,
    int Aportes,
    int Presupuestos,
    int Becas,
    int Becarios,
    int Desembolsos,
    int Postulaciones,
    int Riesgos,
    int Consentimientos,
    int Bitacora);

public sealed class PostgresAreas67Fixture : IAsyncLifetime
{
    private EntornoDePrueba _entorno = null!;

    public CadenasDeConexion Cadenas => _entorno.Cadenas;
    public ContextoAreas67 Contexto { get; private set; } = null!;
    public ResumenVerificacionAreas67 Verificacion { get; private set; } = null!;
    public ConteosAreas67 Primera { get; private set; } = null!;
    public ConteosAreas67 Segunda { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _entorno = await EntornoDePrueba.CrearAsync();
        Contexto = ContextoAreas67.CrearAislado();
        await HerramientaAreas67.MigrarAsync(Cadenas);
        await HerramientaAreas67.SembrarAsync(Cadenas, Contexto);
        Primera = await ContarAsync(Cadenas);
        await HerramientaAreas67.SembrarAsync(Cadenas, Contexto);
        Segunda = await ContarAsync(Cadenas);
        Verificacion = await HerramientaAreas67.VerificarAsync(Cadenas, Contexto);
    }

    public async Task DisposeAsync() => await _entorno.DisposeAsync();

    private static async Task<ConteosAreas67> ContarAsync(CadenasDeConexion cadenas)
    {
        async Task<int> Contar(string cadena, string sql)
        {
            await using var conexion = new NpgsqlConnection(cadena);
            await conexion.OpenAsync();
            return Convert.ToInt32(await new NpgsqlCommand(sql, conexion).ExecuteScalarAsync());
        }

        var periodos = await Contar(cadenas.Identidad, "SELECT count(*) FROM administracion.periodo_academico");
        var actuales = await Contar(cadenas.Identidad, "SELECT count(*) FROM administracion.periodo_academico WHERE estado = 'Actual'");
        var futuros = await Contar(cadenas.Identidad, "SELECT count(*) FROM administracion.periodo_academico WHERE estado = 'Futuro'");
        var notificaciones = await Contar(cadenas.Comunicaciones, "SELECT count(*) FROM comunicaciones.notificacion");
        var consultas = await Contar(cadenas.Comunicaciones, "SELECT count(*) FROM comunicaciones.consulta");
        var politicas = await Contar(cadenas.Comunicaciones, "SELECT count(*) FROM comunicaciones.politica_de_comunicacion");
        var donantes = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.donante_proyectado");
        var aportes = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.aporte_proyectado");
        var presupuestos = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.presupuesto_proyectado");
        var becas = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.beca_proyectada");
        var becarios = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.becario_proyectado");
        var desembolsos = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.desembolso_proyectado");
        var postulaciones = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.postulacion_proyectada");
        var riesgos = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.riesgo_de_beca");
        var consentimientos = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.consentimiento_de_presentacion");
        var bitacora = await Contar(cadenas.Reporteria, "SELECT count(*) FROM reporteria.registro_de_bitacora");
        return new ConteosAreas67(periodos, actuales, futuros, notificaciones, consultas, politicas,
            donantes, aportes, presupuestos, becas, becarios, desembolsos, postulaciones, riesgos,
            consentimientos, bitacora);
    }
}

public sealed class SembradoAreas67Tests : IClassFixture<PostgresAreas67Fixture>
{
    private readonly PostgresAreas67Fixture _fixture;

    public SembradoAreas67Tests(PostgresAreas67Fixture fixture) => _fixture = fixture;

    [Fact]
    public void Sembrado_DobleCargaEnPostgres16_MantieneConteosYVerificacionValida()
    {
        // Arrange
        var resumen = _fixture.Verificacion;

        // Act
        var conteosEstables = _fixture.Primera == _fixture.Segunda;

        // Assert
        resumen.Errores.Should().BeEmpty(string.Join("; ", resumen.Errores));
        resumen.EsValida.Should().BeTrue();
        conteosEstables.Should().BeTrue();
        resumen.Periodos.Should().Be(2);
        resumen.Notificaciones.Should().BeGreaterOrEqualTo(3);
        resumen.NotificacionesNoLeidas.Should().BeGreaterThan(0);
        resumen.Consultas.Should().Be(5);
        resumen.BitacoraRegistros.Should().BeGreaterThan(0);
        _fixture.Segunda.Actuales.Should().Be(1);
        _fixture.Segunda.Futuros.Should().Be(1);
        _fixture.Segunda.Politicas.Should().Be(1);
        _fixture.Segunda.Consentimientos.Should().Be(1);
        _fixture.Segunda.Bitacora.Should().Be(resumen.BitacoraRegistros);
    }

    [Fact]
    public async Task Sembrado_Comunicaciones_DejaNotificacionSinLeerYConsultaAbierta()
    {
        // Arrange
        await using var db = _fixture.Contexto.CrearContextoComunicaciones(_fixture.Cadenas.Comunicaciones);

        // Act
        var notificaciones = await db.Notificaciones.AsNoTracking().ToListAsync();
        var consultas = await db.Consultas.AsNoTracking().Include(c => c.Mensajes).ToListAsync();
        var consulta = consultas.Single(c => c.Id == Identificadores.Id(30));
        var politica = await db.PoliticasDeComunicacion.AsNoTracking()
            .SingleOrDefaultAsync(p => p.ProgramaId == _fixture.Contexto.ProgramaId);

        // Assert
        notificaciones.Should().Contain(n => n.LeidaEn == null);
        notificaciones.Should().Contain(n => n.LeidaEn != null);
        notificaciones.Should().OnlyContain(n => n.ProgramaId == _fixture.Contexto.ProgramaId);
        consulta.Estado.Should().Be(Ascenso.Comunicaciones.Domain.Consultas.EstadoDeConsulta.Abierta);
        consulta.SolicitanteId.Valor.Should().Be(_fixture.Contexto.CuentaPostulanteId);
        consulta.ProgramaId.Should().Be(_fixture.Contexto.ProgramaId);
        consulta.Mensajes.Should().NotBeEmpty();
        politica.Should().NotBeNull();
        consultas.Single(c => c.Id == Identificadores.Id(40)).Estado.Should()
            .Be(Ascenso.Comunicaciones.Domain.Consultas.EstadoDeConsulta.Abierta);
        consultas.Single(c => c.Id == Identificadores.Id(43)).Estado.Should()
            .Be(Ascenso.Comunicaciones.Domain.Consultas.EstadoDeConsulta.Respondida);
        consultas.Single(c => c.Id == Identificadores.Id(46)).Estado.Should()
            .Be(Ascenso.Comunicaciones.Domain.Consultas.EstadoDeConsulta.Cerrada);
        consultas.Single(c => c.Id == Identificadores.Id(49)).DerivadaA.Should()
            .Be(Ascenso.Comunicaciones.Domain.Consultas.Consulta.RolAdministradorFinanciero);
    }

    [Fact]
    public async Task Sembrado_Reporteria_ConsentimientoOtorgadoYProyeccionesDelPeriodo()
    {
        // Arrange
        await using var db = _fixture.Contexto.CrearContextoReporteria(_fixture.Cadenas.Reporteria);
        var becaArea45 = Guid.Parse("45de0000-0000-4000-8000-000000000100");
        var becarioDemo = Guid.Parse("beca4100-0000-4000-8000-000000000001");
        var periodoActualId = Identificadores.Id(1);

        // Act
        var consentimiento = await db.Consentimientos.AsNoTracking().SingleAsync(c => c.BecaId == becaArea45);
        var becas = await db.Becas.AsNoTracking().ToListAsync();
        var becarios = await db.Becarios.AsNoTracking().ToListAsync();
        var donante = await db.Donantes.AsNoTracking().SingleOrDefaultAsync(d => d.DonanteId == Guid.Parse("123d0000-0000-4000-8000-000000000500"));
        var aporte = await db.Aportes.AsNoTracking().SingleOrDefaultAsync(a => a.ProgramaId == _fixture.Contexto.ProgramaId);
        var presupuesto = await db.Presupuestos.AsNoTracking().SingleOrDefaultAsync(p => p.ProgramaId == _fixture.Contexto.ProgramaId);
        var desembolsos = await db.Desembolsos.AsNoTracking().ToListAsync();
        var postulaciones = await db.Set<PostulacionProyectada>().AsNoTracking().ToListAsync();
        var riesgo = await db.Set<Ascenso.Reporteria.Infrastructure.Indicadores.RiesgoDeBecaProyectado>()
            .AsNoTracking().SingleOrDefaultAsync(r => r.BecaId == becaArea45);

        // Assert
        consentimiento.Estado.Should().Be(Ascenso.Reporteria.Domain.Consentimientos.EstadoDeConsentimiento.Otorgado);
        consentimiento.BecarioId.Should().Be(becarioDemo);
        consentimiento.ProgramaId.Should().Be(_fixture.Contexto.ProgramaId);
        consentimiento.Historial.Should().NotBeEmpty();
        becas.Should().Contain(b => b.BecaId == becaArea45 && b.Estado == "Activa" && b.BecarioId == becarioDemo);
        becas.Should().Contain(b => b.BecaId == Guid.Parse("123d0000-0000-4000-8000-000000000533"));
        becarios.Should().Contain(b => b.BecarioId == becarioDemo && b.UsuarioId == _fixture.Contexto.CuentaBecarioId);
        donante.Should().NotBeNull();
        aporte.Should().NotBeNull();
        aporte!.PeriodoAcademicoId.Should().Be(periodoActualId);
        presupuesto.Should().NotBeNull();
        desembolsos.Should().HaveCount(3);
        postulaciones.Should().HaveCount(6);
        postulaciones.Should().OnlyContain(p => p.ProgramaId == _fixture.Contexto.ProgramaId);
        riesgo.Should().NotBeNull();
    }

    [Fact]
    public async Task Sembrado_BitacoraCadenaSellada_VerificaIntegridadCompletaCA705()
    {
        // Arrange
        await using var db = _fixture.Contexto.CrearContextoReporteria(_fixture.Cadenas.Reporteria);
        var registros = await db.RegistrosDeBitacora.AsNoTracking().OrderBy(r => r.Secuencia).ToListAsync();
        var verificador = new VerificadorDeIntegridad();

        // Act
        var resultado = verificador.Verificar(registros);

        // Assert
        registros.Should().NotBeEmpty();
        resultado.Should().BeTrue();
        verificador.Falla.Should().BeNull();
        verificador.Verificados.Should().Be(registros.Count);
        registros[0].HashAnterior.Should().Be(RegistroDeBitacora.HashDeOrigen);
        registros.Should().OnlyContain(r => r.CalcularHash() == r.Hash);
        registros.Select(r => r.Secuencia).Should().Equal(Enumerable.Range(1, registros.Count).Select(i => (long)i));
        registros.Should().Contain(r => r.Accion == "ConsentimientoOtorgado");
        registros.Should().Contain(r => r.Accion == "BecaSuspendida" && !string.IsNullOrWhiteSpace(r.Justificacion));
    }

    [Fact]
    public async Task Sembrado_Migraciones_UsaHistorialEnLasTresBases()
    {
        // Arrange
        async Task<List<string>> TablasAsync(string cadena, string esquema)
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
        var identidad = await TablasAsync(_fixture.Cadenas.Identidad, "administracion");
        var comunicaciones = await TablasAsync(_fixture.Cadenas.Comunicaciones, "comunicaciones");
        var reporteria = await TablasAsync(_fixture.Cadenas.Reporteria, "reporteria");

        // Assert
        identidad.Should().Contain("__historial_migraciones").And.NotContain("__ef_migrations_history");
        comunicaciones.Should().Contain("__historial_migraciones").And.NotContain("__ef_migrations_history");
        reporteria.Should().Contain("__historial_migraciones").And.NotContain("__ef_migrations_history");
    }
}

public sealed class CertificacionAreas67Tests : IClassFixture<PostgresAreas67Fixture>
{
    private readonly PostgresAreas67Fixture _fixture;

    public CertificacionAreas67Tests(PostgresAreas67Fixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ConsultasPorLote_ConservanCambiosYVerificanElExpedienteDeOrigen()
    {
        var contexto = _fixture.Contexto;
        var cadenas = _fixture.Cadenas;
        var expediente1 = ReferenciasAreas.Areas123(101043);
        var expediente2 = ReferenciasAreas.Areas123(102043);
        var programa1 = ReferenciasAreas.Areas123(101040);
        var programa2 = ReferenciasAreas.Areas123(102040);
        var persona = ReferenciasAreas.Areas123(100);

        await Certificacion67.Comunicaciones(cadenas, contexto, 1, expediente1, programa1, persona, false);
        var primera = Identificadores.Id(101040);
        var segunda = Identificadores.Id(102040);
        await using (var db = contexto.CrearContextoComunicaciones(cadenas.Comunicaciones))
        {
            var consulta = await db.Consultas.AsTracking().Include(c => c.Mensajes).SingleAsync(c => c.Id == primera);
            var cierre = consulta.Cerrar(consulta.SolicitanteId, true, contexto.Ahora);
            cierre.EsExito.Should().BeTrue();
            await db.SaveChangesAsync();
        }

        await Certificacion67.Comunicaciones(cadenas, contexto, 1, expediente1, programa1, persona, false);
        await Certificacion67.Comunicaciones(cadenas, contexto, 2, expediente2, programa2, persona, false);
        await Certificacion67.Comunicaciones(cadenas, contexto, 1, expediente1, programa1, persona, true);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Certificacion67.Comunicaciones(cadenas, contexto, 1, expediente2, programa2, persona, true));

        await using var lectura = contexto.CrearContextoComunicaciones(cadenas.Comunicaciones);
        var casos = await lectura.Consultas.AsNoTracking().Where(c => c.Id == primera || c.Id == segunda).ToListAsync();
        casos.Single(c => c.Id == primera).Estado.ToString().Should().Be("Cerrada");
        casos.Single(c => c.Id == segunda).Estado.ToString().Should().Be("Abierta");
    }
}

