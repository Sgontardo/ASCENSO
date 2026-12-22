using System.Text.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;

namespace Ascenso.Comunicaciones.Application.Tests.Notificaciones;

/// <summary>
/// RF-30 / HU-62: los 11 eventos pendientes del Área 5 se traducen con los payloads exactos de
/// TraductorDeEventosDeOutbox y AvanceDeConclusion, sin exponer promedio, obtenido ni justificación interna.
/// </summary>
public sealed class CatalogoDeNotificacionesArea5Tests
{
    private readonly CatalogoDeNotificaciones _catalogo = new();

    private static JsonElement Json(object contenido) =>
        JsonSerializer.SerializeToElement(contenido, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void ConsecuenciaDescartada_ConAvisarBecarioFalso_NoGeneraAvisos()
    {
        var becaId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("ConsecuenciaDescartada", Json(new
        {
            becaId, becarioId = Guid.NewGuid(), programaId = Guid.NewGuid(), periodo = "2026-2",
            original = "LlamadoDeAtencion", elegida = "Suspension", avisarBecario = false,
            condicionesIncumplidas = new[] { new { nombre = "Promedio", obtenido = 12.5m } }
        }));

        avisos.Should().BeEmpty();
    }

    [Fact]
    public void ConsecuenciaDescartada_ConPayloadDelArea5_NotificaAlBecarioSinObtenidoNiPromedio()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("ConsecuenciaDescartada", Json(new
        {
            becaId, becarioId, programaId = Guid.NewGuid(), periodo = "2026-2",
            original = "LlamadoDeAtencion", elegida = "Suspension", avisarBecario = true, instante = DateTimeOffset.UtcNow,
            condicionesIncumplidas = new[] { new { nombre = "Promedio", obtenido = 12.5m } },
            promedio = 16.8m
        }));

        var aviso = avisos.Should().ContainSingle().Subject;
        _catalogo.TituloDe("ConsecuenciaDescartada").Should().NotBeNullOrWhiteSpace();
        aviso.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becarioId));
        aviso.Enlace.Should().Be($"/becas/{becaId}/seguimiento");
        aviso.QueOcurrio.Should().Contain("2026-2").And.Contain("LlamadoDeAtencion")
            .And.NotContain("12.5").And.NotContain("16.8").And.NotContainEquivalentOf("promedio")
            .And.NotContainEquivalentOf("obtenido");
    }

    [Fact]
    public void RenovacionRechazada_ConMotivoDelArea5_NotificaAlBecario()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("RenovacionRechazada", Json(new
        {
            renovacionId = Guid.NewGuid(), becaId, becarioId, personaId = Guid.NewGuid(), programaId = Guid.NewGuid(),
            periodo = "2027-1", periodoAcademicoId = Guid.NewGuid(), motivo = "Documentación incompleta",
            avisarBecario = true, instante = DateTimeOffset.UtcNow, promedio = 11.2m
        }));

        var aviso = avisos.Should().ContainSingle().Subject;
        aviso.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becarioId));
        aviso.Enlace.Should().Be($"/becas/{becaId}/renovacion");
        aviso.QueOcurrio.Should().Contain("2027-1").And.Contain("Documentación incompleta")
            .And.NotContain("11.2");
    }

    [Fact]
    public void RenovacionNoSolicitada_ConProgramaYCoordinador_NotificaAlBecarioYAlResponsable()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("RenovacionNoSolicitada", Json(new
        {
            becaId, becarioId, personaId = Guid.NewGuid(), programaId, periodo = "2027-1",
            periodoAcademicoId = Guid.NewGuid(), coordinadorId, instante = DateTimeOffset.UtcNow
        }));

        avisos.Should().HaveCount(2);
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Becario(becarioId));
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Usuario(coordinadorId));
        avisos.Should().OnlyContain(a => a.Enlace == $"/becas/{becaId}/renovacion" && a.QueOcurrio.Contains("2027-1"));
    }

    [Fact]
    public void SolicitudTardiaAutorizada_SinBecarioId_NotificaAlTitularSinJustificacion()
    {
        var becaId = Guid.NewGuid();
        var plazo = new DateTimeOffset(2027, 2, 15, 23, 59, 0, TimeSpan.Zero);
        var avisos = _catalogo.Traducir("SolicitudTardiaAutorizada", Json(new
        {
            becaId, plazo, justificacion = "Justificación interna confidencial", instante = DateTimeOffset.UtcNow
        }));

        var aviso = avisos.Should().ContainSingle().Subject;
        aviso.Destinatario.Should().Be(DestinatarioSolicitado.TitularDeBeca(becaId));
        aviso.FechaLimite.Should().Be(plazo);
        aviso.Enlace.Should().Be($"/becas/{becaId}/renovacion");
        aviso.QueOcurrio.Should().NotContain("Justificación interna confidencial");
        aviso.AccionEsperada.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void SolicitudTardiaAutorizada_ConBecarioId_NotificaAlBecario()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("SolicitudTardiaAutorizada", Json(new
        {
            becaId, becarioId, plazo = DateTimeOffset.UtcNow.AddDays(3), justificacion = "Interna"
        }));

        avisos.Should().ContainSingle().Which.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becarioId));
    }

    [Fact]
    public void AvisoDeConclusion_ConRolAdministradorFinanciero_NotificaAlFinanciero()
    {
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var vence = new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero);
        var avisos = _catalogo.Traducir("AvisoDeConclusion", Json(new
        {
            aviso = "Gracia", becaId, programaId, periodoAcademicoId = Guid.NewGuid(), coordinadorId = Guid.NewGuid(),
            rol = "AdministradorFinanciero", excepcionAConclusionAutomatica = false, dia = "2027-01-15",
            vence, instante = DateTimeOffset.UtcNow
        }));

        var aviso = avisos.Should().ContainSingle().Subject;
        aviso.Destinatario.Should().Be(DestinatarioSolicitado.ConRol("AdministradorFinanciero"));
        aviso.Enlace.Should().Be("/desembolsos");
        aviso.QueOcurrio.Should().Contain("Gracia");
        aviso.FechaLimite.Should().Be(vence);
    }

    [Fact]
    public void AvisoDeConclusion_ConRolCoordinador_NotificaAlResponsableDeLaBeca()
    {
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("AvisoDeConclusion", Json(new
        {
            aviso = "Cierre", becaId, programaId, periodoAcademicoId = Guid.NewGuid(), coordinadorId,
            rol = "Coordinador", excepcionAConclusionAutomatica = true, dia = "2027-01-10",
            vence = (object?)null, instante = DateTimeOffset.UtcNow
        }));

        var aviso = avisos.Should().ContainSingle().Subject;
        aviso.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(coordinadorId));
        aviso.Enlace.Should().Be($"/becas/{becaId}");
        aviso.QueOcurrio.Should().Contain("Cierre");
    }

    [Fact]
    public void BecaConcluida_ConCausaYPeriodo_NotificaATresDestinatariosSinMotivo()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("BecaConcluida", Json(new
        {
            becaId, becarioId, personaId = Guid.NewGuid(), programaId = Guid.NewGuid(), periodo = "2026-2",
            periodoAcademicoId = Guid.NewGuid(), causa = "DuracionCumplida", motivo = "Justificación interna",
            versionDeEstado = 9L, versionFinancieraAnterior = 6L, instante = DateTimeOffset.UtcNow
        }));

        avisos.Should().HaveCount(3);
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Becario(becarioId) && a.Enlace == $"/becas/{becaId}");
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.ConRol("Direccion") && a.Enlace == $"/becas/{becaId}");
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.ConRol("AdministradorFinanciero") && a.Enlace == "/desembolsos");
        avisos.Should().OnlyContain(a => a.QueOcurrio.Contains("2026-2") && a.QueOcurrio.Contains("DuracionCumplida")
            && !a.QueOcurrio.Contains("Justificación interna"));
        CatalogoDeNotificaciones.EsAvisoDeFinOConciliacion("BecaConcluida").Should().BeFalse();
    }

    [Fact]
    public void PausaSolicitada_ConUrgenteYRango_NotificaAlBecarioYAlResponsable()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("PausaSolicitada", Json(new
        {
            solicitudId = Guid.NewGuid(), becaId, becarioId, personaId = Guid.NewGuid(), programaId, coordinadorId,
            inicio = "2027-02-01", fin = "2027-02-10", urgente = true, instante = DateTimeOffset.UtcNow
        }));

        avisos.Should().HaveCount(2);
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Becario(becarioId));
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Usuario(coordinadorId));
        avisos.Should().OnlyContain(a => a.Enlace == $"/becas/{becaId}/pausas"
            && a.QueOcurrio.Contains("01/02/2027") && a.QueOcurrio.Contains("10/02/2027"));
    }

    [Fact]
    public void SolicitudDePausaRetirada_ConPayloadDelArea5_NotificaAlBecarioYAlResponsable()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("SolicitudDePausaRetirada", Json(new
        {
            solicitudId = Guid.NewGuid(), becaId, becarioId, personaId = Guid.NewGuid(), programaId, coordinadorId = Guid.Empty,
            inicio = "2027-02-01", fin = "2027-02-10", instante = DateTimeOffset.UtcNow
        }));

        avisos.Should().HaveCount(2);
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Becario(becarioId));
        avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.CoordinadorDe(programaId));
        avisos.Should().OnlyContain(a => a.Enlace == $"/becas/{becaId}/pausas" && a.QueOcurrio.Contains("retir"));
    }

    [Fact]
    public void PausaAprobada_ConAccionEsperada_NotificaAlBecarioYAlFinanciero()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("PausaAprobada", Json(new
        {
            solicitudId = Guid.NewGuid(), becaId, becarioId, personaId = Guid.NewGuid(), programaId = Guid.NewGuid(),
            coordinadorId = Guid.NewGuid(), inicio = "2027-02-01", fin = "2027-02-10", instante = DateTimeOffset.UtcNow,
            motivo = "Pausa solicitada aprobada",
            accionEsperada = "presentar constancia de reincorporación y matrícula al terminar la pausa"
        }));

        avisos.Should().HaveCount(2);
        var delBecario = avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Becario(becarioId)).Subject;
        delBecario.Enlace.Should().Be($"/becas/{becaId}/pausas");
        delBecario.AccionEsperada.Should().Contain("constancia de reincorporación");
        delBecario.QueOcurrio.Should().Contain("01/02/2027").And.Contain("10/02/2027");
        var financiero = avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.ConRol("AdministradorFinanciero")).Subject;
        financiero.Enlace.Should().Be("/desembolsos");
    }

    [Fact]
    public void PausaRechazada_ConMotivoDelArea5_NotificaAlBecario()
    {
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("PausaRechazada", Json(new
        {
            solicitudId = Guid.NewGuid(), becaId, becarioId, personaId = Guid.NewGuid(), programaId = Guid.NewGuid(),
            coordinadorId = Guid.NewGuid(), inicio = "2027-02-01", fin = "2027-02-10",
            motivo = "Documento ilegible", instante = DateTimeOffset.UtcNow
        }));

        var aviso = avisos.Should().ContainSingle().Subject;
        aviso.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becarioId));
        aviso.Enlace.Should().Be($"/becas/{becaId}/pausas");
        aviso.QueOcurrio.Should().Contain("Documento ilegible");
    }

    [Fact]
    public void PausaNoAplicada_SinBecarioId_NotificaAlResponsableDeBeca()
    {
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("PausaNoAplicada", Json(new
        {
            solicitudId = Guid.NewGuid(), becaId, programaId, coordinadorId = Guid.Empty,
            inicio = "2027-02-01", fin = "2027-02-10", instante = DateTimeOffset.UtcNow,
            causa = "Plazo vencido", avisarCoordinador = true
        }));

        var aviso = avisos.Should().ContainSingle().Subject;
        aviso.Destinatario.Should().Be(DestinatarioSolicitado.CoordinadorDe(programaId));
        aviso.Enlace.Should().Be($"/becas/{becaId}/pausas");
        aviso.QueOcurrio.Should().Contain("Plazo vencido").And.Contain("01/02/2027");
    }
}
