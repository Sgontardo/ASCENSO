using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Demo.Areas123;

internal static class SembradorArea1
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task SembrarAsync(CadenasDeConexion cadenas, ContextoAreas123 contexto, CancellationToken ct)
    {
        await using var db = contexto.CrearContextoPostulacion(cadenas.Postulacion);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ahora = contexto.Ahora;
        var m = contexto.Manifiesto;

        var postulantesExistentes = await db.Postulantes.AsNoTracking().Select(p => p.Id).ToListAsync(ct);
        var ciclosExistentes = await db.Ciclos.AsNoTracking().Select(c => c.Id).ToListAsync(ct);
        var postulacionesExistentes = await db.Postulaciones.AsNoTracking().Select(p => p.Id).ToListAsync(ct);

        foreach (var candidato in m.Candidatos)
        {
            var postulanteId = Identificadores.Id(candidato.NumeroReservado);
            if (postulantesExistentes.Contains(postulanteId)) continue;
            db.Postulantes.Add(CrearPerfil(candidato, postulanteId, contexto, ahora));
        }

        var cicloEnCurso = CrearCiclo(
            Ids.CicloEnCursoId, contexto.ProgramaId, contexto.PeriodoActual.Id, contexto.PeriodoActual.Codigo,
            m.CicloEnCurso.Cupo, ahora.AddDays(m.CicloEnCurso.AperturaDias), ahora.AddDays(m.CicloEnCurso.CierreDias),
            ahora.AddDays(m.CicloEnCurso.LimiteSubsanacionDias), EstadoCiclo.Abierto, false, false,
            m.CicloEnCurso.Documentos, contexto, m);
        if (!ciclosExistentes.Contains(cicloEnCurso.Id)) db.Ciclos.Add(cicloEnCurso);

        // Sin postulaciones sembradas: ambos usuarios deben pasar por la validación HU-02 al iniciar.
        var hu02 = m.Hu02;
        if (!ciclosExistentes.Contains(Ids.CicloHu02Id))
            db.Ciclos.Add(CrearCiclo(
                Ids.CicloHu02Id, Ids.ProgramaHu02Id, contexto.PeriodoActual.Id, contexto.PeriodoActual.Codigo,
                hu02.Cupo, ahora.AddDays(hu02.AperturaDias), ahora.AddDays(hu02.CierreDias),
                ahora.AddDays(hu02.LimiteSubsanacionDias), EstadoCiclo.Abierto, false, false,
                m.CicloEnCurso.Documentos, contexto, m, hu02.Nombre));

        var cicloConsolidado = CrearCiclo(
            Ids.CicloConsolidadoId, contexto.ProgramaId, contexto.PeriodoAnteriorId, contexto.PeriodoAnteriorCodigo,
            m.CicloConsolidado.Cupo, ahora.AddDays(m.CicloConsolidado.AperturaDias), ahora.AddDays(m.CicloConsolidado.CierreDias),
            ahora.AddDays(m.CicloConsolidado.LimiteSubsanacionDias), EstadoCiclo.Cerrado, true, true,
            m.CicloConsolidado.Documentos, contexto, m);
        if (!ciclosExistentes.Contains(cicloConsolidado.Id)) db.Ciclos.Add(cicloConsolidado);

        var recibidaCicloEnCurso = ahora.AddDays(-5).AddHours(-1);
        foreach (var postulacion in m.CicloEnCurso.Postulaciones)
        {
            var postulacionId = Identificadores.Id(postulacion.NumeroReservado);
            if (postulacionesExistentes.Contains(postulacionId)) continue;
            var candidato = m.Candidato(postulacion.CandidatoClave);
            AgregarPostulacion(
                db, contexto, postulacionId, cicloEnCurso,
                Identificadores.Id(candidato.NumeroReservado), candidato, postulacion.NumeroReservado,
                postulacion.Estado, postulacion.EscenarioDocumentos, postulacion.Numero,
                postulacion.MotivoNoElegible, postulacion.DocumentosFaltantes,
                recibidaCicloEnCurso, m.CicloEnCurso.Documentos, ahora, ct);
        }

        var recibidaCicloConsolidado = ahora.AddDays(-110);
        foreach (var postulacion in m.CicloConsolidado.Postulaciones)
        {
            var postulacionId = Identificadores.Id(postulacion.NumeroReservado);
            if (postulacionesExistentes.Contains(postulacionId)) continue;
            var candidato = m.Candidato(postulacion.CandidatoClave);
            AgregarPostulacion(
                db, contexto, postulacionId, cicloConsolidado,
                Identificadores.Id(candidato.NumeroReservado), candidato, postulacion.NumeroReservado,
                nameof(EstadoPostulacion.EnEvaluacion), "Aprobados", postulacion.Numero,
                null, Array.Empty<string>(),
                recibidaCicloConsolidado, m.CicloConsolidado.Documentos, ahora, ct);
        }

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    private static PostulanteRegistro CrearPerfil(
        CandidatoManifiesto candidato, Guid postulanteId, ContextoAreas123 contexto, DateTimeOffset ahora)
    {
        var esBecario = $"{candidato.TipoIdentificacion}-{candidato.NumeroIdentificacion}" == contexto.Manifiesto.BecaActiva.IdentificacionBecario;
        var cuentaId = esBecario
            ? contexto.Identidades.BecarioCuentaId.ToString()
            : candidato.CuentaEsReal
            ? contexto.Identidades.PostulanteCuentaId.ToString()
            : Ids.CuentaSintetica(candidato.NumeroReservado).ToString();
        var cifrador = contexto.CifradorDePostulaciones;
        return new PostulanteRegistro
        {
            Id = postulanteId,
            CuentaId = cuentaId,
            TipoIdentificacion = candidato.TipoIdentificacion,
            NumeroIdentificacion = candidato.NumeroIdentificacion,
            Correo = candidato.Correo,
            Telefono = candidato.Telefono,
            Direccion = candidato.Direccion,
            UniversidadId = Ids.UniversidadId,
            CarreraId = Ids.CarreraId,
            PeriodoAcademico = contexto.PeriodoActual.Codigo,
            CondicionAcademica = candidato.CondicionAcademica,
            IngresoFamiliarCifrado = cifrador.Cifrar(candidato.IngresoFamiliar.ToString(CultureInfo.InvariantCulture)),
            IntegrantesCifrado = cifrador.Cifrar(candidato.Integrantes.ToString(CultureInfo.InvariantCulture)),
            CreadoEn = ahora.AddDays(-15),
            ActualizadoEn = ahora.AddDays(-15)
        };
    }

    private static CicloRegistro CrearCiclo(
        Guid cicloId,
        Guid programaId,
        Guid periodoId,
        string periodoCodigo,
        int cupo,
        DateTimeOffset apertura,
        DateTimeOffset cierre,
        DateTimeOffset limiteSubsanacion,
        EstadoCiclo estado,
        bool cierreProcesado,
        bool subsanacionProcesada,
        List<DocumentoManifiesto> documentosManifiesto,
        ContextoAreas123 contexto,
        ManifiestoAreas123 m,
        string? nombrePrograma = null)
    {
        var documentos = documentosManifiesto
            .Select(d => new DocumentoRequerido(d.Tipo, d.Obligatorio))
            .ToArray();
        var carreraNombre = m.Universidad.Carreras.Count > 0 ? m.Universidad.Carreras[0].Nombre : "Carrera Demo";
        var elegibilidad = new ElegibilidadHeredada(
            [Ids.UniversidadId],
            [Ids.CarreraId],
            m.Programa.Cobertura.Tipo,
            $"{m.Programa.DuracionEnPeriodos} periodos",
            [new UniversidadDelCiclo(Ids.UniversidadId, [Ids.CarreraId], m.Universidad.Nombre,
                [new CarreraDelCiclo(Ids.CarreraId, carreraNombre)])],
            [new CondicionDelCiclo("Promedio mínimo", "Numero", m.Configuracion.PromedioMinimo, null, true,
                "Llamado de atención")],
            m.Programa.Cobertura.Porcentaje,
            m.Programa.Cobertura.Monto,
            nombrePrograma ?? m.Programa.Nombre);

        return new CicloRegistro
        {
            Id = cicloId,
            ProgramaId = programaId,
            PeriodoAcademicoId = periodoId,
            PeriodoAcademico = periodoCodigo,
            Apertura = apertura,
            Cierre = cierre,
            LimiteSubsanacion = limiteSubsanacion,
            Cupo = cupo,
            PromedioMinimo = null,
            UmbralIngreso = null,
            Estado = estado,
            CierreProcesado = cierreProcesado,
            SubsanacionProcesada = subsanacionProcesada,
            TotalesCierre = null,
            Documentos = JsonSerializer.Serialize(documentos, Json),
            Elegibilidad = JsonSerializer.Serialize(elegibilidad, Json)
        };
    }

    private static void AgregarPostulacion(
        PostulacionesDbContext db,
        ContextoAreas123 contexto,
        Guid postulacionId,
        CicloRegistro ciclo,
        Guid postulanteId,
        CandidatoManifiesto candidato,
        int numeroReservado,
        string estadoTexto,
        string escenarioDocumentos,
        string? numero,
        string? motivoNoElegible,
        IReadOnlyList<string> documentosFaltantes,
        DateTimeOffset recibidaBase,
        List<DocumentoManifiesto> documentosCiclo,
        DateTimeOffset ahora,
        CancellationToken ct)
    {
        var estado = Enum.Parse<EstadoPostulacion>(estadoTexto, ignoreCase: true);
        var esPreparacion = estado == EstadoPostulacion.EnPreparacion;
        var creadaEn = esPreparacion ? ahora.AddHours(-2) : recibidaBase.AddDays(-1);
        var recibidaEn = esPreparacion ? (DateTimeOffset?)null : recibidaBase;

        var fila = new PostulacionRegistro
        {
            Id = postulacionId,
            PostulanteId = postulanteId,
            CicloId = ciclo.Id,
            ProgramaId = contexto.ProgramaId,
            BecaAcumuladaId = null,
            FechaLimitePropia = estado == EstadoPostulacion.EnVerificacion ? ahora.AddDays(5) : null,
            MotivoNoElegible = estado == EstadoPostulacion.NoElegible
                ? JsonSerializer.Serialize(new
                {
                    motivo = motivoNoElegible ?? "Documentación incompleta",
                    documentos = documentosFaltantes
                }, Json)
                : null,
            Estado = estado,
            Numero = esPreparacion ? null : numero ?? $"POS-{ahora.Year:D4}-{numeroReservado:D6}",
            RecibidaEn = recibidaEn,
            CreadaEn = creadaEn,
            OfertaId = null
        };

        for (var indice = 0; indice < documentosCiclo.Count; indice++)
        {
            var definicion = documentosCiclo[indice];
            var documentoId = Ids.Documento(numeroReservado, indice);
            var documento = new DocumentoDePostulacionRegistro
            {
                Id = documentoId,
                PostulacionId = postulacionId,
                Tipo = definicion.Tipo,
                Obligatorio = definicion.Obligatorio
            };

            var estadoVersion = EstadoVersionPara(escenarioDocumentos, definicion.Tipo);
            if (estadoVersion is not null)
            {
                var motivoRechazo = estadoVersion == EstadoDocumento.Rechazado
                    ? definicion.Tipo == "ConstanciaAcademica"
                        ? "Constancia no acredita inscripción"
                        : "Documento ilegible"
                    : null;
                var revisada = estadoVersion is EstadoDocumento.Aprobado or EstadoDocumento.Rechazado;
                documento.Versiones.Add(new VersionDeDocumentoRegistro
                {
                    Id = Ids.VersionDocumento(numeroReservado, indice),
                    DocumentoId = documentoId,
                    Numero = 1,
                    ReferenciaArchivo = $"demo/areas123/{postulacionId:N}/{definicion.Tipo.ToLowerInvariant()}-v1.pdf",
                    CargadaEn = (recibidaEn ?? ahora).AddHours(-2),
                    Vigente = true,
                    NombreOriginal = $"{definicion.Tipo}.pdf",
                    TipoMime = "application/pdf",
                    Tamano = 1024,
                    Sha256 = Convert.ToHexString(
                        SHA256.HashData(Encoding.UTF8.GetBytes($"{postulacionId}:{definicion.Tipo}"))).ToLowerInvariant(),
                    Estado = estadoVersion.Value,
                    RevisorId = revisada ? contexto.Identidades.CoordinadorId : null,
                    RevisadaEn = revisada ? (recibidaEn ?? ahora).AddHours(2) : null,
                    MotivoRechazo = motivoRechazo
                });
            }

            fila.Documentos.Add(documento);
        }

        db.Postulaciones.Add(fila);

        if (!esPreparacion)
        {
            var copia = new CopiaPerfil(
                candidato.TipoIdentificacion,
                candidato.NumeroIdentificacion,
                candidato.Correo,
                candidato.Telefono,
                candidato.Direccion,
                Ids.UniversidadId,
                Ids.CarreraId,
                ciclo.PeriodoAcademico,
                candidato.CondicionAcademica,
                candidato.IngresoFamiliar,
                candidato.Integrantes);
            db.CopiasDePerfil.Add(new CopiaPerfilRegistro
            {
                PostulacionId = postulacionId,
                CopiaCifrada = contexto.CifradorDePostulaciones.Cifrar(JsonSerializer.Serialize(copia, Json))
            });

            var transiciones = TransicionesHasta(estado);
            for (var i = 0; i < transiciones.Count; i++)
            {
                var (anterior, nuevo) = transiciones[i];
                db.CambiosDePostulacion.Add(new CambioDeEstadoRegistro
                {
                    Id = Ids.CambioEstado(numeroReservado, i),
                    PostulacionId = postulacionId,
                    Anterior = anterior,
                    Nuevo = nuevo,
                    Fecha = (recibidaEn ?? ahora).AddHours(i + 1),
                    Actor = "Sistema"
                });
            }
        }
    }

    private static EstadoDocumento? EstadoVersionPara(string escenario, string tipo)
    {
        if (string.Equals(escenario, "SinCargar", StringComparison.OrdinalIgnoreCase)) return null;
        if (string.Equals(escenario, "Cargados", StringComparison.OrdinalIgnoreCase)) return EstadoDocumento.Cargado;
        if (string.Equals(escenario, "Aprobados", StringComparison.OrdinalIgnoreCase)) return EstadoDocumento.Aprobado;
        if (string.Equals(escenario, "Mixto", StringComparison.OrdinalIgnoreCase))
            return tipo == "Referencia" ? EstadoDocumento.Rechazado : EstadoDocumento.Aprobado;
        if (string.Equals(escenario, "RechazadoObligatorio", StringComparison.OrdinalIgnoreCase))
            return tipo switch
            {
                "ConstanciaAcademica" => EstadoDocumento.Rechazado,
                "Identificacion" => EstadoDocumento.Aprobado,
                _ => null
            };
        throw new InvalidOperationException($"Escenario de documentos desconocido: {escenario}.");
    }

    private static List<(EstadoPostulacion Anterior, EstadoPostulacion Nuevo)> TransicionesHasta(EstadoPostulacion estado)
    {
        var lista = new List<(EstadoPostulacion, EstadoPostulacion)>
        {
            (EstadoPostulacion.EnPreparacion, EstadoPostulacion.Recibida)
        };
        if (estado is EstadoPostulacion.Recibida) return lista;

        lista.Add((EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion));
        if (estado is EstadoPostulacion.EnEvaluacion or EstadoPostulacion.NoElegible)
            lista.Add((EstadoPostulacion.EnVerificacion, estado));
        return lista;
    }
}
