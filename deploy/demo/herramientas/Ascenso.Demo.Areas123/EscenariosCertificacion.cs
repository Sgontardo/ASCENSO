using System.Globalization;
using System.Text.Json;
using Ascenso.Demo.Certificacion;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Programas.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Ascenso.Demo.Areas123;

/// <summary>Semilla de certificación optativa, separada de los casos inter-áreas originales.</summary>
internal static class EscenariosCertificacion
{
    internal sealed record Caso(int N, string Area, string Nombre, EstadoCiclo? Ciclo = null,
        EstadoPostulacion? Estado = null, string Docs = "SinCargar", bool Temporizado = false,
        bool Acumulacion = false, bool Pendiente = false, int Controles = 0);

    internal static readonly Caso[] Catalogo =
    [
        new(1, "A1", "Publicacion"),
        new(2, "A1", "Envio y archivos", EstadoCiclo.Abierto),
        new(3, "A1", "Retiro", EstadoCiclo.Abierto, EstadoPostulacion.Recibida, "Cargados"),
        new(IdentificadoresCertificacion.CasoRevisionDocumental, "A1", "Revision", EstadoCiclo.Cerrado, EstadoPostulacion.EnVerificacion, "Cargados"),
        new(5, "A1", "Subsanacion", EstadoCiclo.Cerrado, EstadoPostulacion.EnVerificacion, "RechazadoObligatorio"),
        new(6, "A1", "Anular y reabrir", EstadoCiclo.Cerrado, EstadoPostulacion.NoElegible, "RechazadoObligatorio"),
        new(7, "A1", "Anular a evaluacion", EstadoCiclo.Cerrado, EstadoPostulacion.NoElegible, "RechazadoObligatorio"),
        new(8, "A1", "Convocatoria futura", EstadoCiclo.Programado),
        new(9, "A1", "Opcional rechazado", EstadoCiclo.Cerrado, EstadoPostulacion.EnVerificacion, "Mixto"),
        new(10, "A1", "Retiro no permitido", EstadoCiclo.Cerrado, EstadoPostulacion.EnEvaluacion, "Aprobados"),
        new(11, "A1", "Acumulacion permitida", EstadoCiclo.Abierto, Acumulacion: true),
        new(12, "A1", "Programa no vigente", Pendiente: true),
        new(13, "A1", "Cierre automatico", EstadoCiclo.Abierto, EstadoPostulacion.Recibida, "Cargados", true, Controles: 1),
        new(14, "A1", "Fin de subsanacion", EstadoCiclo.Cerrado, EstadoPostulacion.EnVerificacion, "RechazadoObligatorio", true, Controles: 2),
        new(15, "A1", "Apertura automatica", EstadoCiclo.Programado, Temporizado: true),
        new(16, "A1", "Retiro en verificacion", EstadoCiclo.Cerrado, EstadoPostulacion.EnVerificacion, "Cargados"),
        new(17, "A2", "Comite y rubrica", EstadoCiclo.Cerrado, EstadoPostulacion.EnEvaluacion, "Aprobados", Controles: 3),
        new(18, "A3", "Aprobar configuracion", Pendiente: true),
        new(19, "A3", "Presupuesto sin reservas"),
        new(20, "A2", "Conflicto y reasignacion", EstadoCiclo.Cerrado, EstadoPostulacion.EnEvaluacion, "Aprobados", Controles: 3),
        new(21, "A2", "Cierre, ranking y espera", EstadoCiclo.Cerrado, EstadoPostulacion.EnEvaluacion, "Aprobados", Controles: 3),
        new(22, "A3", "Devolver configuracion", Pendiente: true),
        new(23, "A2", "Discrepancia y desempate", EstadoCiclo.Cerrado, EstadoPostulacion.EnEvaluacion, "Aprobados", Controles: 3)
    ];

    internal static Guid Id(int lote, Caso c, int sufijo = 0) =>
        IdentificadoresCertificacion.Areas123(lote, c.N, sufijo);
    internal static string Nombre(int lote, Caso c) => $"Demo {c.Area} L{lote:D2} - {c.Nombre}";
    private static int ReservaDocumento(int lote, Caso c, int indice) => 900000 + lote * 200 + c.N * 5 + indice;

