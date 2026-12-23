using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using NSubstitute;

namespace Ascenso.Comunicaciones.Application.Tests.Recordatorios;

public class CatalogoDePlazosTests
{
    private static readonly CatalogoDePlazos Catalogo = new();

    private static JsonElement Json(object valor) => JsonSerializer.SerializeToElement(valor, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void DocumentoRechazado_AbreLaSubsanacionDelPostulanteConSuFechaLimite()
    {
        var documento = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var limite = new DateTimeOffset(2026, 12, 15, 23, 59, 0, TimeSpan.Zero);

        var accion = Catalogo.Traducir("DocumentoRechazado", Json(new
        {
            postulacionId = Guid.NewGuid(), documentoId = documento, programaId = Guid.NewGuid(), personaId = persona,
            fechaLimiteSubsanacion = limite
        })).Should().ContainSingle().Subject;

        accion.Should().BeEquivalentTo(new { Operacion = OperacionSobrePlazo.Abrir, Tipo = TipoDePlazo.Subsanacion,
            ReferenciaId = documento, ResponsableId = persona, FechaLimite = limite });
    }

    [Theory]
    [InlineData("OfertaAceptada", OperacionSobrePlazo.Cumplir)]
    [InlineData("OfertaRechazada", OperacionSobrePlazo.Cumplir)]
    [InlineData("OfertaExpirada", OperacionSobrePlazo.Anular)]
    public void LaRespuestaALaOferta_CumpleOAnulaElPlazo(string evento, OperacionSobrePlazo operacion)
    {
        var oferta = Guid.NewGuid();
        Catalogo.Traducir(evento, Json(new { ofertaId = oferta })).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Operacion = operacion, Tipo = TipoDePlazo.RespuestaAOferta, ReferenciaId = oferta });
    }

    [Fact]
    public void CompromisoRequerido_AbreElPlazoDelBecario() =>
        Catalogo.Traducir("CompromisoRequerido", Json(new
        {
            compromisoId = Guid.NewGuid(), becarioId = Guid.NewGuid(), programaId = Guid.NewGuid(),
            fechaLimiteDeEntrega = DateTimeOffset.UtcNow
        })).Single().TipoDeResponsable.Should().Be(TipoDeDestinatario.Becario);

    [Fact]
    public void SinLaFechaLimite_ElEventoEsIlegible() =>
        FluentActions.Invoking(() => Catalogo.Traducir("OfertaEmitida",
                Json(new { ofertaId = Guid.NewGuid(), postulanteId = Guid.NewGuid(), programaId = Guid.NewGuid() })))
            .Should().Throw<FormatException>();

    [Fact]
    public void UnEventoQueNoTocaPlazos_NoSeConoce() => Catalogo.Conoce("DesembolsoPagado").Should().BeFalse();

    [Fact]
    public void HU_64_EvaluadorAsignado_LeeLoteIdOpcional()
    {
        var lote = Guid.NewGuid();
        object Evento(Guid? loteId) => new
        {
            evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = Guid.NewGuid() },
            cicloId = new { valor = Guid.NewGuid() }, postulacionId = new { valor = Guid.NewGuid() },
            evaluadorId = new { valor = Guid.NewGuid() }, fechaLimite = DateTimeOffset.UtcNow, loteId
        };

        Catalogo.Traducir("EvaluadorAsignado", Json(Evento(lote))).Should().ContainSingle()
            .Which.LoteId.Should().Be(lote);
        Catalogo.Traducir("EvaluadorAsignado", Json(Evento(null))).Should().ContainSingle()
            .Which.LoteId.Should().BeNull();
    }

    [Fact]
    public void CA_63_4_PeriodoDeReporteAbierto_LeePeriodoFechaSoloDiaEIdentidadDeterministica()
    {
        var programa = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();

        var accion = Catalogo.Traducir("PeriodoDeReporteAbierto", Json(new
        {
            periodoAcademicoId = periodoAcademico, periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20",
            programaId = programa
        })).Should().ContainSingle().Subject;

        accion.Operacion.Should().Be(OperacionSobrePlazo.AbrirParaBecasVigentes);
        accion.Tipo.Should().Be(TipoDePlazo.ReporteAcademico);
        accion.ProgramaIdOpcional.Should().Be(programa);
        accion.ProgramaId.Should().Be(programa);
        accion.Periodo.Should().Be("2027-1");
        accion.FechaSoloDia.Should().Be(new DateOnly(2027, 3, 20));
        accion.PeriodoAcademicoId.Should().Be(periodoAcademico);
        accion.TipoDeResponsable.Should().Be(TipoDeDestinatario.Becario);
    }

    [Fact]
    public void CA_63_4_PeriodoDeReporteAbierto_SinProgramaEsAperturaGlobal()
    {
        var accion = Catalogo.Traducir("PeriodoDeReporteAbierto", Json(new
        {
            periodoAcademicoId = Guid.NewGuid(), periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20"
        })).Should().ContainSingle().Subject;

        accion.Operacion.Should().Be(OperacionSobrePlazo.AbrirParaBecasVigentes);
        accion.ProgramaIdOpcional.Should().BeNull();
        accion.FechaSoloDia.Should().Be(new DateOnly(2027, 3, 20));
    }

    [Fact]
    public void PeriodoDeReporteAbierto_ProgramaGuidEmpty_EsInvalido()
    {
        FluentActions.Invoking(() => Catalogo.Traducir("PeriodoDeReporteAbierto", Json(new
        {
            periodoAcademicoId = Guid.NewGuid(), periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20",
            programaId = Guid.Empty
        }))).Should().Throw<FormatException>();
    }

    [Fact]
    public void CA_63_4_PeriodoDeReporteAbierto_SinPeriodoOFechaLimite_EsIlegible()
    {
        FluentActions.Invoking(() => Catalogo.Traducir("PeriodoDeReporteAbierto", Json(new
        {
            periodoAcademicoId = Guid.NewGuid(), fechaLimiteDeEntrega = "2027-03-20"
        }))).Should().Throw<FormatException>();
        FluentActions.Invoking(() => Catalogo.Traducir("PeriodoDeReporteAbierto", Json(new
        {
            periodoAcademicoId = Guid.NewGuid(), periodo = "2027-1"
        }))).Should().Throw<FormatException>();
    }

    [Fact]
    public void VentanaDeRenovacionAbierta_UsaElCierreHastaYElPrograma()
    {
        var programa = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        var hasta = new DateTimeOffset(2027, 2, 15, 3, 59, 59, TimeSpan.Zero);

        var accion = Catalogo.Traducir("VentanaDeRenovacionAbierta", Json(new
        {
            programaId = programa, periodoAcademicoId = periodoAcademico, periodo = "2026-2",
            desde = new DateTimeOffset(2027, 1, 15, 4, 0, 0, TimeSpan.Zero), hasta, version = 1
        })).Should().ContainSingle().Subject;

        accion.Operacion.Should().Be(OperacionSobrePlazo.AbrirParaBecasVigentes);
        accion.Tipo.Should().Be(TipoDePlazo.VentanaDeRenovacion);
        accion.ProgramaIdOpcional.Should().Be(programa);
        accion.ProgramaId.Should().Be(programa);
        accion.Periodo.Should().Be("2026-2");
        accion.FechaLimite.Should().Be(hasta);
        accion.FechaSoloDia.Should().BeNull();
        accion.PeriodoAcademicoId.Should().Be(periodoAcademico);
    }

    [Theory]
    [InlineData("ReporteAcademicoRecibido")]
    [InlineData("ReporteAcademicoTardio")]
    [InlineData("ReporteAcademicoCertificadoPorUniversidad")]
    public void CA_63_5_ReporteRecibidoTardioOCertificado_CumpleReporteAcademico(string tipo)
    {
        var beca = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();

        var accion = Catalogo.Traducir(tipo, Json(new
        {
            becaId = beca, becarioId = Guid.NewGuid(), periodoAcademicoId = periodoAcademico, periodo = "2026-2",
            promedio = 18.5m
        })).Should().ContainSingle().Subject;

        accion.Operacion.Should().Be(OperacionSobrePlazo.Cumplir);
        accion.Tipo.Should().Be(TipoDePlazo.ReporteAcademico);
        accion.ReferenciaId.Should().Be(CatalogoDePlazos.ReferenciaDeReporteAcademico(beca, periodoAcademico));
    }

    [Fact]
    public void RenovacionSolicitada_CumpleVentanaDeRenovacion()
    {
        var beca = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();

        var accion = Catalogo.Traducir("RenovacionSolicitada", Json(new
        {
            renovacionId = Guid.NewGuid(), becaId = beca, becarioId = Guid.NewGuid(),
            programaId = Guid.NewGuid(), periodoAcademicoId = periodoAcademico, periodo = "2026-2"
        })).Should().ContainSingle().Subject;

        accion.Operacion.Should().Be(OperacionSobrePlazo.Cumplir);
        accion.Tipo.Should().Be(TipoDePlazo.VentanaDeRenovacion);
        accion.ReferenciaId.Should().Be(CatalogoDePlazos.ReferenciaDeVentanaDeRenovacion(beca, periodoAcademico));
    }

    [Fact]
    public void ReferenciasDeterministicas_UsanSha256YNoDependenDelTipo()
    {
        var beca = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var periodo = Guid.Parse("77777777-7777-7777-7777-777777777777");
        var esperadaReporte = new Guid(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"reporte-academico|{beca:N}|{periodo:N}")).AsSpan(0, 16));
        var esperadaVentana = new Guid(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"ventana-renovacion|{beca:N}|{periodo:N}")).AsSpan(0, 16));

        CatalogoDePlazos.ReferenciaDeReporteAcademico(beca, periodo).Should().Be(esperadaReporte);
        CatalogoDePlazos.ReferenciaDeVentanaDeRenovacion(beca, periodo).Should().Be(esperadaVentana);
        esperadaReporte.Should().NotBe(esperadaVentana);
    }

    [Theory]
    [InlineData("BecaRevocada")]
    [InlineData("BecaConcluida")]
    public void Tarea_3_3_BecaTerminada_AnulaPorBecarioConProgramaOpcional(string tipo)
    {
        var becario = Guid.NewGuid();
        var programa = Guid.NewGuid();

        var conPrograma = Catalogo.Traducir(tipo, Json(new
        {
            becaId = Guid.NewGuid(), becarioId = becario, programaId = programa, motivo = "Fin"
        })).Should().ContainSingle().Subject;
        conPrograma.Operacion.Should().Be(OperacionSobrePlazo.AnularPorBecario);
        conPrograma.ResponsableId.Should().Be(becario);
        conPrograma.ProgramaId.Should().Be(programa);

        var sinPrograma = Catalogo.Traducir(tipo, Json(new
        {
            becaId = Guid.NewGuid(), becarioId = becario, motivo = "Fin"
        })).Should().ContainSingle().Subject;
        sinPrograma.Operacion.Should().Be(OperacionSobrePlazo.AnularPorBecario);
        sinPrograma.ResponsableId.Should().Be(becario);
        sinPrograma.ProgramaId.Should().Be(Guid.Empty);
    }

    [Fact]
    public void CA_63_4_ContenidoDeRecordatorio_ReporteAcademicoYRenovacionMuestranPeriodo()
    {
        var ahora = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var fechaLocal = new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.FromHours(-4));
        var becario = Guid.NewGuid();
        var reporte = Plazo.Abrir(TipoDePlazo.ReporteAcademico, TipoDeDestinatario.Becario, becario,
            Guid.NewGuid(), Guid.NewGuid(), fechaLocal, ahora, "2027-1").Valor;
        var ventana = Plazo.Abrir(TipoDePlazo.VentanaDeRenovacion, TipoDeDestinatario.Becario, becario,
            Guid.NewGuid(), Guid.NewGuid(), fechaLocal, ahora, "2027-1").Valor;

        var contenidoReporte = ContenidoDeRecordatorios.Para(reporte, 7, fechaLocal);
        contenidoReporte.QueOcurrio.Should().Contain("Reporte académico 2027-1")
            .And.Contain("20/03/2027").And.Contain("Faltan 7 días");
        contenidoReporte.Enlace.Should().Be("/beca/seguimiento");
        var contenidoVentana = ContenidoDeRecordatorios.Para(ventana, 2, fechaLocal);
        contenidoVentana.QueOcurrio.Should().Contain("renovación de su beca (2027-1)");
    }
}

public class ManejadoresDeRecordatoriosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Programa = Guid.NewGuid();

    private readonly List<Plazo> _plazos = new();
    private readonly List<Notificacion> _notificaciones = new();
    private readonly List<BecaVigente> _becas = new();
    private readonly IPoliticasDeComunicacionRepository _politicas = Substitute.For<IPoliticasDeComunicacionRepository>();
    private readonly IDirectorioDeDestinatarios _directorio = Substitute.For<IDirectorioDeDestinatarios>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IAutorizacion _autorizacion = Substitute.For<IAutorizacion>();
    private readonly IPlazosRepository _plazosRepo;
    private readonly IBecasVigentesParaPlazos _becasVigentes = Substitute.For<IBecasVigentesParaPlazos>();
    private readonly IHorarioDeLaFundacion _horario = Substitute.For<IHorarioDeLaFundacion>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly ManejadoresDeRecordatorios _manejadores;

    public ManejadoresDeRecordatoriosTests()
    {
        _plazosRepo = Substitute.For<IPlazosRepository>();
        _plazosRepo.When(r => r.Agregar(Arg.Any<Plazo>())).Do(c => _plazos.Add(c.Arg<Plazo>()));
        _plazosRepo.PendientesDeAsync(Arg.Any<TipoDePlazo>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Where(p => p.Tipo == c.Arg<TipoDePlazo>() && p.ReferenciaId == c.Arg<Guid>()
                                             && p.Estado == EstadoDePlazo.Pendiente).ToList());
        _plazosRepo.ExisteCumplidoAsync(Arg.Any<TipoDePlazo>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Any(p => p.Tipo == c.Arg<TipoDePlazo>() && p.ReferenciaId == c.Arg<Guid>()
                                           && p.Estado == EstadoDePlazo.Cumplido));
        _plazosRepo.PendientesDelBecarioAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Where(p => p.Estado == EstadoDePlazo.Pendiente
                                             && p.TipoDeResponsable == TipoDeDestinatario.Becario
                                             && p.ResponsableId == c.Arg<Guid>()
                                             && (c.ArgAt<Guid?>(1) is null || p.ProgramaId == c.ArgAt<Guid?>(1)))
                .ToList());
        _plazosRepo.PendientesDelComiteDelResponsableAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Where(p => p.Tipo == TipoDePlazo.RevisionDelComite
                                             && p.ResponsableId == c.Arg<Guid>()
                                             && p.Estado == EstadoDePlazo.Pendiente).ToList());
        _plazosRepo.ObtenerAsync(Arg.Any<PlazoId>(), Arg.Any<CancellationToken>()).Returns(c => _plazos.SingleOrDefault(p => p.Id == c.Arg<PlazoId>()));
        _becasVigentes.VigentesAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(c =>
            {
                var programaId = c.ArgAt<Guid?>(0);
                return _becas.Where(b => programaId is null || b.ProgramaId == programaId).ToList();
            });

        var notificaciones = Substitute.For<INotificacionesRepository>();
        notificaciones.When(r => r.Agregar(Arg.Any<Notificacion>())).Do(c => _notificaciones.Add(c.Arg<Notificacion>()));
        _directorio.ResolverAsync(Arg.Any<DestinatarioSolicitado>(), Arg.Any<CancellationToken>()).Returns(c =>
            Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[]
            {
                new DestinatarioResuelto(new UsuarioId(c.Arg<DestinatarioSolicitado>().Id!.Value), TipoDeDestinatario.Postulante, "Ana", "ana@prueba.test")
            }));
        var canales = Substitute.For<ICanalesDelPrograma>();
        canales.AdicionalesAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<Canal>());
        _horario.Hoy.Returns(DateOnly.FromDateTime(Ahora.UtcDateTime));
        _horario.ALaHoraLocal(Arg.Any<DateTimeOffset>()).Returns(c => c.Arg<DateTimeOffset>());
        _horario.FinDelDiaLocal(Arg.Any<DateOnly>()).Returns(c =>
            new DateTimeOffset(c.Arg<DateOnly>().ToDateTime(new TimeOnly(23, 59)), TimeSpan.FromHours(-4)).ToUniversalTime());
        _reloj.Ahora.Returns(Ahora);

        _politicas.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PoliticaDeComunicacion?>(null));
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(Result.Exito(ci.ArgAt<string>(1) == "Direccion"
                ? new ContextoDeAcceso(true, "Direccion",
                    new HashSet<string> { PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma }, true, Array.Empty<Guid>())
                : ContextoDeAcceso.SinAcceso)));

        _manejadores = new ManejadoresDeRecordatorios(new CatalogoDePlazos(), _plazosRepo, _politicas, notificaciones, _directorio,
            canales, _horario, _usuario, _reloj, _autorizacion, _becasVigentes);
    }

    private static JsonElement Oferta(Guid oferta, DateTimeOffset limite) => JsonSerializer.SerializeToElement(new
    {
        ofertaId = oferta, postulanteId = Guid.NewGuid(), programaId = Programa, fechaLimiteDeRespuesta = limite
    }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private async Task<Plazo> AbrirOferta(DateTimeOffset limite)
    {
        var oferta = Guid.NewGuid();
        (await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "OfertaEmitida", Oferta(oferta, limite)), default))
            .Valor.Should().Be(1);
        return _plazos.Single(p => p.ReferenciaId == oferta);
    }

    [Fact]
    public async Task ElMismoEventoDosVeces_AbreUnSoloPlazo()
    {
        var oferta = Guid.NewGuid();
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "OfertaEmitida", Oferta(oferta, Ahora.AddDays(7))), default);
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "OfertaEmitida", Oferta(oferta, Ahora.AddDays(7))), default);

        _plazos.Should().ContainSingle();
    }

    [Fact]
    public async Task CA_63_1_SieteDiasAntes_CreaElRecordatorioYLoAnota()
    {
        var plazo = await AbrirOferta(Ahora.AddDays(7));

        (await _manejadores.Handle(new RecordarPlazo(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        var notificacion = _notificaciones.Should().ContainSingle().Subject;
        notificacion.Tipo.Should().Be("RecordatorioRespuestaAOferta");
        notificacion.Contenido.QueOcurrio.Should().Contain("Faltan 7 días");
        notificacion.Contenido.Accion.FechaLimite.Should().Be(Ahora.AddDays(7));
        plazo.RecordatoriosEnviados.Should().Equal(7);
        (await _manejadores.Handle(new RecordarPlazo(plazo.Id.Valor), default)).Valor.Should().BeFalse();
    }

    [Fact]
    public async Task FA_1_UnPlazoCumplido_NoSeRecuerda()
    {
        var plazo = await AbrirOferta(Ahora.AddDays(2));
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "OfertaAceptada",
            JsonSerializer.SerializeToElement(new { ofertaId = plazo.ReferenciaId })), default);

        (await _manejadores.Handle(new RecordarPlazo(plazo.Id.Valor), default)).Valor.Should().BeFalse();
        _notificaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task Recordatorios_ProgramaConAntelaciones_UsaLasAntelacionesDelPrograma()
    {
        var politica = PoliticaDeComunicacion.PorDefecto(Programa, Ahora.AddDays(-10));
        politica.CambiarAntelaciones(new[] { 5 }, DateOnly.FromDateTime(Ahora.AddDays(-5).UtcDateTime), Ahora.AddDays(-5));
        _politicas.ObtenerAsync(Programa, Arg.Any<CancellationToken>()).Returns(politica);

        var sieteDias = await AbrirOferta(Ahora.AddDays(7));
        var cincoDias = await AbrirOferta(Ahora.AddDays(5));

        (await _manejadores.Handle(new RecordarPlazo(sieteDias.Id.Valor), default)).Valor.Should().BeFalse();
        (await _manejadores.Handle(new RecordarPlazo(cincoDias.Id.Valor), default)).Valor.Should().BeTrue();
    }

    [Fact]
    public async Task CambiarAntelaciones_LaDireccionPuede()
    {
        _usuario.Rol.Returns("Direccion");

        var resultado = await _manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default);

        resultado.Valor.Antelaciones.Should().Equal(3);
        resultado.Valor.AntelacionesDeHoy.Should().Equal(7, 2);
        resultado.Valor.VigenteDesde.Should().Be(DateOnly.FromDateTime(Ahora.AddDays(1).UtcDateTime));
        _politicas.Received(1).Agregar(Arg.Any<PoliticaDeComunicacion>());
    }

    [Fact]
    public async Task CambiarAntelaciones_UnCoordinadorDeOtroPrograma_NoPuede()
    {
        _usuario.Rol.Returns("Coordinador");
        _usuario.Id.Returns(UsuarioId.Nuevo());

        (await _manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default))
            .Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task CambiarAntelaciones_ElCoordinadorDelPrograma_Puede()
    {
        var coordinador = Guid.NewGuid();
        _usuario.Rol.Returns("Coordinador");
        _usuario.Id.Returns(new UsuarioId(coordinador));
        _directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(Programa), Arg.Any<CancellationToken>()).Returns(
            Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[]
            {
                new DestinatarioResuelto(new UsuarioId(coordinador), TipoDeDestinatario.Interno, "Coordinador", null)
            }));
        _autorizacion.ObtenerAsync(new UsuarioId(coordinador), "Coordinador", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(new ContextoDeAcceso(true, "Coordinador",
                new HashSet<string> { PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma }, false, new[] { Programa }))));

        (await _manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default)).EsExito.Should().BeTrue();
    }

    private static JsonElement Json(object valor) => JsonSerializer.SerializeToElement(valor, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public async Task CA_63_4_PeriodoDeReporteAbierto_AbrePlazoAFinDelDiaConPeriodoYRecordatorio()
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        _becas.Add(new BecaVigente(beca, becario, Programa));

        var resultado = await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "PeriodoDeReporteAbierto", Json(new
        {
            periodoAcademicoId = periodoAcademico, periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20",
            programaId = Programa
        })), default);

        resultado.Valor.Should().Be(1);
        var plazo = _plazos.Should().ContainSingle().Subject;
        plazo.Tipo.Should().Be(TipoDePlazo.ReporteAcademico);
        plazo.TipoDeResponsable.Should().Be(TipoDeDestinatario.Becario);
        plazo.ResponsableId.Should().Be(becario);
        plazo.ProgramaId.Should().Be(Programa);
        plazo.ReferenciaId.Should().Be(CatalogoDePlazos.ReferenciaDeReporteAcademico(beca, periodoAcademico));
        plazo.Periodo.Should().Be("2027-1");
        plazo.FechaLimite.Should().Be(new DateTimeOffset(2027, 3, 21, 3, 59, 0, TimeSpan.Zero));

        _horario.Hoy.Returns(new DateOnly(2027, 3, 13));
        _reloj.Ahora.Returns(new DateTimeOffset(2027, 3, 13, 12, 0, 0, TimeSpan.Zero));
        _horario.ALaHoraLocal(Arg.Any<DateTimeOffset>())
            .Returns(new DateTimeOffset(2027, 3, 20, 23, 59, 0, TimeSpan.FromHours(-4)));
        (await _manejadores.Handle(new RecordarPlazo(plazo.Id.Valor), default)).Valor.Should().BeTrue();
        _notificaciones.Should().ContainSingle().Which.Contenido.QueOcurrio
            .Should().Contain("Reporte académico 2027-1").And.Contain("20/03/2027");
    }

    [Fact]
    public async Task CA_63_4_PeriodoDeReporteAbierto_SinProgramaAbreParaTodasLasBecasVigentes()
    {
        var becaA = Guid.NewGuid();
        var becaB = Guid.NewGuid();
        _becas.Add(new BecaVigente(becaA, Guid.NewGuid(), Guid.NewGuid()));
        _becas.Add(new BecaVigente(becaB, Guid.NewGuid(), Guid.NewGuid()));

        var resultado = await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "PeriodoDeReporteAbierto", Json(new
        {
            periodoAcademicoId = Guid.NewGuid(), periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20"
        })), default);

        resultado.EsExito.Should().BeTrue();
        _plazos.Should().HaveCount(2).And.OnlyContain(p => p.Tipo == TipoDePlazo.ReporteAcademico);
        await _becasVigentes.Received().VigentesAsync(null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PeriodoDeReporteAbierto_ProgramaGuidEmpty_DevuelveErrorDeValidacion()
    {
        var resultado = await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "PeriodoDeReporteAbierto", Json(new
        {
            periodoAcademicoId = Guid.NewGuid(), periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20",
            programaId = Guid.Empty
        })), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().StartWith("Validacion.");
        _plazos.Should().BeEmpty();
    }

    [Fact]
    public async Task VentanaDeRenovacionAbierta_AbreYRenovacionSolicitadaCumple()
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        var hasta = new DateTimeOffset(2027, 2, 15, 3, 59, 59, TimeSpan.Zero);
        _becas.Add(new BecaVigente(beca, becario, Programa));

        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "VentanaDeRenovacionAbierta", Json(new
        {
            programaId = Programa, periodoAcademicoId = periodoAcademico, periodo = "2026-2",
            desde = new DateTimeOffset(2027, 1, 15, 4, 0, 0, TimeSpan.Zero), hasta, version = 1
        })), default);

        var plazo = _plazos.Should().ContainSingle().Subject;
        plazo.Tipo.Should().Be(TipoDePlazo.VentanaDeRenovacion);
        plazo.ReferenciaId.Should().Be(CatalogoDePlazos.ReferenciaDeVentanaDeRenovacion(beca, periodoAcademico));
        plazo.Periodo.Should().Be("2026-2");
        plazo.FechaLimite.Should().Be(hasta);

        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "RenovacionSolicitada", Json(new
        {
            renovacionId = Guid.NewGuid(), becaId = beca, becarioId = becario, programaId = Programa,
            periodoAcademicoId = periodoAcademico, periodo = "2026-2"
        })), default);

        plazo.Estado.Should().Be(EstadoDePlazo.Cumplido);
    }

    [Theory]
    [InlineData("ReporteAcademicoRecibido")]
    [InlineData("ReporteAcademicoTardio")]
    [InlineData("ReporteAcademicoCertificadoPorUniversidad")]
    public async Task CA_63_5_ReporteRecibidoTardioOCertificado_CumpleYNoSeReabreAlReenviarApertura(string tipoEvento)
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var periodoAcademico = Guid.NewGuid();
        _becas.Add(new BecaVigente(beca, becario, Programa));
        object Apertura() => new
        {
            periodoAcademicoId = periodoAcademico, periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20",
            programaId = Programa
        };
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "PeriodoDeReporteAbierto", Json(Apertura())), default);

        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), tipoEvento, Json(new
        {
            becaId = beca, becarioId = becario, programaId = Programa, periodoAcademicoId = periodoAcademico,
            periodo = "2027-1", promedio = 18.5m
        })), default);

        var plazo = _plazos.Should().ContainSingle().Subject;
        plazo.Estado.Should().Be(EstadoDePlazo.Cumplido);

        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "PeriodoDeReporteAbierto", Json(Apertura())), default);

        _plazos.Should().ContainSingle().Which.Estado.Should().Be(EstadoDePlazo.Cumplido);
        _plazos.Should().NotContain(p => p.Estado == EstadoDePlazo.Pendiente);
    }

    [Fact]
    public async Task Tarea_3_3_BecaRevocadaSinProgramaId_AnulaSoloPlazosPendientesDelBecario()
    {
        var becario = Guid.NewGuid();
        var otroBecario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var delBecario = new[]
        {
            Plazo.Abrir(TipoDePlazo.Compromiso, TipoDeDestinatario.Becario, becario, Guid.NewGuid(), programa, Ahora.AddDays(5), Ahora).Valor,
            Plazo.Abrir(TipoDePlazo.ReporteAcademico, TipoDeDestinatario.Becario, becario, Guid.NewGuid(), programa, Ahora.AddDays(5), Ahora).Valor,
            Plazo.Abrir(TipoDePlazo.VentanaDeRenovacion, TipoDeDestinatario.Becario, becario, Guid.NewGuid(), programa, Ahora.AddDays(5), Ahora).Valor
        };
        var ajeno = Plazo.Abrir(TipoDePlazo.Compromiso, TipoDeDestinatario.Becario, otroBecario, Guid.NewGuid(), programa, Ahora.AddDays(5), Ahora).Valor;
        var comite = Plazo.Abrir(TipoDePlazo.RevisionDelComite, TipoDeDestinatario.Interno, Guid.NewGuid(), Guid.NewGuid(), programa, Ahora.AddDays(5), Ahora).Valor;
        _plazos.AddRange(delBecario);
        _plazos.Add(ajeno);
        _plazos.Add(comite);

        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "BecaRevocada", Json(new
        {
            becaId = Guid.NewGuid(), becarioId = becario, motivo = "Incumplimiento"
        })), default);

        delBecario.Should().OnlyContain(p => p.Estado == EstadoDePlazo.Anulado);
        ajeno.Estado.Should().Be(EstadoDePlazo.Pendiente);
        comite.Estado.Should().Be(EstadoDePlazo.Pendiente);
    }

    [Fact]
    public async Task Tarea_3_3_BecaConcluida_AnulaLosPlazosPendientesDelBecarioEnSuPrograma()
    {
        var becario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var pendiente = Plazo.Abrir(TipoDePlazo.ReporteAcademico, TipoDeDestinatario.Becario, becario, Guid.NewGuid(),
            programa, Ahora.AddDays(5), Ahora).Valor;
        var deOtroPrograma = Plazo.Abrir(TipoDePlazo.Compromiso, TipoDeDestinatario.Becario, becario, Guid.NewGuid(),
            Guid.NewGuid(), Ahora.AddDays(5), Ahora).Valor;
        _plazos.Add(pendiente);
        _plazos.Add(deOtroPrograma);

        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "BecaConcluida", Json(new
        {
            becaId = Guid.NewGuid(), becarioId = becario, programaId = programa, motivo = "Fin del periodo"
        })), default);

        pendiente.Estado.Should().Be(EstadoDePlazo.Anulado);
        deOtroPrograma.Estado.Should().Be(EstadoDePlazo.Pendiente);
    }
}

