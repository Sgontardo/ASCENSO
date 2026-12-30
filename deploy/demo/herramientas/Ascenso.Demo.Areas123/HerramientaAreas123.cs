using System.Globalization;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Reservas;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Demo.Areas123;

public sealed record ResumenVerificacion(
    IReadOnlyList<string> Errores,
    int Programas,
    int Postulaciones,
    int Evaluaciones,
    int PosicionesRanking,
    int EntradasListaEspera)
{
    public bool EsValida => Errores.Count == 0;
}

public static class HerramientaAreas123
{
    public static async Task MigrarAsync(CadenasDeConexion cadenas, ContextoAreas123 contexto, CancellationToken ct = default)
    {
        contexto.ConfigurarCifradoDeProgramas();
        await using (var db = contexto.CrearContextoProgramas(cadenas.Programas))
            await db.Database.MigrateAsync(ct);
        await using (var db = contexto.CrearContextoPostulacion(cadenas.Postulacion))
            await db.Database.MigrateAsync(ct);
        await using (var db = contexto.CrearContextoEvaluacion(cadenas.Evaluacion))
            await db.Database.MigrateAsync(ct);
    }

    public static async Task SembrarAsync(CadenasDeConexion cadenas, ContextoAreas123 contexto, CancellationToken ct = default)
    {
        contexto.ConfigurarCifradoDeProgramas();
        await using (var db = contexto.CrearContextoProgramas(cadenas.Programas))
            await AsegurarSinPendientesAsync(db, "ascenso_programas", ct);
        await using (var db = contexto.CrearContextoPostulacion(cadenas.Postulacion))
            await AsegurarSinPendientesAsync(db, "ascenso_postulacion", ct);
        await using (var db = contexto.CrearContextoEvaluacion(cadenas.Evaluacion))
            await AsegurarSinPendientesAsync(db, "ascenso_evaluacion", ct);

        // Orden estricto de dependencias: Área 3 → Área 1 → Área 2, una transacción por base.
        await SembradorArea3.SembrarAsync(cadenas, contexto, ct);
        await SembradorArea1.SembrarAsync(cadenas, contexto, ct);
        await SembradorArea2.SembrarAsync(cadenas, contexto, ct);
    }

    public static async Task RepararVistaProgramasAsync(CadenasDeConexion cadenas, ContextoAreas123 contexto, CancellationToken ct = default)
    {
        await using var db = contexto.CrearContextoProgramas(cadenas.Programas);
        await AsegurarSinPendientesAsync(db, "ascenso_programas", ct);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var coordinador = await db.Programas.AsNoTracking().Where(p => p.Id == contexto.ProgramaId)
            .Select(p => (Guid?)p.CoordinadorId).SingleOrDefaultAsync(ct);
        if (coordinador != contexto.Identidades.CoordinadorId)
            throw new InvalidOperationException("El programa principal no existe o su coordinador no coincide con coordinador.demo. No se cambió la asignación.");
        await SembradorArea3.ActualizarVistaDemoAsync(db, contexto, ct);
        await transaccion.CommitAsync(ct);
    }

    public static async Task<ResumenVerificacion> VerificarAsync(
        CadenasDeConexion cadenas, ContextoAreas123 contexto, CancellationToken ct = default)
    {
        contexto.ConfigurarCifradoDeProgramas();
        var errores = new List<string>();
        var m = contexto.Manifiesto;

        await using var dbProgramas = contexto.CrearContextoProgramas(cadenas.Programas);
        await using var dbPostulacion = contexto.CrearContextoPostulacion(cadenas.Postulacion);
        await using var dbEvaluacion = contexto.CrearContextoEvaluacion(cadenas.Evaluacion);

        await AsegurarSinPendientesAsync(dbProgramas, "ascenso_programas", ct);
        await AsegurarSinPendientesAsync(dbPostulacion, "ascenso_postulacion", ct);
        await AsegurarSinPendientesAsync(dbEvaluacion, "ascenso_evaluacion", ct);

        await VerificarArea3Async(dbProgramas, contexto, errores, ct);
        await VerificarArea1Async(dbPostulacion, contexto, errores, ct);
        var posiciones = await VerificarArea2Async(dbEvaluacion, contexto, errores, ct);

        await VerificarHistorialDeMigracionesAsync(cadenas, errores, ct);

        var programas = await dbProgramas.Programas.CountAsync(ct);
        var postulaciones = await dbPostulacion.Postulaciones.CountAsync(ct);
        var evaluaciones = await dbEvaluacion.Evaluaciones.CountAsync(ct);
        var entradasLista = await dbEvaluacion.ListasDeEspera.AsNoTracking()
            .Where(l => l.CicloId == new CicloId(Ids.CicloConsolidadoId))
            .Select(l => l.Entradas.Count)
            .SingleOrDefaultAsync(ct);

        return new ResumenVerificacion(errores, programas, postulaciones, evaluaciones, posiciones, entradasLista);
    }

