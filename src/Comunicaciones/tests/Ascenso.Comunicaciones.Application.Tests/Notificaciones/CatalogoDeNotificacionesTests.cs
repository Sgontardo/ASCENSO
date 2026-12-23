using System.Text.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;

namespace Ascenso.Comunicaciones.Application.Tests.Notificaciones;

public class CatalogoDeNotificacionesTests
{
    private readonly CatalogoDeNotificaciones _catalogo = new();

    private static JsonElement Json(object contenido) => JsonSerializer.SerializeToElement(contenido, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void Catalogo_FinDeBeca_DistingueDecisionLegalDePagosYReservaElMotivoAlBecario()
    {
        var avisos = _catalogo.Traducir("BecaRevocada", Json(new { becaId = Guid.NewGuid(),
            becarioId = Guid.NewGuid(), motivo = "Motivo privado", causa = "Otra" }));
        Assert.Equal(3, avisos.Count);
        Assert.Single(avisos.Where(a => a.QueOcurrio.Contains("Motivo privado")));
        var financiero = avisos.Single(a => a.Destinatario == DestinatarioSolicitado.ConRol("AdministradorFinanciero"));
        Assert.Contains("revocación", financiero.QueOcurrio);
        Assert.Empty(_catalogo.Traducir("DesembolsosCanceladosPorFinDeBeca", Json(new { desembolsos = Array.Empty<object>() })));
        Assert.Empty(_catalogo.Traducir("DesembolsoCancelado", Json(new { causa = "Revocacion" })));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Catalogo_RevisionVencida_NotificaAlCoordinadorYEscalaADireccion(bool escalar, int cantidad)
    {
        var coordinadorId = Guid.NewGuid();
        var avisos = _catalogo.Traducir("RevisionDeSuspensionVencida", Json(new
        {
            coordinadorId, programaId = Guid.NewGuid(), nombreDelBecario = "Ana Pérez",
            nombreDelPrograma = "Beca académica", motivo = "Pausa", diasSuspendida = 20,
            enlace = "https://portal.example/becas/id", informarADireccion = escalar,
            accionEsperada = "Verifique el estatus académico."
        }));
        avisos.Should().HaveCount(cantidad);
        avisos[0].Destinatario.Should().Be(DestinatarioSolicitado.Usuario(coordinadorId));
        avisos[0].QueOcurrio.Should().Contain("Ana Pérez").And.Contain("Beca académica").And.Contain("20 días");
        avisos[0].AccionEsperada.Should().Contain("estatus académico");
        avisos[0].Enlace.Should().Be("https://portal.example/becas/id");
        if (escalar)
            avisos[1].Destinatario.Should().Be(DestinatarioSolicitado.ConRol("Direccion"));
    }

    [Theory]
    [InlineData("PostulacionRecibida", 1, "POS-2026-000001")]
    [InlineData("PostulacionEnVerificacion", 1, "verificación documental")]
    [InlineData("CicloDePostulacionCerrado", 1, "0 postulaciones en verificación")]
    [InlineData("DocumentoRechazado", 1, "Ilegible")]
    [InlineData("DocumentoReemplazado", 1, "ConstanciaAcademica")]
    [InlineData("DocumentoCargado", 1, "ConstanciaAcademica")]
    [InlineData("PostulacionEnEvaluacion", 2, "pasó a evaluación")]
    [InlineData("PostulacionNoElegible", 1, "Ilegible")]
    [InlineData("CompletitudDelCicloResuelta", 1, "25 postulaciones")]
    [InlineData("ResultadoNoElegibleAnulado", 1, "reabrió el plazo")]
    [InlineData("PostulacionRetirada", 2, "fue retirada")]
    public void Catalogo_HitosDePostulacionesConElSobreDelArea1_GeneranSusAvisos(string tipo, int cantidad, string mensaje)
    {
        var personaId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        var fechaLimiteSubsanacion = DateTimeOffset.UtcNow.AddDays(2);
        var solicitudes = _catalogo.Traducir(tipo, Json(new
        {
            personaId, coordinadorId, postulacionId, programaId = Guid.NewGuid(), fechaLimiteSubsanacion,
            numero = "POS-2026-000001", proximoPaso = "Verificación documental", totalEnVerificacion = 0,
            nombreDocumento = "ConstanciaAcademica", motivo = "Ilegible", tipo = "ConstanciaAcademica", destino = "Reabrir",
            documentos = new[] { "ConstanciaAcademica" }, totalEnEvaluacion = 25, totalNoElegible = 5,
            documentosSinRevisar = tipo == "CompletitudDelCicloResuelta"
                ? (object)new[] { new { postulacionId, documentos = new[] { "ConstanciaAcademica" } } }
                : new[] { "ConstanciaAcademica" }, avisarCoordinador = true
        }));

        solicitudes.Should().HaveCount(cantidad);
        solicitudes[0].QueOcurrio.Should().Contain(mensaje);
        foreach (var solicitud in solicitudes)
        {
            if (solicitud.Enlace == "/postulacion/verificacion")
                solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(coordinadorId));
            else
            {
                solicitud.Enlace.Should().Be($"/postulacion/{postulacionId}");
                solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Postulante(personaId));
            }
        }
        if (tipo is "DocumentoRechazado" or "PostulacionEnVerificacion" or "ResultadoNoElegibleAnulado")
            solicitudes[0].FechaLimite.Should().Be(fechaLimiteSubsanacion);
    }

