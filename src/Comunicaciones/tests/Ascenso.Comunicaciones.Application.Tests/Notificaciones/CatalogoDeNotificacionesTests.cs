using System.Text.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;

namespace Ascenso.Comunicaciones.Application.Tests.Notificaciones;

public class CatalogoDeNotificacionesTests
{
    private readonly CatalogoDeNotificaciones _catalogo = new();

    private static JsonElement Json(object contenido) => JsonSerializer.SerializeToElement(contenido, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void HU_77_AccesosDenegadosRepetidos_AvisaALaDireccion()
    {
        var solicitud = _catalogo.Traducir("AccesosDenegadosRepetidos", Json(new
        {
            usuarioId = Guid.NewGuid(), cantidad = 10, ventanaEnMinutos = 10, ocurridoEn = DateTimeOffset.UtcNow
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.ConRol("Direccion"));
        solicitud.QueOcurrio.Should().Be("Un usuario acumuló 10 accesos denegados en 10 minutos.");
        solicitud.AccionEsperada.Should().NotBeNull();
    }

    [Fact]
    public void HU_73_CuentaBloqueada_AvisaAlTitularSinDatosDelIntento()
    {
        var cuenta = Guid.NewGuid();
        var solicitud = _catalogo.Traducir("CuentaBloqueada", Json(new
        {
            cuentaId = cuenta, bloqueadaHasta = DateTimeOffset.UtcNow.AddMinutes(15), ocurridoEn = DateTimeOffset.UtcNow
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Postulante(cuenta));
        solicitud.QueOcurrio.Should().Contain("bloqueada");
        solicitud.AccionEsperada.Should().NotBeNull();
    }

    [Fact]
    public void HU_74_VerificacionEnDosPasosFallida_AvisaAlUsuarioDelPersonal()
    {
        var usuario = Guid.NewGuid();
        var solicitud = _catalogo.Traducir("VerificacionEnDosPasosFallida", Json(new
        {
            usuarioId = usuario, intentos = 5, bloqueadaHasta = DateTimeOffset.UtcNow.AddMinutes(15), ocurridoEn = DateTimeOffset.UtcNow
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(usuario));
        solicitud.QueOcurrio.Should().Contain("5 códigos").And.Contain("bloqueado");
    }

    [Fact]
    public void OfertaEmitida_AlPostulanteConAccionYFechaLimite()
    {
        var postulante = Guid.NewGuid();
        var limite = new DateTimeOffset(2026, 11, 30, 23, 59, 0, TimeSpan.Zero);

        var solicitud = _catalogo.Traducir("OfertaEmitida", Json(new
        {
            ofertaId = Guid.NewGuid(), programaId = Guid.NewGuid(), postulanteId = postulante, fechaLimiteDeRespuesta = limite,
            carta = "texto de la carta", montoPorPeriodo = 100m
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Postulante(postulante));
        solicitud.AccionEsperada.Should().Be("Acepte o rechace la oferta");
        solicitud.FechaLimite.Should().Be(limite);
        solicitud.ProgramaId.Should().NotBeNull();
    }

    [Fact]
    public void DesembolsoPagado_AlBecarioSinAccion_ConIdsTipadosComoObjeto()
    {
        var becario = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("DesembolsoPagado", Json(new
        {
            becaId = new { valor = Guid.NewGuid() }, becarioId = new { valor = becario }, monto = 1250.5m, moneda = "USD"
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becario));
        solicitud.AccionEsperada.Should().BeNull();
        solicitud.QueOcurrio.Should().Contain("USD");
    }

    [Fact]
    public void ConsentimientoOtorgado_ConfirmaAlBecarioLosDatosQueAutorizo()
    {
        var becario = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("ConsentimientoOtorgado", Json(new
        {
            becaId = Guid.NewGuid(), becarioId = becario, programaId = Guid.NewGuid(), datosAutorizados = new[] { "Nombre", "Carrera", "Testimonio" }
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becario));
        solicitud.QueOcurrio.Should().Contain("nombre, carrera y testimonio");
    }

    [Fact]
    public void ReporteDeImpactoEnviado_LlegaAlCorreoDelDonanteConElEnlace()
    {
        var donante = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("ReporteDeImpactoEnviado", Json(new
        {
            reporteDeImpactoId = Guid.NewGuid(), donanteId = donante, nombreDelDonante = "Fundación Amiga", correo = "contacto@amiga.org",
            periodo = "2026-2", archivo = "reporte.pdf", enlace = "https://ascenso.org/api/reporteria/reportes-de-impacto/enlaces/abc",
            venceEn = new DateTimeOffset(2027, 1, 20, 12, 0, 0, TimeSpan.Zero)
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Donante(donante, "Fundación Amiga", "contacto@amiga.org"));
        solicitud.QueOcurrio.Should().Contain("2026-2").And.Contain("enlaces/abc").And.Contain("20/01/2027");
    }

    [Fact]
    public void ReporteDeImpactoProgramadoSinEnvio_AvisaALaDireccion()
    {
        var solicitud = _catalogo.Traducir("ReporteDeImpactoGeneradoSinEnvio", Json(new
        {
            reporteDeImpactoId = Guid.NewGuid(), donanteId = Guid.NewGuid(), periodo = "2026-2", motivo = "sin correo"
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.ConRol("Direccion"));
        solicitud.AccionEsperada.Should().Contain("Actualice el contacto");
    }

    [Fact]
    public void ReporteInstitucionalExportado_SoloAvisaSiFueEnSegundoPlano()
    {
        var solicitante = Guid.NewGuid();
        var exportacion = Guid.NewGuid();
        object Evento(bool enSegundoPlano) => new
        {
            exportacionDeReporteId = exportacion, solicitanteId = solicitante, periodo = "todos", formato = "Csv", enSegundoPlano
        };

        _catalogo.Traducir("ReporteInstitucionalExportado", Json(Evento(false))).Should().BeEmpty();
        var solicitud = _catalogo.Traducir("ReporteInstitucionalExportado", Json(Evento(true))).Should().ContainSingle().Subject;
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(solicitante));
        solicitud.QueOcurrio.Should().Contain("CSV");
        solicitud.Enlace.Should().EndWith(exportacion.ToString());
    }

    [Fact]
    public void ExportacionDeReporteFallida_AvisaAlSolicitante()
    {
        var solicitante = Guid.NewGuid();
        var solicitud = _catalogo.Traducir("ExportacionDeReporteFallida", Json(new
        {
            exportacionDeReporteId = Guid.NewGuid(), solicitanteId = solicitante, motivo = "error"
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(solicitante));
    }

    [Fact]
    public void ExportacionParaAuditoriaGenerada_AlSolicitanteConElEnlaceYLosFaltantes()
    {
        var solicitante = Guid.NewGuid();
        var exportacion = Guid.NewGuid();
        var vence = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

        var solicitud = _catalogo.Traducir("ExportacionParaAuditoriaGenerada", Json(new
        {
            exportacionParaAuditoriaId = exportacion, solicitanteId = solicitante, documentosFaltantes = 2, venceEn = vence
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(solicitante));
        solicitud.QueOcurrio.Should().Contain("2 documento(s)");
        solicitud.FechaLimite.Should().Be(vence);
        solicitud.Enlace.Should().EndWith(exportacion.ToString());
    }

    [Fact]
    public void OfertaAceptada_AlPostulanteYAlCoordinadorDelPrograma()
    {
        var programa = Guid.NewGuid();

        var solicitudes = _catalogo.Traducir("OfertaAceptada", Json(new { postulanteId = Guid.NewGuid(), programaId = programa }));

        solicitudes.Select(s => s.Destinatario.Clase).Should().BeEquivalentTo(
            new[] { ClaseDeDestinatario.Postulante, ClaseDeDestinatario.CoordinadorDelPrograma });
    }

    [Fact]
    public void ListaDeEsperaConformada_UnaPorPostulanteConSuPosicion()
    {
        var solicitudes = _catalogo.Traducir("ListaDeEsperaConformada", Json(new
        {
            programaId = Guid.NewGuid(), vigenciaHasta = "2026-12-31",
            entradas = new[]
            {
                new { postulanteId = Guid.NewGuid(), posicion = 1, nombreDelPostulante = "A", puntajeConsolidado = 90m },
                new { postulanteId = Guid.NewGuid(), posicion = 2, nombreDelPostulante = "B", puntajeConsolidado = 85m }
            }
        }));

        solicitudes.Should().HaveCount(2);
        solicitudes[1].QueOcurrio.Should().Contain("posición 2").And.Contain("31/12/2026");
        solicitudes.Should().OnlyContain(s => !s.QueOcurrio.Contains("85"));
    }

    [Fact]
    public void RankingSinDiscrepancias_NoNotifica()
    {
        _catalogo.Traducir("RankingConsolidado", Json(new { programaId = Guid.NewGuid(), cantidadDeDiscrepancias = 0 }))
            .Should().BeEmpty();
    }

    [Fact]
    public void ElConflictoDelComite_LoManejaEvaluacion_NoSeNotificaAqui()
    {
        _catalogo.Traducir("ConflictoDeInteresDeclarado", Json(new { evaluadorId = Guid.NewGuid(), postulanteId = Guid.NewGuid() }))
            .Should().BeEmpty();
        _catalogo.Traducir("ConflictoDeInteresDeclarado", Json(new { declaranteId = Guid.NewGuid(), postulanteId = Guid.NewGuid() }))
            .Should().ContainSingle().Which.Destinatario.Should().Be(DestinatarioSolicitado.ConRol("Direccion"));
    }

    [Fact]
    public void EventoFueraDelCatalogo_NoGeneraSolicitudes()
    {
        _catalogo.Conoce("AporteRegistrado").Should().BeFalse();
        _catalogo.Traducir("AporteRegistrado", Json(new { monto = 10 })).Should().BeEmpty();
    }

    [Fact]
    public void EventoSinElCampoDelDestinatario_EsIlegible()
    {
        var traducir = () => _catalogo.Traducir("DesembolsoPagado", Json(new { monto = 1m, moneda = "USD" }));

        traducir.Should().Throw<FormatException>().WithMessage("*becarioId*");
    }
}