    internal static Caso[] Seleccionar(int lote, bool temporizados, bool otrasAreas)
    {
        if (lote is < 1 or > 99) throw new ArgumentOutOfRangeException(nameof(lote), "Lote válido: 1–99.");
        return Catalogo.Where(c => (!c.Temporizado || temporizados) && (c.Area == "A1" || otrasAreas)).ToArray();
    }

    public static async Task EjecutarAsync(CadenasDeConexion cadenas, ContextoAreas123 contexto,
        int lote, bool temporizados, bool otrasAreas, bool verificar, CancellationToken ct = default)
    {
        var casos = Seleccionar(lote, temporizados, otrasAreas);
        await using var programas = contexto.CrearContextoProgramas(cadenas.Programas);
        await using var postulaciones = contexto.CrearContextoPostulacion(cadenas.Postulacion);
        var perfil = await postulaciones.Postulantes.AsNoTracking().SingleOrDefaultAsync(
            p => p.CuentaId == contexto.Identidades.PostulanteCuentaId.ToString(), ct)
            ?? throw new InvalidOperationException("Primero siembre la demo base Áreas 1–3: falta el perfil de postulante.demo.");
        if (perfil.UniversidadId != Ids.UniversidadId || perfil.CarreraId != Ids.CarreraId)
            throw new InvalidOperationException("El perfil demo no tiene la carrera de la semilla base. No se modificó.");
        var candidato = new CandidatoManifiesto
        {
            TipoIdentificacion = perfil.TipoIdentificacion, NumeroIdentificacion = perfil.NumeroIdentificacion,
            Correo = perfil.Correo, Telefono = perfil.Telefono, Direccion = perfil.Direccion,
            CondicionAcademica = perfil.CondicionAcademica,
            IngresoFamiliar = decimal.Parse(contexto.CifradorDePostulaciones.Descifrar(perfil.IngresoFamiliarCifrado), CultureInfo.InvariantCulture),
            Integrantes = int.Parse(contexto.CifradorDePostulaciones.Descifrar(perfil.IntegrantesCifrado), CultureInfo.InvariantCulture)
        };
        if (!await programas.Donantes.AnyAsync(d => d.Id == Ids.DonanteId, ct) ||
            !await programas.Universidades.AnyAsync(u => u.Id == Ids.UniversidadId, ct))
            throw new InvalidOperationException("Primero siembre Áreas 1–3.");

        // En modo aislado no existe Administración; se validan los agregados con identidades sintéticas.
        await using var identidad = contexto.Aislado ? null : new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(cadenas.Programas) { Database = "ascenso_identidad" }.ConnectionString);
        if (identidad != null) await identidad.OpenAsync(ct);
        async Task<Guid[]> Alcance()
        {
            if (identidad == null) return casos.Select(c => Id(lote,c)).ToArray();
            await using var usuario = new NpgsqlCommand("""
                SELECT programas FROM administracion.usuario
                WHERE id = @id AND correo = 'coordinador.demo@ascenso.test'
                  AND lower(tipo) = 'coordinador' AND lower(alcance) = 'programas' AND lower(estado) = 'activo'
                """, identidad);
            usuario.Parameters.AddWithValue("id", contexto.Identidades.CoordinadorId);
            return await usuario.ExecuteScalarAsync(ct) as Guid[]
                ?? throw new InvalidOperationException("El coordinador demo no tiene alcance activo por programas.");
        }
        var alcance = await Alcance();
        var programasEvaluacion = casos.Where(c => c.Area == "A2").Select(c => Id(lote,c,0)).ToArray();
        async Task VerificarOAsignarEvaluadores(bool asignar)
        {
            if (identidad == null || programasEvaluacion.Length == 0) return;
            foreach (var (id,correo) in new[]
            {
                (contexto.Identidades.Evaluador1Id,"evaluador1.demo@ascenso.test"),
                (contexto.Identidades.Evaluador2Id,"evaluador2.demo@ascenso.test")
            })
            {
                const string filtro = """
                    WHERE id = @id AND correo = @correo AND lower(tipo) = 'miembrodelcomite'
                      AND lower(alcance) IN ('programas','comitesde') AND lower(estado) = 'activo'
                    """;
                if (asignar)
                {
                    await using var cmd = new NpgsqlCommand("""
                        UPDATE administracion.usuario SET programas = ARRAY(SELECT DISTINCT unnest(programas || @nuevos))
                        """ + " " + filtro + " AND NOT (programas @> @nuevos)", identidad);
                    cmd.Parameters.AddWithValue("id", id);
                    cmd.Parameters.AddWithValue("correo", correo);
                    cmd.Parameters.AddWithValue("nuevos", programasEvaluacion);
                    await cmd.ExecuteNonQueryAsync(ct);
                }
                await using var consulta = new NpgsqlCommand("SELECT programas FROM administracion.usuario " + filtro, identidad);
                consulta.Parameters.AddWithValue("id", id);
                consulta.Parameters.AddWithValue("correo", correo);
                var valores = await consulta.ExecuteScalarAsync(ct) as Guid[];
                if (valores == null || !programasEvaluacion.All(valores.Contains))
                    throw new InvalidOperationException($"Falta alcance QA en {correo}; no se cambió su rol.");
            }
        }