    private static async Task VerificarArea3Async(
        Ascenso.Programas.Infrastructure.Persistence.BecasDbContext db,
        ContextoAreas123 contexto, List<string> errores, CancellationToken ct)
    {
        var m = contexto.Manifiesto;
        var programa = await db.Programas.AsNoTracking()
            .Include(p => p.Aportes)
            .Include(p => p.Reservas)
            .SingleOrDefaultAsync(p => p.Id == contexto.ProgramaId, ct);
        if (programa is null)
        {
            errores.Add("Área 3: falta el programa principal.");
            return;
        }

        if (programa.Estado != EstadoPrograma.Vigente)
            errores.Add($"Área 3: el programa principal está en estado {programa.Estado}.");
        if (programa.CoordinadorId != contexto.Identidades.CoordinadorId)
            errores.Add("Área 3: el programa principal no está asignado a coordinador.demo.");
        if (!await db.VistaDePresupuesto.AsNoTracking().AnyAsync(f => f.ProgramaId == programa.Id &&
                f.CoordinadorId == programa.CoordinadorId, ct))
            errores.Add("Área 3: falta la vista de presupuesto del programa principal o su coordinador no coincide. Use -RepararVistaProgramas.");
        if (programa.Configuracion is null)
            errores.Add("Área 3: el programa principal no tiene configuración guardada.");
        if (programa.PermiteAcumulacion != m.Programa.PermiteAcumulacion)
            errores.Add("Área 3: la política de acumulación no coincide con la semilla HU-02; use una demo nueva.");
        if (programa.Aportes.Count != 1 || programa.Aportes.Single().Monto.Valor != m.Aporte.Monto)
            errores.Add("Área 3: falta el aporte del donante o su monto no coincide.");

        var programaHu02 = await db.Programas.AsNoTracking().Include(p => p.Aportes)
            .SingleOrDefaultAsync(p => p.Id == Ids.ProgramaHu02Id, ct);
        if (programaHu02 is null || programaHu02.Estado != EstadoPrograma.Vigente ||
            programaHu02.PermiteAcumulacion || programaHu02.Configuracion is null ||
            programaHu02.PeriodoInicioId != contexto.PeriodoActual.Id ||
            programaHu02.Cupo.Valor != m.Hu02.Cupo || programaHu02.Nombre.Valor != m.Hu02.Nombre ||
            programaHu02.Cobertura != programa.Cobertura ||
            !programaHu02.Aportes.Any(a => a.Id == Ids.AporteHu02Id))
            errores.Add("HU-02: falta el programa independiente vigente sin acumulación o su configuración no coincide.");

        var control = m.Candidato("demo");
        if (await db.HistorialBecas.AsNoTracking().AnyAsync(h =>
                h.PostulanteId == Identificadores.Id(control.NumeroReservado) &&
                (h.Estado == "Otorgada" || h.Estado == "Activa" || h.Estado == "Suspendida" || h.Estado == "Renovada"), ct))
            errores.Add("HU-02: el postulante de control ya tiene una beca vigente; use una demo nueva para el caso permitido.");
        if (!await db.Donantes.AsNoTracking().AnyAsync(d => d.Id == Ids.DonanteId, ct))
            errores.Add("Área 3: falta el donante de demostración.");

        var universidad = await db.Universidades.AsNoTracking()
            .Include(u => u.Convenios)
            .Include(u => u.Carreras)
            .Include(u => u.Costos)
            .SingleOrDefaultAsync(u => u.Id == Ids.UniversidadId, ct);
        if (universidad is null)
        {
            errores.Add("Área 3: falta la universidad aliada de demostración.");
        }
        else
        {
            if (!universidad.Convenios.Any(c => c.Id == Ids.ConvenioId && c.Estado == Ascenso.Programas.Domain.Universidades.EstadoConvenio.Vigente))
                errores.Add("Área 3: la universidad no tiene el convenio vigente de demostración.");
            if (!universidad.Carreras.Any(c => c.Id == Ids.CarreraId))
                errores.Add("Área 3: falta la carrera de demostración de la universidad.");
            if (!universidad.Costos.Any(c => c.Id == Ids.CostoMatriculaId &&
                                             c.Monto.Valor == m.Universidad.Carreras[0].Costo))
                errores.Add("Área 3: falta el costo de matrícula de referencia de demostración.");
            if (!string.Equals(universidad.DatosBancarios.Banco, m.Universidad.DatosBancarios.Banco, StringComparison.Ordinal))
                errores.Add("Área 3: los datos bancarios cifrados no se descifran con la configuración actual.");
        }

        var ofertas = await db.Ofertas.AsNoTracking()
            .Where(o => o.ProgramaId == contexto.ProgramaId)
            .ToListAsync(ct);
        if (!ofertas.Any(o => o.Id == Ids.OfertaEmitidaId && o.Estado == EstadoOferta.Emitida))
            errores.Add("Área 3: falta la oferta Emitida de demostración.");
        if (!ofertas.Any(o => o.Id == Ids.OfertaAceptadaId && o.Estado == EstadoOferta.Aceptada &&
                              o.BecaId == Ids.BecaId && o.ReservaId == Ids.ReservaBecaId))
            errores.Add("Área 3: falta la oferta Aceptada vinculada a la beca activa.");

        if (!await db.Becarios.AsNoTracking().AnyAsync(b => b.Id == Ids.BecarioId && b.OfertaDeOrigenId == Ids.OfertaAceptadaId, ct))
            errores.Add("Área 3: falta el becario habilitado de demostración.");

        var compromiso = await db.Compromisos.AsNoTracking().Include("_versiones")
            .SingleOrDefaultAsync(c => c.Id == Ids.CompromisoId, ct);
        if (compromiso is null)
            errores.Add("Área 3: falta el compromiso del becario.");
        else
        {
            if (compromiso.Estado != EstadoCompromiso.EnRevision)
                errores.Add($"Área 3: el compromiso está en estado {compromiso.Estado} y se esperaba EnRevision.");
            if (compromiso.Versiones.Count == 0)
                errores.Add("Área 3: el compromiso no tiene versión cargada para revisión.");
        }

        if (!await db.EstadosDeBeca.AsNoTracking().AnyAsync(e => e.BecaId == Ids.BecaId && e.Estado == "Activa", ct))
            errores.Add("Área 3: la beca activa no figura en estados_de_beca.");
        if (!await db.HistorialBecas.AsNoTracking().AnyAsync(h => h.BecaId == Ids.BecaId && h.Estado == "Activa", ct))
            errores.Add("Área 3: la beca activa no figura en el historial de becas.");

        var reservaBeca = programa.Reservas.SingleOrDefault(r => r.Id == Ids.ReservaBecaId);
        if (reservaBeca is null || reservaBeca.Origen != OrigenDeReserva.Beca || reservaBeca.OrigenId != Ids.BecaId)
            errores.Add("Área 3: falta la reserva vinculada a la beca activa.");
        else if (!reservaBeca.EstaVigente || !reservaBeca.OcupaCupo)
            errores.Add("Área 3: la reserva de la beca activa no está vigente u ocupa cupo.");

        var reservasVigentes = programa.Reservas.Count(r => r.EstaVigente);
        if (reservasVigentes != 2)
            errores.Add($"Área 3: se esperaban 2 reservas vigentes y hay {reservasVigentes}.");
        if (programa.CupoDisponible <= 0 || programa.Disponible.Valor <= 0)
            errores.Add("Área 3: el programa no conserva cupo o presupuesto disponible.");
    }