    [Fact]
    public void Catalogo_AnulacionQueAdmiteOCargaOrdinaria_NoDuplicaNiAvisa()
    {
        _catalogo.Traducir("ResultadoNoElegibleAnulado", Json(new { destino = "Admitir" })).Should().BeEmpty();
        _catalogo.Traducir("DocumentoCargado", Json(new { coordinadorId = (Guid?)null })).Should().BeEmpty();
        _catalogo.Traducir("DocumentoReemplazado", Json(new { coordinadorId = (Guid?)null })).Should().BeEmpty();
        var admision = _catalogo.Traducir("PostulacionEnEvaluacion", Json(new
        {
            personaId = Guid.NewGuid(), postulacionId = Guid.NewGuid(), porAnulacion = true
        })).Should().ContainSingle().Subject;
        admision.QueOcurrio.Should().Contain("admitida a evaluación");
    }

    [Fact]
    public void Catalogo_CierreYRetiro_DistingueSinEnviosDeCeroEnVerificacionYAvisaSoloSiCorresponde()
    {
        var programaId = Guid.NewGuid();
        var cierre = _catalogo.Traducir("CicloDePostulacionCerrado", Json(new { programaId, sinEnvios = true }))
            .Should().ContainSingle().Subject;
        cierre.Destinatario.Should().Be(DestinatarioSolicitado.CoordinadorDe(programaId));
        cierre.QueOcurrio.Should().Contain("sin postulaciones enviadas");
        _catalogo.Traducir("PostulacionRetirada", Json(new
        {
            programaId, personaId = Guid.NewGuid(), postulacionId = Guid.NewGuid(), avisarCoordinador = false
        })).Should().ContainSingle();
    }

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

