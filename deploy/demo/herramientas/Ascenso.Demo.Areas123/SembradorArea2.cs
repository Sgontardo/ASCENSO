using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using EvaluacionEntidad = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

namespace Ascenso.Demo.Areas123;

internal static class SembradorArea2
{
    public static async Task SembrarAsync(CadenasDeConexion cadenas, ContextoAreas123 contexto, CancellationToken ct)
    {
        await using var db = contexto.CrearContextoEvaluacion(cadenas.Evaluacion);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ahora = contexto.Ahora;
        var m = contexto.Manifiesto;
        var programaId = new ProgramaId(contexto.ProgramaId);
        var coordinadorId = new UsuarioId(contexto.Identidades.CoordinadorId);
        var evaluador1Id = new UsuarioId(contexto.Identidades.Evaluador1Id);
        var evaluador2Id = new UsuarioId(contexto.Identidades.Evaluador2Id);
        var definicion = CrearDefinicion(m);

        if (!await db.Comites.AnyAsync(c => c.ProgramaId == programaId, ct))
        {
            var comite = ComiteEvaluador.Conformar(programaId);
            Exigir(comite.AgregarMiembro(new MiembroCandidato(
                evaluador1Id, m.Evaluacion.Evaluador1Nombre, TipoDeMiembro.Interno), ahora), "agregar evaluador interno");
            Exigir(comite.AgregarMiembro(new MiembroCandidato(
                evaluador2Id, m.Evaluacion.Evaluador2Nombre, TipoDeMiembro.Externo), ahora), "agregar evaluador externo");
            Exigir(comite.DesignarJefatura(evaluador1Id, ahora), "designar jefatura del comité");
            db.Comites.Add(comite);
        }

        await SembrarCicloEnCursoAsync(db, contexto, m, programaId, evaluador1Id, evaluador2Id, definicion, ct);
        await SembrarCicloConsolidadoAsync(db, contexto, m, programaId, coordinadorId, evaluador1Id, evaluador2Id, definicion, ct);

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    private static DefinicionDeRubrica CrearDefinicion(ManifiestoAreas123 m) =>
        new(
            m.Evaluacion.Rubrica
                .Select(c => new DefinicionDeCriterio(c.Nombre, c.Descripcion, c.Peso, c.Minimo, c.Maximo))
                .ToList(),
            m.Evaluacion.UmbralDiscrepancia,
            m.Evaluacion.PuntajeMinimoAprobacion);

    internal static async Task PrepararRevisionCertificacionAsync(CadenasDeConexion cadenas, ContextoAreas123 contexto,
        Guid programa, Guid ciclo, (Guid Id, Guid Postulante)[] postulaciones, bool evaluacionesEnviadas,
        bool verificar, CancellationToken ct)
    {
        await using var db = contexto.CrearContextoEvaluacion(cadenas.Evaluacion);
        var programaId = new ProgramaId(programa);
        var cicloId = new CicloId(ciclo);
        var comite = await db.Comites.SingleOrDefaultAsync(c => c.ProgramaId == programaId, ct);
        var revision = await db.Ciclos.SingleOrDefaultAsync(c => c.Id == cicloId, ct);
        if (revision != null)
        {
            if (revision.ProgramaId != programaId || comite == null)
                throw new InvalidOperationException($"Vínculos de evaluación incompatibles para el ciclo {ciclo}.");
            return;
        }
        if (verificar) throw new InvalidOperationException($"Falta la revisión del ciclo {ciclo}.");

        var ahora = contexto.Ahora;
        var m = contexto.Manifiesto;
        var evaluadores = new[] { new UsuarioId(contexto.Identidades.Evaluador1Id), new UsuarioId(contexto.Identidades.Evaluador2Id) };
        if (comite == null)
        {
            comite = ComiteEvaluador.Conformar(programaId);
            Exigir(comite.AgregarMiembro(new(evaluadores[0], m.Evaluacion.Evaluador1Nombre, TipoDeMiembro.Interno), ahora), "agregar evaluador QA");
            Exigir(comite.AgregarMiembro(new(evaluadores[1], m.Evaluacion.Evaluador2Nombre, TipoDeMiembro.Externo), ahora), "agregar evaluador QA");
            Exigir(comite.DesignarJefatura(evaluadores[0], ahora), "designar jefatura QA");
            db.Comites.Add(comite);
        }

        var asignada = ahora.AddHours(-1);
        revision = CicloDeEvaluacion.Abrir(cicloId, programaId, ahora.AddDays(-7));
        Exigir(revision.GuardarRubrica(CrearDefinicion(m), asignada), "guardar rúbrica QA");
        var limite = Valor(FechaLimite.Crear(ahora.AddDays(14), asignada), "fecha límite QA");
        Exigir(revision.RegistrarAsignacion(limite, asignada), "abrir revisión QA");
        db.Ciclos.Add(revision);
        for (var i = 0; i < postulaciones.Length; i++)
        {
            var postulacion = postulaciones[i];
            foreach (var evaluador in evaluadores)
            {
                var evaluacion = EvaluacionEntidad.Asignar(cicloId, programaId, new(postulacion.Id),
                    new(postulacion.Postulante), evaluador, limite, asignada);
                if (evaluacionesEnviadas)
                {
                    Exigir(evaluacion.DeclararSinConflicto(revision.Periodo, asignada.AddMinutes(5)), "declarar sin conflicto QA");
                    Exigir(evaluacion.Enviar(CrearNotas(revision.Rubrica, 10 - i, "Evaluación ficticia de certificación"),
                        revision.Rubrica, revision.Periodo, asignada.AddMinutes(10)), "enviar evaluación QA");
                }
                db.Evaluaciones.Add(evaluacion);
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private static async Task SembrarCicloEnCursoAsync(
        EvaluacionDbContext db,
        ContextoAreas123 contexto,
        ManifiestoAreas123 m,
        ProgramaId programaId,
        UsuarioId evaluador1Id,
        UsuarioId evaluador2Id,
        DefinicionDeRubrica definicion,
        CancellationToken ct)
    {
        var ahora = contexto.Ahora;
        var cicloId = new CicloId(Ids.CicloEnCursoId);
        var ciclo = await db.Ciclos.SingleOrDefaultAsync(c => c.Id == cicloId, ct);
        if (ciclo is null)
        {
            ciclo = CicloDeEvaluacion.Abrir(cicloId, programaId, ahora.AddDays(m.CicloEnCurso.AperturaDias));
            Exigir(ciclo.GuardarRubrica(definicion, ahora.AddDays(-3)), "guardar rúbrica del ciclo en curso");
            var asignacion = ahora.AddDays(-2);
            var limite = Valor(FechaLimite.Crear(ahora.AddDays(10), asignacion), "fecha límite del ciclo en curso");
            Exigir(ciclo.RegistrarAsignacion(limite, asignacion), "abrir periodo de revisión del ciclo en curso");
            db.Ciclos.Add(ciclo);
        }

        var postulaciones = m.CicloEnCurso.Postulaciones
            .ToDictionary(p => p.Clave, p => p, StringComparer.OrdinalIgnoreCase);
        var existentes = await db.Evaluaciones.AsNoTracking()
            .Where(e => e.CicloId == cicloId)
            .Select(e => new { e.PostulacionId, e.EvaluadorId })
            .ToListAsync(ct);

        var fechaAsignacion = ahora.AddDays(-2);
        var fechaLimite = Valor(FechaLimite.Crear(ahora.AddDays(10), fechaAsignacion), "fecha límite de evaluación");
        foreach (var item in m.Evaluacion.EvaluacionesCicloEnCurso)
        {
            var postulacionManifiesto = postulaciones[item.PostulacionClave];
            var postulacionId = new PostulacionId(Identificadores.Id(postulacionManifiesto.NumeroReservado));
            var evaluadorId = EsEvaluador1(item.Evaluador) ? evaluador1Id : evaluador2Id;
            if (existentes.Any(e => e.PostulacionId == postulacionId && e.EvaluadorId == evaluadorId)) continue;

            var candidato = m.Candidato(postulacionManifiesto.CandidatoClave);
            var evaluacion = EvaluacionEntidad.Asignar(
                cicloId, programaId, postulacionId, new PostulanteId(Identificadores.Id(candidato.NumeroReservado)),
                evaluadorId, fechaLimite, fechaAsignacion);

            if (string.Equals(item.Estado, "Enviada", StringComparison.OrdinalIgnoreCase))
            {
                Exigir(evaluacion.DeclararSinConflicto(ciclo.Periodo, ahora.AddDays(-1)),
                    "declarar sin conflicto en ciclo en curso");
                var notas = CrearNotas(ciclo.Rubrica, item.Nota
                    ?? throw new InvalidOperationException("La evaluación enviada requiere nota."),
                    item.Comentario ?? "Evaluación de demostración");
                Exigir(evaluacion.Enviar(notas, ciclo.Rubrica, ciclo.Periodo, ahora.AddHours(-1)),
                    "enviar evaluación del ciclo en curso");
            }

            db.Evaluaciones.Add(evaluacion);
        }
    }

    private static async Task SembrarCicloConsolidadoAsync(
        EvaluacionDbContext db,
        ContextoAreas123 contexto,
        ManifiestoAreas123 m,
        ProgramaId programaId,
        UsuarioId coordinadorId,
        UsuarioId evaluador1Id,
        UsuarioId evaluador2Id,
        DefinicionDeRubrica definicion,
        CancellationToken ct)
    {
        var ahora = contexto.Ahora;
        var cicloId = new CicloId(Ids.CicloConsolidadoId);
        var momentoApertura = ahora.AddDays(m.CicloConsolidado.AperturaDias);
        var momentoAsignacion = ahora.AddDays(-90);
        var momentoLimite = ahora.AddDays(m.CicloConsolidado.CierreDias + 2);
        var momentoEnvio = ahora.AddDays(-84);
        var momentoCierre = ahora.AddDays(-82);
        var momentoConsolidacion = ahora.AddDays(-81);

        var ciclo = await db.Ciclos.SingleOrDefaultAsync(c => c.Id == cicloId, ct);
        var cicloNuevo = ciclo is null;
        if (ciclo is null)
        {
            ciclo = CicloDeEvaluacion.Abrir(cicloId, programaId, momentoApertura);
            Exigir(ciclo.GuardarRubrica(definicion, momentoApertura), "guardar rúbrica del ciclo consolidado");
            var limite = Valor(FechaLimite.Crear(momentoLimite, momentoAsignacion), "fecha límite del ciclo consolidado");
            Exigir(ciclo.RegistrarAsignacion(limite, momentoAsignacion), "abrir periodo del ciclo consolidado");
        }

        var existentes = await db.Evaluaciones.AsNoTracking()
            .Where(e => e.CicloId == cicloId)
            .ToListAsync(ct);
        var puntajesPorPostulacion = new Dictionary<string, List<Puntaje>>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in m.CicloConsolidado.Postulaciones)
        {
            var postulacionId = new PostulacionId(Identificadores.Id(item.NumeroReservado));
            var candidato = m.Candidato(item.CandidatoClave);
            var postulanteId = new PostulanteId(Identificadores.Id(candidato.NumeroReservado));
            var puntajes = new List<Puntaje>();

            foreach (var evaluadorId in new[] { evaluador1Id, evaluador2Id })
            {
                var existente = existentes.SingleOrDefault(e => e.PostulacionId == postulacionId && e.EvaluadorId == evaluadorId);
                if (existente?.Puntaje is not null)
                {
                    puntajes.Add(existente.Puntaje!);
                    continue;
                }

                if (!cicloNuevo)
                    throw new InvalidOperationException(
                        "El ciclo consolidado existe pero faltan evaluaciones; no se modifican datos existentes.");

                var evaluacion = EvaluacionEntidad.Asignar(
                    cicloId, programaId, postulacionId, postulanteId, evaluadorId,
                    Valor(FechaLimite.Crear(momentoLimite, momentoAsignacion), "fecha límite de evaluación consolidada"),
                    momentoAsignacion);
                Exigir(evaluacion.DeclararSinConflicto(ciclo.Periodo, momentoAsignacion.AddHours(1)),
                    "declarar sin conflicto en ciclo consolidado");
                var notas = CrearNotas(ciclo.Rubrica, item.Nota, "Evaluación consolidada de demostración");
                Exigir(evaluacion.Enviar(notas, ciclo.Rubrica, ciclo.Periodo, momentoEnvio),
                    "enviar evaluación consolidada");
                db.Evaluaciones.Add(evaluacion);
                puntajes.Add(evaluacion.Puntaje!);
            }

            puntajesPorPostulacion[item.Clave] = puntajes;
        }

        if (cicloNuevo)
        {
            Exigir(ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, coordinadorId, momentoCierre),
                "cerrar periodo de revisión del ciclo consolidado");
            db.Ciclos.Add(ciclo);
        }

        if (await db.Rankings.AnyAsync(r => r.CicloId == cicloId, ct)) return;

        var postulaciones = m.CicloConsolidado.Postulaciones.Select((item, indice) =>
        {
            var candidato = m.Candidato(item.CandidatoClave);
            return new PostulacionAConsolidar(
                new PostulacionId(Identificadores.Id(item.NumeroReservado)),
                new PostulanteId(Identificadores.Id(candidato.NumeroReservado)),
                candidato.Nombre,
                ahora.AddDays(-110).AddMinutes(indice),
                Valor(Dinero.Crear(m.CicloConsolidado.MontoEstimado), "monto estimado consolidado"),
                puntajesPorPostulacion[item.Clave],
                candidato.NumeroIdentificacion,
                Ids.UniversidadId,
                Ids.CarreraId);
        }).ToList();

        var condiciones = new CondicionesDeOtorgamiento(
            m.CicloConsolidado.Cupo,
            Valor(Dinero.Crear(m.CicloConsolidado.PresupuestoDisponible), "presupuesto del ciclo consolidado"));
        var ranking = Valor(Ranking.Consolidar(
            ciclo,
            postulaciones,
            condiciones,
            new ServicioDeConsolidacion(),
            new PoliticaDeLineaDeCorte(),
            momentoConsolidacion), "consolidar ranking del ciclo");
        var hoy = DateOnly.FromDateTime(ahora.UtcDateTime);
        var vigencia = Valor(VigenciaDeListaDeEspera.Crear(
            hoy.AddDays(m.CicloConsolidado.VigenciaListaDeEsperaDias), hoy), "vigencia de lista de espera");
        Exigir(ranking.Emitir(vigencia, coordinadorId, momentoConsolidacion, contexto.PeriodoAnteriorId),
            "emitir ranking del ciclo consolidado");
        db.Rankings.Add(ranking);

        var lista = Valor(ListaDeEspera.Conformar(ranking, ahora), "conformar lista de espera");
        db.ListasDeEspera.Add(lista);
    }

    private static List<NotaDeCriterio> CrearNotas(Rubrica rubrica, decimal nota, string comentario)
    {
        var texto = Valor(Comentario.Crear(comentario), "comentario de evaluación");
        return rubrica.Criterios
            .OrderBy(c => c.Orden)
            .Select(c => new NotaDeCriterio(c.Id, nota, texto))
            .ToList();
    }

    private static bool EsEvaluador1(string valor) =>
        string.Equals(valor, "evaluador1", StringComparison.OrdinalIgnoreCase);

    private static T Valor<T>(Result<T> resultado, string accion) =>
        resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException($"{accion}: {resultado.Error.Codigo} - {resultado.Error.Descripcion}");

    private static void Exigir(Result resultado, string accion)
    {
        if (resultado.EsFallo)
            throw new InvalidOperationException($"{accion}: {resultado.Error.Codigo} - {resultado.Error.Descripcion}");
    }
}