    private static async Task VerificarArea1Async(
        Ascenso.Postulaciones.Infrastructure.Persistencia.PostulacionesDbContext db,
        ContextoAreas123 contexto, List<string> errores, CancellationToken ct)
    {
        var m = contexto.Manifiesto;
        var candidatoDemo = m.Candidato("demo");
        var cuentaBecario = contexto.Identidades.BecarioCuentaId.ToString();
        var perfilBecario = await db.Postulantes.AsNoTracking().SingleOrDefaultAsync(p => p.CuentaId == cuentaBecario, ct);
        if (perfilBecario is null || $"{perfilBecario.TipoIdentificacion}-{perfilBecario.NumeroIdentificacion}" != m.BecaActiva.IdentificacionBecario)
            errores.Add("Área 1: el perfil de becario.demo no coincide con la identificación del historial de becas; use una demo nueva.");
        var cuentaId = contexto.Identidades.PostulanteCuentaId.ToString();
        var perfil = await db.Postulantes.AsNoTracking().SingleOrDefaultAsync(p => p.CuentaId == cuentaId, ct);
        if (perfil is null)
        {
            errores.Add("Área 1: falta el perfil de postulante.demo vinculado a la cuenta real.");
        }
        else
        {
            if (!perfil.IngresoFamiliarCifrado.StartsWith("v1.", StringComparison.Ordinal) ||
                !perfil.IntegrantesCifrado.StartsWith("v1.", StringComparison.Ordinal))
                errores.Add("Área 1: los datos socioeconómicos no están cifrados con el formato esperado.");
            try
            {
                var ingreso = decimal.Parse(
                    contexto.CifradorDePostulaciones.Descifrar(perfil.IngresoFamiliarCifrado),
                    CultureInfo.InvariantCulture);
                var integrantes = int.Parse(
                    contexto.CifradorDePostulaciones.Descifrar(perfil.IntegrantesCifrado),
                    CultureInfo.InvariantCulture);
                if (ingreso != candidatoDemo.IngresoFamiliar || integrantes != candidatoDemo.Integrantes)
                    errores.Add("Área 1: los datos socioeconómicos descifrados no coinciden con el manifiesto.");
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException or System.Security.Cryptography.CryptographicException)
            {
                errores.Add("Área 1: no se pudieron descifrar los datos socioeconómicos con CifradorAesGcm.");
            }
        }

        var cicloEnCurso = await db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == Ids.CicloEnCursoId, ct);
        if (cicloEnCurso is null)
            errores.Add("Área 1: falta el ciclo abierto de demostración.");
        else
        {
            if (cicloEnCurso.Estado != EstadoCiclo.Abierto)
                errores.Add($"Área 1: el ciclo en curso está en estado {cicloEnCurso.Estado}.");
            if (cicloEnCurso.ProgramaId != contexto.ProgramaId ||
                cicloEnCurso.PeriodoAcademicoId != contexto.PeriodoActual.Id)
                errores.Add("Área 1: el ciclo en curso no está asociado al programa principal y periodo actual.");
        }