    [Fact]
    public void HU_70_IntegridadDeBitacoraComprometida_AlertaALaDireccionConSecuenciaLargaYRegistroAfectado()
    {
        var secuencia = (long)int.MaxValue + 1234L;
        var registroAfectado = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("IntegridadDeBitacoraComprometida", Json(new
        {
            registroAfectadoId = registroAfectado, secuencia, motivo = "El sello no coincide",
            detectadaEn = DateTimeOffset.UtcNow, registroDeAlertaId = Guid.NewGuid(),
            destinatarios = new[] { "Direccion" }
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("IntegridadDeBitacoraComprometida").Should().Be("Alerta: integridad de bitácora comprometida");
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.ConRol("Direccion"));
        solicitud.QueOcurrio.Should().Contain(secuencia.ToString()).And.Contain(registroAfectado.ToString())
            .And.Contain("El sello no coincide");
        solicitud.AccionEsperada.Should().Be("Revise de inmediato la bitácora de auditoría y el registro afectado");
        solicitud.Enlace.Should().Be("/auditoria/bitacora");
    }

    [Fact]
    public void HU_70_IntegridadDeBitacoraComprometida_SinRegistroAfectado_SigueSiendoLegible()
    {
        var secuencia = (long)int.MaxValue + 99L;

        var solicitud = _catalogo.Traducir("IntegridadDeBitacoraComprometida", Json(new
        {
            registroAfectadoId = (Guid?)null, secuencia, motivo = "Tramo incompleto",
            detectadaEn = DateTimeOffset.UtcNow, registroDeAlertaId = Guid.NewGuid(),
            destinatarios = new[] { "Direccion" }
        })).Should().ContainSingle().Subject;

        solicitud.QueOcurrio.Should().Contain(secuencia.ToString()).And.Contain("Tramo incompleto");
        solicitud.Enlace.Should().Be("/auditoria/bitacora");
    }

    [Fact]
    public void HU_75_UsuarioDesactivado_NotificaAlUsuarioConTipoYMotivo()
    {
        var usuario = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("UsuarioDesactivado", Json(new
        {
            usuarioId = usuario, tipo = "EvaluadorExterno", clase = "Evaluador", motivo = "Fin de contrato",
            ocurridoEn = DateTimeOffset.UtcNow
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("UsuarioDesactivado").Should().Be("Su cuenta fue desactivada");
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(usuario));
        solicitud.QueOcurrio.Should().Contain("EvaluadorExterno").And.Contain("Fin de contrato");
        solicitud.AccionEsperada.Should().BeNull();
        solicitud.Enlace.Should().Be("/");
    }

    [Theory]
    [InlineData("Todos", new string[0], "todos los programas")]
    [InlineData("Programas", new[] { "11111111-1111-1111-1111-111111111111", "22222222-2222-2222-2222-222222222222", "33333333-3333-3333-3333-333333333333" }, "3 programas")]
    public void HU_75_PermisosDeUsuarioCambiados_InformaTipoNuevoAlcanceYVigencia(
        string alcanceNuevo, string[] programasNuevos, string alcanceEsperado)
    {
        var usuario = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("PermisosDeUsuarioCambiados", Json(new
        {
            usuarioId = usuario, tipoAnterior = "Coordinador", tipoNuevo = "Direccion",
            alcanceAnterior = "Programas", programasAnteriores = new[] { Guid.NewGuid() },
            alcanceNuevo, programasNuevos, ocurridoEn = DateTimeOffset.UtcNow
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("PermisosDeUsuarioCambiados").Should().Be("Cambios en sus permisos de acceso");
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(usuario));
        solicitud.QueOcurrio.Should().Contain("Direccion").And.Contain(alcanceEsperado)
            .And.Contain("siguiente operación");
        solicitud.AccionEsperada.Should().BeNull();
        solicitud.Enlace.Should().Be("/");
    }

    [Fact]
    public void HU_40_DatosDePagoRegistrados_Propio_SoloNotificaAlBecarioConUltimosCuatro()
    {
        var becario = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("DatosDePagoRegistrados", Json(new
        {
            becarioId = becario, ultimosCuatro = "4321", titularTerceroConfirmado = false,
            ocurridoEn = DateTimeOffset.UtcNow
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("DatosDePagoRegistrados").Should().Be("Datos de pago registrados");
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becario));
        solicitud.QueOcurrio.Should().Contain("4321").And.NotContain("tercero");
        solicitud.AccionEsperada.Should().Be("Si usted no registró estos datos, comuníquese con la Fundación");
        solicitud.Enlace.Should().Be("/becas/datos-de-pago");
    }

    [Fact]
    public void HU_40_DatosDePagoRegistrados_CuentaDeTercero_AvisaTambienAAdministradorFinanciero()
    {
        var becario = Guid.NewGuid();

        var avisos = _catalogo.Traducir("DatosDePagoRegistrados", Json(new
        {
            becarioId = becario, ultimosCuatro = "9876", titularTerceroConfirmado = true,
            ocurridoEn = DateTimeOffset.UtcNow
        }));

        avisos.Should().HaveCount(2);
        var delBecario = avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Becario(becario)).Subject;
        delBecario.QueOcurrio.Should().Contain("9876").And.Contain("tercero");
        delBecario.AccionEsperada.Should().Be("Si usted no registró estos datos, comuníquese con la Fundación");
        delBecario.Enlace.Should().Be("/becas/datos-de-pago");

        var financiero = avisos.Should().ContainSingle(a =>
            a.Destinatario == DestinatarioSolicitado.ConRol("AdministradorFinanciero")).Subject;
        financiero.QueOcurrio.Should().Contain("9876").And.Contain("tercero");
        financiero.AccionEsperada.Should().BeNull();
        financiero.Enlace.Should().Be("/desembolsos");
    }

    [Theory]
    [InlineData(true, "Descargue el reporte financiero", "El archivo está disponible")]
    [InlineData(false, null, "El archivo no está disponible")]
    public void HU_50_ReporteFinancieroListo_InformaFormatoFechaYArchivoSinUrlFirmada(
        bool archivoDisponible, string? accionEsperada, string estadoDelArchivo)
    {
        var usuario = Guid.NewGuid();
        var reporte = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("ReporteFinancieroListo", Json(new
        {
            reporteId = reporte, usuarioId = usuario, formato = "pdf", fechaDeCorte = "2026-12-15",
            estado = "Listo", archivoDisponible,
            urlFirmada = "https://almacenamiento.prueba/privado?token=secreto"
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("ReporteFinancieroListo").Should().Be("Reporte financiero listo");
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(usuario));
        solicitud.QueOcurrio.Should().Contain("PDF").And.Contain("15/12/2026").And.Contain(estadoDelArchivo)
            .And.NotContain("secreto").And.NotContain("https://");
        solicitud.AccionEsperada.Should().Be(accionEsperada);
        solicitud.Enlace.Should().Be($"/desembolsos/reportes/{reporte}");
    }

    [Fact]
    public void HU_44_DesembolsoReprogramado_NotificaAlBecarioMontoMonedaYNuevaFecha()
    {
        var becario = Guid.NewGuid();
        var desembolso = Guid.NewGuid();

        var solicitud = _catalogo.Traducir("DesembolsoReprogramado", Json(new
        {
            becaId = Guid.NewGuid(), becarioId = becario, desembolsoId = desembolso,
            desembolsoOrigenId = Guid.NewGuid(), monto = 1500.5m, moneda = "USD",
            fechaProgramada = "2027-02-15", estado = "Programado", destinatarioTipo = "Becario",
            destinatarioId = becario, ocurridoEn = DateTimeOffset.UtcNow
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("DesembolsoReprogramado").Should().Be("Desembolso reprogramado");
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becario));
        solicitud.QueOcurrio.Should().Contain("USD").And.Contain("15/02/2027").And.Contain("reprogramado");
        solicitud.AccionEsperada.Should().BeNull();
        solicitud.Enlace.Should().Be("/becas/desembolsos");
    }

    [Fact]
    public void Area5_ReporteAcademicoRecibido_NotificaAlBecarioSinPromedio()
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var solicitud = _catalogo.Traducir("ReporteAcademicoRecibido", Json(new
        {
            becaId = beca, becarioId = becario, programaId = Guid.NewGuid(),
            periodoAcademicoId = Guid.NewGuid(), periodo = "2026-2", promedio = 16.8m, escalaMaxima = 20m
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("ReporteAcademicoRecibido").Should().Be("Reporte académico recibido");
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becario));
        solicitud.QueOcurrio.Should().Contain("2026-2").And.NotContain("16.8").And.NotContainEquivalentOf("promedio");
        solicitud.AccionEsperada.Should().BeNull();
        solicitud.Enlace.Should().Be($"/becas/{beca}/seguimiento");
    }

    [Fact]
    public void Area5_ReporteAcademicoTardio_NotificaAlCoordinadorSinPromedio()
    {
        var beca = Guid.NewGuid();
        var coordinador = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var solicitud = _catalogo.Traducir("ReporteAcademicoTardio", Json(new
        {
            becaId = beca, becarioId = Guid.NewGuid(), programaId = programa, coordinadorId = coordinador,
            periodoAcademicoId = Guid.NewGuid(), periodo = "2026-2", promedio = 16.8m, escalaMaxima = 20m
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("ReporteAcademicoTardio").Should().Be("Reporte académico entregado fuera de plazo");
        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(coordinador));
        solicitud.QueOcurrio.Should().Contain("2026-2").And.Contain("fuera de plazo")
            .And.NotContain("16.8").And.NotContainEquivalentOf("promedio");
        solicitud.AccionEsperada.Should().Be("Revise el seguimiento académico de la beca");
        solicitud.Enlace.Should().Be($"/becas/{beca}/seguimiento");

        var delPrograma = _catalogo.Traducir("ReporteAcademicoTardio", Json(new
        {
            becaId = beca, becarioId = Guid.NewGuid(), programaId = programa, coordinadorId = (Guid?)null,
            periodoAcademicoId = Guid.NewGuid(), periodo = "2026-2", promedio = 19.9m
        })).Should().ContainSingle().Subject;
        delPrograma.Destinatario.Should().Be(DestinatarioSolicitado.CoordinadorDe(programa));
        delPrograma.QueOcurrio.Should().NotContain("19.9");
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "Revise las condiciones pendientes de su seguimiento académico")]
    public void Area5_ReporteAcademicoCertificadoPorUniversidad_ListaPendientesSinPromedio(
        bool conPendientes, string? accionEsperada)
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var pendientes = conPendientes ? new[] { "Pago de matrícula", "Carta de conducta" } : Array.Empty<string>();
        var solicitud = _catalogo.Traducir("ReporteAcademicoCertificadoPorUniversidad", Json(new
        {
            becaId = beca, becarioId = becario, programaId = Guid.NewGuid(),
            periodoAcademicoId = Guid.NewGuid(), periodo = "2026-2", pendientes, promedio = 17.4m, escalaMaxima = 20m
        })).Should().ContainSingle().Subject;

        solicitud.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becario));
        solicitud.QueOcurrio.Should().Contain("2026-2").And.NotContain("17.4").And.NotContainEquivalentOf("promedio");
        if (conPendientes)
            solicitud.QueOcurrio.Should().Contain("Pago de matrícula").And.Contain("Carta de conducta");
        solicitud.AccionEsperada.Should().Be(accionEsperada);
        solicitud.Enlace.Should().Be($"/becas/{beca}/seguimiento");
        _catalogo.TituloDe("ReporteAcademicoCertificadoPorUniversidad")
            .Should().Be("Reporte académico certificado por la universidad");
    }

    [Theory]
    [InlineData(true, true, false, 2)]
    [InlineData(false, false, false, 0)]
    [InlineData(true, true, true, 3)]
    [InlineData(false, false, true, 1)]
    public void Area5_RenovacionSolicitada_RespetaLosAvisosDelEvento(
        bool avisarBecario, bool avisarCoordinador, bool informarADireccion, int cantidad)
    {
        var becario = Guid.NewGuid();
        var coordinador = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var solicitud = new
        {
            becaId = beca, becarioId = becario, programaId = Guid.NewGuid(), coordinadorId = coordinador,
            periodoAnalisis = "2026-2", periodo = "2026-2", avisarBecario, avisarCoordinador, informarADireccion,
            promedio = 18.2m
        };

        var avisos = _catalogo.Traducir("RenovacionSolicitada", Json(solicitud));

        _catalogo.TituloDe("RenovacionSolicitada").Should().Be("Renovación de beca solicitada");
        avisos.Should().HaveCount(cantidad);
        if (avisarBecario)
            avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Becario(becario));
        if (avisarCoordinador)
            avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.Usuario(coordinador));
        if (informarADireccion)
            avisos.Should().ContainSingle(a => a.Destinatario == DestinatarioSolicitado.ConRol("Direccion"));
        foreach (var aviso in avisos)
            aviso.Enlace.Should().Be($"/becas/{beca}/renovacion");
        avisos.Should().NotContain(a => a.AccionEsperada != null
            || a.QueOcurrio.Contains("18.2")
            || a.QueOcurrio.Contains("promedio", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Area5_RenovacionAprobadaYNReservaRechazada_NotificanSinPromedio()
    {
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var aprobada = _catalogo.Traducir("RenovacionAprobada", Json(new
        {
            becaId = beca, becarioId = becario, programaId = Guid.NewGuid(),
            periodoAcademicoId = Guid.NewGuid(), periodo = "2026-2", promedio = 18.4m
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("RenovacionAprobada").Should().Be("Renovación de beca aprobada");
        aprobada.Destinatario.Should().Be(DestinatarioSolicitado.Becario(becario));
        aprobada.QueOcurrio.Should().Contain("2026-2").And.NotContain("18.4")
            .And.NotContainEquivalentOf("promedio");
        aprobada.AccionEsperada.Should().BeNull();
        aprobada.Enlace.Should().Be($"/becas/{beca}");

        var coordinador = Guid.NewGuid();
        var rechazada = _catalogo.Traducir("ReservaDePresupuestoRechazada", Json(new
        {
            becaId = beca, programaId = Guid.NewGuid(), coordinadorId = coordinador,
            periodoAcademicoId = Guid.NewGuid(), periodo = "2026-2", motivo = "PresupuestoInsuficiente",
            promedio = 18.4m
        })).Should().ContainSingle().Subject;

        _catalogo.TituloDe("ReservaDePresupuestoRechazada").Should().Be("Reserva de presupuesto rechazada");
        rechazada.Destinatario.Should().Be(DestinatarioSolicitado.Usuario(coordinador));
        rechazada.QueOcurrio.Should().Contain("PresupuestoInsuficiente").And.Contain("2026-2")
            .And.NotContain("18.4").And.NotContainEquivalentOf("promedio");
        rechazada.AccionEsperada.Should().Be("Revise la disponibilidad presupuestaria con la Dirección");
        rechazada.Enlace.Should().Be($"/becas/{beca}/renovacion");
    }

    [Fact]
    public void Area5_LasAperturasNoGeneranNotificacionDirecta()
    {
        var contenido = Json(new
        {
            becaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), programaId = Guid.NewGuid(),
            periodoAcademicoId = Guid.NewGuid(), periodo = "2027-1", fechaLimiteDeEntrega = "2027-03-20",
            hasta = DateTimeOffset.UtcNow.AddDays(10)
        });

        _catalogo.Conoce("PeriodoDeReporteAbierto").Should().BeFalse();
        _catalogo.Traducir("PeriodoDeReporteAbierto", contenido).Should().BeEmpty();
        _catalogo.Conoce("VentanaDeRenovacionAbierta").Should().BeFalse();
        _catalogo.Traducir("VentanaDeRenovacionAbierta", contenido).Should().BeEmpty();
    }
}