        foreach (var caso in casos)
        {
            var programa = await programas.Programas.AsNoTracking().SingleOrDefaultAsync(p => p.Id == Id(lote,caso,0), ct);
            if (programa != null && (programa.CoordinadorId != contexto.Identidades.CoordinadorId ||
                                    programa.Nombre.Valor != Nombre(lote,caso)))
                throw new InvalidOperationException($"El ID reservado de {Nombre(lote,caso)} está ocupado o cambió de responsable.");
            var ciclo = await postulaciones.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == Id(lote,caso,2), ct);
            if (ciclo != null && ciclo.ProgramaId != Id(lote,caso,0))
                throw new InvalidOperationException("Un ID de ciclo reservado pertenece a otro programa.");
        }

        if (!verificar)
        {
            await using (var tx = await programas.Database.BeginTransactionAsync(ct))
            {
                foreach (var caso in casos)
                    if (!await programas.Programas.AnyAsync(p => p.Id == Id(lote,caso,0), ct))
                        programas.Programas.Add(SembradorArea3.CrearProgramaVigente(contexto, Id(lote,caso,0), Id(lote,caso,1),
                            Nombre(lote,caso), "Caso ficticio de certificación local, no es una beca real.",
                            caso.Area == "A2" ? 2 : 5, caso.Acumulacion,
                            $"CERT DEMO {lote:D2}-{caso.N:D2}", contexto.Ahora, caso.Pendiente));
                await programas.SaveChangesAsync(ct);
                programas.ChangeTracker.Clear();
                var vista = new VistaDePresupuesto(programas);
                foreach (var caso in casos)
                    if (!await programas.VistaDePresupuesto.AnyAsync(v => v.ProgramaId == Id(lote,caso,0), ct))
                        await vista.ProyectarAsync(Id(lote,caso,0), contexto.Ahora, ct);
                await programas.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }

            if (identidad != null)
            {
                // Añadir únicamente programas propios reservados; conservar los permisos y programas existentes.
                await using var cmd = new NpgsqlCommand("""
                    UPDATE administracion.usuario SET programas = ARRAY(
                        SELECT DISTINCT unnest(programas || @nuevos))
                    WHERE id = @id AND correo = 'coordinador.demo@ascenso.test'
                      AND lower(tipo) = 'coordinador' AND lower(alcance) = 'programas' AND lower(estado) = 'activo'
                      AND NOT (programas @> @nuevos)
                    """, identidad);
                cmd.Parameters.AddWithValue("id", contexto.Identidades.CoordinadorId);
                cmd.Parameters.AddWithValue("nuevos", casos.Select(c => Id(lote,c)).ToArray());
                await cmd.ExecuteNonQueryAsync(ct);
                alcance = await Alcance();
            }

            await VerificarOAsignarEvaluadores(true);
            await using var txPost = await postulaciones.Database.BeginTransactionAsync(ct);
            // Igual que el envío real: reservar el siguiente número bajo el contador anual,
            // sin introducir números altos que adelanten artificialmente la numeración.
            async Task<string> NumeroReal(DateTimeOffset ahora)
            {
                var anio = TimeZoneInfo.ConvertTime(ahora, Postulacion.HoraDeLaFundacion).Year;
                await using var cmd = postulaciones.Database.GetDbConnection().CreateCommand();
                cmd.Transaction = txPost.GetDbTransaction();
                cmd.CommandText = """
                    INSERT INTO postulaciones.numeros_de_postulacion (anio, ultimo)
                    SELECT @anio, siguiente FROM (
                        SELECT COALESCE(MAX(RIGHT(numero, 6)::integer), 0) + 1 AS siguiente
                        FROM postulaciones.postulaciones
                        WHERE numero ~ ('^POS-' || CAST(@anio AS text) || '-[0-9]{6}$')
                    ) existentes WHERE siguiente <= 999999
                    ON CONFLICT (anio) DO UPDATE SET ultimo = GREATEST(numeros_de_postulacion.ultimo + 1, EXCLUDED.ultimo)
                    WHERE numeros_de_postulacion.ultimo < 999999
                    RETURNING ultimo
                    """;
                var parametro = cmd.CreateParameter();
                parametro.ParameterName = "anio";
                parametro.Value = anio;
                cmd.Parameters.Add(parametro);
                var siguiente = await cmd.ExecuteScalarAsync(ct) as int?
                    ?? throw new InvalidOperationException("Numeración anual agotada.");
                return NumeroPostulacion.Crear(anio, siguiente).Valor;
            }
            foreach (var caso in casos.Where(c => c.Ciclo.HasValue))
            {
                // Ciclo y expedientes se crean juntos. Nunca resembrar un ciclo ya usado.
                if (await postulaciones.Ciclos.AnyAsync(c => c.Id == Id(lote,caso,2), ct)) continue;
                var ahora = contexto.Aislado ? contexto.Ahora : DateTimeOffset.UtcNow;
                var apertura = caso.Ciclo == EstadoCiclo.Programado
                    ? (caso.Temporizado ? ahora.AddMinutes(2) : ahora.AddDays(7)) : ahora.AddDays(-7);
                var cierre = caso.Ciclo == EstadoCiclo.Cerrado ? ahora.AddDays(-1) :
                    caso.Temporizado ? ahora.AddMinutes(5) : ahora.AddDays(30);
                var vencido = caso.Estado is EstadoPostulacion.NoElegible or EstadoPostulacion.EnEvaluacion;
                var limite = vencido ? ahora.AddHours(-12) : caso.Temporizado
                    ? ahora.AddMinutes(caso.Ciclo == EstadoCiclo.Cerrado ? 5 : 12) : cierre.AddDays(30);
                var documentos = contexto.Manifiesto.CicloEnCurso.Documentos;
                var ciclo = SembradorArea1.CrearCiclo(Id(lote,caso,2), Id(lote,caso,0), contexto.PeriodoActual.Id,
                    contexto.PeriodoActual.Codigo, caso.Area == "A2" ? 2 : 5, apertura, cierre, limite, caso.Ciclo!.Value,
                    caso.Ciclo == EstadoCiclo.Cerrado, vencido, documentos, contexto, contexto.Manifiesto, Nombre(lote,caso));
                if (ciclo.CierreProcesado)
                {
                    var recibidas = (caso.Estado.HasValue ? 1 : 0) + caso.Controles;
                    ciclo.TotalesCierre = JsonSerializer.Serialize(new TotalesDeCierre(recibidas, 0, 0, recibidas),
                        new JsonSerializerOptions(JsonSerializerDefaults.Web));
                }
                postulaciones.Ciclos.Add(ciclo);

                async Task Expediente(int indice, Guid postulanteId, CandidatoManifiesto datos, EstadoPostulacion estado, string docs)
                {
                    var id = Id(lote,caso,3 + indice);
                    SembradorArea1.AgregarPostulacion(postulaciones, contexto, id, ciclo,
                        postulanteId, datos, ReservaDocumento(lote,caso,indice), estado.ToString(), docs,
                        estado == EstadoPostulacion.EnPreparacion ? null : await NumeroReal(ahora),
                        "Documento obligatorio rechazado", ["ConstanciaAcademica"], ahora.AddDays(-3), documentos, ahora, ct);
                    var fila = postulaciones.Postulaciones.Local.Single(p => p.Id == id);
                    fila.FechaLimitePropia = null;
                    foreach (var version in fila.Documentos.SelectMany(d => d.Versiones).Where(v => v.RevisadaEn.HasValue))
                        version.RevisadaEn = cierre.AddHours(1);
                    // La historia precargada respeta la cronología real del ciclo.
                    var cambios = postulaciones.CambiosDePostulacion.Local.Where(x => x.PostulacionId == id).ToArray();
                    foreach (var cambio in cambios)
                        cambio.Fecha = cambio.Nuevo switch
                        {
                            EstadoPostulacion.Recibida => ahora.AddDays(-3),
                            EstadoPostulacion.EnVerificacion => cierre.AddMinutes(1),
                            EstadoPostulacion.EnEvaluacion or EstadoPostulacion.NoElegible => limite.AddMinutes(1),
                            _ => cambio.Fecha
                        };
                }

                if (caso.Estado.HasValue) await Expediente(0, perfil.Id, candidato, caso.Estado.Value, caso.Docs);
                for (var i = 1; i <= caso.Controles; i++)
                {
                    var adicional = contexto.Manifiesto.Candidato($"candidato{i}");
                    var adicionalId = Identificadores.Id(adicional.NumeroReservado);
                    if (!await postulaciones.Postulantes.AnyAsync(p => p.Id == adicionalId, ct))
                        throw new InvalidOperationException("Falta candidato de la semilla base.");
                    var estado = caso.N == 13 ? EstadoPostulacion.EnPreparacion :
                        caso.Area == "A2" ? EstadoPostulacion.EnEvaluacion : EstadoPostulacion.EnVerificacion;
                    var docs = caso.N == 13 ? "SinCargar" :
                        caso.N == 14 && i == 2 ? "Mixto" : "Aprobados";
                    await Expediente(i, adicionalId, adicional, estado, docs);
                }
                await postulaciones.SaveChangesAsync(ct);
            }
            await txPost.CommitAsync(ct);
        }

        foreach (var caso in casos.Where(c => c.N is 20 or 21 or 23))
        {
            var cicloId = Id(lote, caso, 2);
            var postulacionesDelCiclo = await postulaciones.Postulaciones.AsNoTracking().Where(p => p.CicloId == cicloId)
                .OrderBy(p => p.Id).Select(p => new { p.Id, p.PostulanteId }).ToListAsync(ct);
            if (postulacionesDelCiclo.Count != 1 + caso.Controles)
                throw new InvalidOperationException($"Faltan postulaciones de {Nombre(lote, caso)}.");
            await SembradorArea2.PrepararRevisionCertificacionAsync(cadenas, contexto, Id(lote, caso), cicloId,
                postulacionesDelCiclo.Select(p => (p.Id, p.PostulanteId)).ToArray(), caso.N == 21, verificar, ct);
        }

        await VerificarOAsignarEvaluadores(false);
        var errores = new List<string>();
        foreach (var caso in casos)
        {
            var id = Id(lote,caso,0);
            if (!alcance.Contains(id) || !await programas.Programas.AnyAsync(p => p.Id == id, ct) ||
                !await programas.VistaDePresupuesto.AnyAsync(v => v.ProgramaId == id && v.CoordinadorId == contexto.Identidades.CoordinadorId, ct))
                errores.Add($"{Nombre(lote,caso)}: falta programa, alcance o proyección.");
            var ciclo = await postulaciones.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == Id(lote,caso,2), ct);
            if (caso.Ciclo.HasValue && (ciclo == null || ciclo.ProgramaId != id))
                errores.Add($"{Nombre(lote,caso)}: falta ciclo o vínculo.");
            var expedientes = await postulaciones.Postulaciones.AsNoTracking().Where(p => p.CicloId == Id(lote,caso,2)).ToListAsync(ct);
            if (caso.Estado.HasValue && !expedientes.Any(p => p.Id == Id(lote,caso,3) && p.PostulanteId == perfil.Id && p.ProgramaId == id))
                errores.Add($"{Nombre(lote,caso)}: falta expediente propio.");
            for (var i = 1; i <= caso.Controles; i++)
                if (!expedientes.Any(p => p.Id == Id(lote,caso,3+i) && p.ProgramaId == id))
                    errores.Add($"{Nombre(lote,caso)}: falta expediente de control {i}.");
            Console.WriteLine($"{Nombre(lote,caso)} | programa: {id} | ciclo: {ciclo?.Estado.ToString() ?? "sin ciclo reservado"}" +
                (ciclo == null ? "" : $" | apertura {ciclo.Apertura:u} | cierre {ciclo.Cierre:u} | subsanación {ciclo.LimiteSubsanacion:u}"));
            foreach (var p in expedientes.OrderBy(p => p.Id))
                Console.WriteLine($"  {(p.PostulanteId == perfil.Id ? "Propio" : "Control")} {p.Numero ?? "(sin número)"}: {p.Estado}");
        }
        if (errores.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, errores));
        Console.WriteLine($"Lote {lote:D2}: {casos.Length} escenarios verificados. Fechas UTC. El lote no se reinicia al repetir.");
    }
}