        var cicloConsolidado = await db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == Ids.CicloConsolidadoId, ct);
        if (cicloConsolidado is null)
            errores.Add("Área 1: falta el ciclo consolidado de demostración.");
        else if (cicloConsolidado.Estado != EstadoCiclo.Cerrado)
            errores.Add("Área 1: el ciclo consolidado no está cerrado.");

        var cicloHu02 = await db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == Ids.CicloHu02Id, ct);
        if (cicloHu02 is null || cicloHu02.ProgramaId != Ids.ProgramaHu02Id ||
            cicloHu02.PeriodoAcademicoId != contexto.PeriodoActual.Id || cicloHu02.Cupo != m.Hu02.Cupo ||
            cicloHu02.Estado != EstadoCiclo.Abierto || cicloHu02.Apertura > contexto.Ahora || cicloHu02.Cierre <= contexto.Ahora)
            errores.Add("HU-02: falta el ciclo abierto del programa de prueba en el periodo actual o su ventana venció.");

        var postulaciones = await db.Postulaciones.AsNoTracking()
            .Include(p => p.Documentos)
            .ThenInclude(d => d.Versiones)
            .ToListAsync(ct);
        foreach (var esperada in m.CicloEnCurso.Postulaciones)
        {
            var id = Identificadores.Id(esperada.NumeroReservado);
            var fila = postulaciones.SingleOrDefault(p => p.Id == id);
            if (fila is null)
            {
                errores.Add($"Área 1: falta la postulación '{esperada.Clave}'.");
                continue;
            }
            var estadoEsperado = Enum.Parse<EstadoPostulacion>(esperada.Estado, ignoreCase: true);
            if (fila.Estado != estadoEsperado)
                errores.Add($"Área 1: la postulación '{esperada.Clave}' está en {fila.Estado} y se esperaba {estadoEsperado}.");
            if (fila.CicloId != Ids.CicloEnCursoId || fila.ProgramaId != contexto.ProgramaId)
                errores.Add($"Área 1: la postulación '{esperada.Clave}' no pertenece al ciclo en curso del programa.");
        }

        foreach (var esperada in m.CicloConsolidado.Postulaciones)
        {
            var id = Identificadores.Id(esperada.NumeroReservado);
            var fila = postulaciones.SingleOrDefault(p => p.Id == id);
            if (fila is null)
                errores.Add($"Área 1: falta la postulación consolidada '{esperada.Clave}'.");
            else if (fila.CicloId != Ids.CicloConsolidadoId)
                errores.Add($"Área 1: la postulación consolidada '{esperada.Clave}' no pertenece al ciclo consolidado.");
        }

        var estados = postulaciones.Where(p => p.CicloId == Ids.CicloEnCursoId).Select(p => p.Estado).Distinct().ToList();
        foreach (var requerido in new[]
                 {
                     EstadoPostulacion.EnPreparacion, EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion,
                     EstadoPostulacion.EnEvaluacion, EstadoPostulacion.NoElegible
                 })
        {
            if (!estados.Contains(requerido))
                errores.Add($"Área 1: no existe una postulación en estado {requerido}.");
        }

        var estadosDocumentos = postulaciones
            .SelectMany(p => p.Documentos)
            .SelectMany(d => d.Versiones)
            .Select(v => v.Estado)
            .Distinct()
            .ToList();
        if (!estadosDocumentos.Contains(EstadoDocumento.Aprobado))
            errores.Add("Área 1: no existen documentos aprobados de demostración.");
        if (!estadosDocumentos.Contains(EstadoDocumento.Rechazado))
            errores.Add("Área 1: no existen documentos rechazados de demostración.");

        var noElegible = postulaciones.SingleOrDefault(p => p.Id == Identificadores.Id(
            m.PostulacionEnCurso("noElegible").NumeroReservado));
        if (noElegible?.MotivoNoElegible is null)
            errores.Add("Área 1: la postulación NoElegible no tiene motivo registrado.");
    }

    private static async Task<int> VerificarArea2Async(
        Ascenso.Evaluacion.Infrastructure.Persistencia.EvaluacionDbContext db,
        ContextoAreas123 contexto, List<string> errores, CancellationToken ct)
    {
        var m = contexto.Manifiesto;
        var programaId = new ProgramaId(contexto.ProgramaId);

        var comite = await db.Comites.AsNoTracking().SingleOrDefaultAsync(c => c.ProgramaId == programaId, ct);
        if (comite is null)
            errores.Add("Área 2: falta el comité evaluador del programa.");
        else
        {
            if (comite.JefaturaId is null || comite.JefaturaId.Value.Valor != contexto.Identidades.Evaluador1Id)
                errores.Add("Área 2: la jefatura del comité no corresponde a evaluador1.demo.");
            if (comite.Miembros.Count != 2 || comite.Miembros.Any(x => !x.EstaActivo))
                errores.Add("Área 2: el comité debe tener exactamente dos miembros activos.");
            if (!comite.Miembros.Any(x => x.UsuarioId.Valor == contexto.Identidades.Evaluador2Id))
                errores.Add("Área 2: falta evaluador2.demo en el comité.");
        }

        var cicloEnCurso = await db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == new CicloId(Ids.CicloEnCursoId), ct);
        if (cicloEnCurso is null)
            errores.Add("Área 2: falta el ciclo de evaluación en curso.");
        else
        {
            var sumaPesos = cicloEnCurso.Rubrica.Criterios.Sum(c => c.Peso.Valor);
            if (sumaPesos != 100m)
                errores.Add($"Área 2: los pesos de la rúbrica del ciclo en curso suman {sumaPesos}.");
            if (cicloEnCurso.Rubrica.Estado != EstadoRubrica.Congelada)
                errores.Add("Área 2: la rúbrica del ciclo en curso no está congelada tras la asignación.");
            if (!cicloEnCurso.Periodo.EstaAbierto)
                errores.Add("Área 2: el periodo de revisión del ciclo en curso no está abierto.");
        }

        var evaluacionesEnCurso = await db.Evaluaciones.AsNoTracking()
            .Where(e => e.CicloId == new CicloId(Ids.CicloEnCursoId))
            .ToListAsync(ct);
        if (evaluacionesEnCurso.Count != 4)
            errores.Add($"Área 2: se esperaban 4 evaluaciones en el ciclo en curso y hay {evaluacionesEnCurso.Count}.");
        if (evaluacionesEnCurso.Count(e => e.Estado == EstadoEvaluacion.Enviada) != 3)
            errores.Add("Área 2: el ciclo en curso debe tener 3 evaluaciones Enviadas.");
        if (evaluacionesEnCurso.Count(e => e.Estado == EstadoEvaluacion.Asignada) != 1)
            errores.Add("Área 2: el ciclo en curso debe tener 1 evaluación Asignada.");

        var gruposEnviados = evaluacionesEnCurso
            .Where(e => e.Estado == EstadoEvaluacion.Enviada && e.Puntaje is not null)
            .GroupBy(e => e.PostulacionId.Valor)
            .Select(g => g.Max(e => e.Puntaje!.Valor) - g.Min(e => e.Puntaje!.Valor))
            .ToList();
        if (!gruposEnviados.Any(diferencia => diferencia > m.Evaluacion.UmbralDiscrepancia))
            errores.Add("Área 2: no existe una postulación con discrepancia superior al umbral.");

        var cicloConsolidado = await db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == new CicloId(Ids.CicloConsolidadoId), ct);
        if (cicloConsolidado is null)
        {
            errores.Add("Área 2: falta el ciclo consolidado.");
        }
        else
        {
            var sumaPesos = cicloConsolidado.Rubrica.Criterios.Sum(c => c.Peso.Valor);
            if (sumaPesos != 100m)
                errores.Add($"Área 2: los pesos de la rúbrica del ciclo consolidado suman {sumaPesos}.");
            if (!cicloConsolidado.Periodo.EstaCerrado)
                errores.Add("Área 2: el periodo de revisión del ciclo consolidado no está cerrado.");
        }

        var ranking = await db.Rankings.AsNoTracking().SingleOrDefaultAsync(r => r.CicloId == new CicloId(Ids.CicloConsolidadoId), ct);
        if (ranking is null)
        {
            errores.Add("Área 2: falta el ranking del ciclo consolidado.");
        }
        else
        {
            if (ranking.Estado != EstadoRanking.Emitido)
                errores.Add("Área 2: el ranking del ciclo consolidado no está Emitido.");
            if (ranking.Posiciones.Count == 0)
                errores.Add("Área 2: el ranking no tiene posiciones.");
            if (ranking.Posiciones.Count(p => p.Ubicacion == UbicacionRespectoDelCorte.DentroDelCorte) != 1)
                errores.Add("Área 2: el ranking consolidado debe tener una posición dentro del corte.");
            if (ranking.Posiciones.Count(p => p.Ubicacion == UbicacionRespectoDelCorte.ListaDeEspera) != 2)
                errores.Add("Área 2: el ranking consolidado debe tener dos posiciones en lista de espera.");
            if (ranking.Posiciones.Count(p => p.Ubicacion == UbicacionRespectoDelCorte.BajoPuntajeMinimo) != 1)
                errores.Add("Área 2: el ranking consolidado debe tener una posición bajo el puntaje mínimo.");
            if (!ranking.Seleccionadas.Any() || ranking.EmitidoEn is null)
                errores.Add("Área 2: el ranking Emitido no registra seleccionadas o fecha de emisión.");
        }

        var lista = await db.ListasDeEspera.AsNoTracking().SingleOrDefaultAsync(l => l.CicloId == new CicloId(Ids.CicloConsolidadoId), ct);
        if (lista is null)
        {
            errores.Add("Área 2: falta la lista de espera del ciclo consolidado.");
        }
        else
        {
            var hoy = DateOnly.FromDateTime(contexto.Ahora.UtcDateTime);
            if (lista.EstaCerrada)
                errores.Add("Área 2: la lista de espera no está vigente porque figura cerrada.");
            if (lista.Vigencia.Hasta <= hoy)
                errores.Add("Área 2: la vigencia de la lista de espera no es futura.");
            if (lista.Entradas.Count != 2)
                errores.Add($"Área 2: se esperaban 2 entradas en lista de espera y hay {lista.Entradas.Count}.");
            if (lista.Entradas.Any(e => e.Estado != EstadoDeEntradaEnListaDeEspera.EnEspera))
                errores.Add("Área 2: las entradas de lista de espera deben estar EnEspera.");
            if (lista.Entradas.Select(e => e.Posicion).Distinct().Count() != lista.Entradas.Count)
                errores.Add("Área 2: hay posiciones de lista de espera duplicadas.");
        }

        return ranking?.Posiciones.Count ?? 0;
    }

    private static async Task VerificarHistorialDeMigracionesAsync(
        CadenasDeConexion cadenas, List<string> errores, CancellationToken ct)
    {
        async Task<List<string>> TablasAsync(string cadena, string esquema)
        {
            await using var conexion = new NpgsqlConnection(cadena);
            await conexion.OpenAsync(ct);
            await using var comando = new NpgsqlCommand(
                "SELECT table_name FROM information_schema.tables WHERE table_schema = @esquema", conexion);
            comando.Parameters.AddWithValue("esquema", esquema);
            var tablas = new List<string>();
            await using var lector = await comando.ExecuteReaderAsync(ct);
            while (await lector.ReadAsync(ct)) tablas.Add(lector.GetString(0));
            return tablas;
        }

        if (!(await TablasAsync(cadenas.Programas, "programas")).Contains("__ef_migrations_history"))
            errores.Add("Área 3: falta la tabla de historial __ef_migrations_history en programas.");
        if (!(await TablasAsync(cadenas.Postulacion, "postulaciones")).Contains("__ef_migrations_history"))
            errores.Add("Área 1: falta la tabla de historial __ef_migrations_history en postulaciones.");
        var tablasEvaluacion = await TablasAsync(cadenas.Evaluacion, "evaluacion");
        if (!tablasEvaluacion.Contains("__historial_migraciones"))
            errores.Add("Área 2: falta la tabla de historial __historial_migraciones en evaluacion.");
        if (tablasEvaluacion.Contains("__ef_migrations_history"))
            errores.Add("Área 2: no debe existir __ef_migrations_history en evaluacion.");
    }

    private static async Task AsegurarSinPendientesAsync(DbContext db, string nombreBase, CancellationToken ct)
    {
        var pendientes = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        if (pendientes.Count > 0)
            throw new InvalidOperationException(
                $"Aplique las migraciones pendientes de {nombreBase} antes de ejecutar la herramienta de demostración.");
    }
}