public class ComiteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Programa = Guid.NewGuid();
    private static readonly Guid Ciclo = Guid.NewGuid();

    private readonly List<Plazo> _plazos = new();
    private readonly List<Notificacion> _notificaciones = new();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly ManejadoresDeRecordatorios _manejadores;

    public ComiteTests()
    {
        var plazos = Substitute.For<IPlazosRepository>();
        plazos.When(r => r.Agregar(Arg.Any<Plazo>())).Do(c => _plazos.Add(c.Arg<Plazo>()));
        plazos.PendientesDeAsync(Arg.Any<TipoDePlazo>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Where(p => p.Tipo == c.Arg<TipoDePlazo>() && p.ReferenciaId == c.Arg<Guid>()
                                             && p.Estado == EstadoDePlazo.Pendiente).ToList());
        plazos.PendientesConEvaluacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Where(p => p.Estado == EstadoDePlazo.Pendiente && p.Evaluaciones.Contains(c.Arg<Guid>())).ToList());
        plazos.ObtenerAsync(Arg.Any<PlazoId>(), Arg.Any<CancellationToken>()).Returns(c => _plazos.SingleOrDefault(p => p.Id == c.Arg<PlazoId>()));
        var notificaciones = Substitute.For<INotificacionesRepository>();
        notificaciones.When(r => r.Agregar(Arg.Any<Notificacion>())).Do(c => _notificaciones.Add(c.Arg<Notificacion>()));
        var directorio = Substitute.For<IDirectorioDeDestinatarios>();
        directorio.ResolverAsync(Arg.Any<DestinatarioSolicitado>(), Arg.Any<CancellationToken>()).Returns(c =>
            Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[]
            {
                new DestinatarioResuelto(new UsuarioId(c.Arg<DestinatarioSolicitado>().Id!.Value), TipoDeDestinatario.Interno, "Marta", "marta@prueba.test")
            }));
        var canales = Substitute.For<ICanalesDelPrograma>();
        canales.AdicionalesAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<Canal>());
        var horario = Substitute.For<IHorarioDeLaFundacion>();
        horario.ALaHoraLocal(Arg.Any<DateTimeOffset>()).Returns(c => c.Arg<DateTimeOffset>());
        _reloj.Ahora.Returns(Ahora);
        _manejadores = new ManejadoresDeRecordatorios(new CatalogoDePlazos(), plazos, Substitute.For<IPoliticasDeComunicacionRepository>(),
            notificaciones, directorio, canales, horario, Substitute.For<IUsuarioActual>(), _reloj, Substitute.For<IAutorizacion>());
    }

    private Task Asignar(Guid evaluador, Guid evaluacion, Guid postulacion, Guid? loteId = null) => _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(),
        "EvaluadorAsignado", JsonSerializer.SerializeToElement(new
        {
            evaluacionId = new { valor = evaluacion }, programaId = new { valor = Programa }, cicloId = new { valor = Ciclo },
            postulacionId = new { valor = postulacion }, evaluadorId = new { valor = evaluador }, fechaLimite = Ahora.AddDays(5),
            loteId
        })), default);

    [Fact]
    public async Task CA_64_1_UnLoteConDosEvaluadores_UnAvisoPorEvaluadorSinDatosDelPostulante()
    {
        var marta = Guid.NewGuid();
        var luis = Guid.NewGuid();
        var postulaciones = Enumerable.Range(0, 9).Select(_ => Guid.NewGuid()).ToList();
        for (var i = 0; i < 8; i++)
            await Asignar(marta, Guid.NewGuid(), postulaciones[i]);
        await Asignar(luis, Guid.NewGuid(), postulaciones[8]);
        _plazos.Should().HaveCount(2);

        _reloj.Ahora.Returns(Ahora.AddMinutes(2));
        foreach (var plazo in _plazos.ToList())
            (await _manejadores.Handle(new AvisarAsignacionesAlComite(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        _notificaciones.Should().HaveCount(2).And.OnlyContain(n => n.Tipo == ContenidoDeRecordatorios.TipoAvisoDeAsignaciones);
        _notificaciones.Single(n => n.Destinatario.CuentaId.Valor == marta).Contenido.QueOcurrio.Should().Contain("8 postulaciones");
        _notificaciones.Should().OnlyContain(n => postulaciones.All(p => !n.Contenido.QueOcurrio.Contains(p.ToString())));
    }

    [Fact]
    public async Task EvaluacionEnviada_RestaPendientesYAl24HorasRecuerdaConUrgenciaYCopiaAlCoordinador()
    {
        var marta = Guid.NewGuid();
        var enviada = Guid.NewGuid();
        await Asignar(marta, enviada, Guid.NewGuid());
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid());
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "EvaluacionEnviada",
            JsonSerializer.SerializeToElement(new { evaluacionId = new { valor = enviada } })), default);
        var plazo = _plazos.Single();
        plazo.Pendientes.Should().Be(1);

        _reloj.Ahora.Returns(Ahora.AddDays(5).AddHours(-23));
        (await _manejadores.Handle(new RecordarAlComite(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        _notificaciones.Should().Contain(n => n.Tipo == ContenidoDeRecordatorios.TipoRecordatorioUrgenteDelComite
                                              && n.Contenido.QueOcurrio.Contains("1 evaluación sin enviar"));
        _notificaciones.Should().Contain(n => n.Tipo == ContenidoDeRecordatorios.TipoCopiaAlCoordinador
                                              && n.Destinatario.CuentaId.Valor == Programa);
        (await _manejadores.Handle(new RecordarAlComite(plazo.Id.Valor), default)).Valor.Should().BeFalse();
    }

    [Fact]
    public async Task ProcesoDiario_PlazosDelComite_NoLosRecuerda()
    {
        await Asignar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        (await _manejadores.Handle(new RecordarPlazo(_plazos.Single().Id.Valor), default)).Valor.Should().BeFalse();
    }

    [Fact]
    public async Task HU_64_DosLotesDistintos_GeneranAvisosSeparadosConClavesDeterministicas()
    {
        var marta = Guid.NewGuid();
        var loteA = Guid.NewGuid();
        var loteB = Guid.NewGuid();
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid(), loteA);
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid(), loteA);
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid(), loteB);
        var plazo = _plazos.Should().ContainSingle().Subject;

        _reloj.Ahora.Returns(Ahora.AddMinutes(2));
        (await _manejadores.Handle(new AvisarAsignacionesAlComite(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        _notificaciones.Should().HaveCount(2)
            .And.OnlyContain(n => n.Tipo == ContenidoDeRecordatorios.TipoAvisoDeAsignaciones);
        var claveA = new Guid(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{plazo.Id.Valor:N}|lote|{loteA:N}|1")).AsSpan(0, 16));
        var claveB = new Guid(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{plazo.Id.Valor:N}|lote|{loteB:N}|2")).AsSpan(0, 16));
        _notificaciones.Select(n => n.EventoOrigen.Id).Should().BeEquivalentTo(new[] { claveA, claveB });
        _notificaciones.Single(n => n.EventoOrigen.Id == claveA).Contenido.QueOcurrio.Should().Contain("2 postulaciones");
        _notificaciones.Single(n => n.EventoOrigen.Id == claveB).Contenido.QueOcurrio.Should().Contain("1 postulación");
        plazo.AsignacionesSinAvisar.Should().Be(0);
        plazo.AvisosEnviados.Should().Be(2);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>()
            .Select(e => (e.Cantidad, e.LoteId)).Should().BeEquivalentTo(new (int, Guid?)[]
            {
                (2, loteA), (1, loteB)
            });
    }

    [Fact]
    public async Task HU_64_SinLoteId_UsaLaClaveDeterministicaDeAvisoDeVentana()
    {
        var marta = Guid.NewGuid();
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid());
        var plazo = _plazos.Should().ContainSingle().Subject;

        _reloj.Ahora.Returns(Ahora.AddMinutes(2));
        (await _manejadores.Handle(new AvisarAsignacionesAlComite(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        var clave = new Guid(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{plazo.Id.Valor:N}|aviso|1")).AsSpan(0, 16));
        _notificaciones.Should().ContainSingle().Which.EventoOrigen.Id.Should().Be(clave);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>()
            .Should().ContainSingle(e => e.Cantidad == 1 && e.LoteId == null);
    }
}
