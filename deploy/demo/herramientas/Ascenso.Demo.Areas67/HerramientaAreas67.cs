using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Infrastructure.Indicadores;
using Ascenso.Reporteria.Infrastructure.Institucional;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using AdminDb = Ascenso.Administracion.Infrastructure.Persistencia.AdministracionDbContext;
using ComDb = Ascenso.Comunicaciones.Infrastructure.Persistencia.ComunicacionesDbContext;
using RepDb = Ascenso.Reporteria.Infrastructure.Persistencia.ReporteriaDbContext;

namespace Ascenso.Demo.Areas67;

public sealed record ResumenVerificacionAreas67(
    IReadOnlyList<string> Errores,
    int Periodos,
    string? PeriodoActualCodigo,
    int Notificaciones,
    int NotificacionesNoLeidas,
    int Consultas,
    int Proyecciones,
    int BitacoraRegistros)
{
    public bool EsValida => Errores.Count == 0;
}

public static class HerramientaAreas67
{
    public static async Task MigrarAsync(CadenasDeConexion cadenas, CancellationToken ct = default)
    {
        await using (var db = new AdminDb(ContextoAreas67.OpcionesAdministracion(cadenas.Identidad)))
            await db.Database.MigrateAsync(ct);
        await using (var db = new ComDb(ContextoAreas67.OpcionesComunicaciones(cadenas.Comunicaciones)))
            await db.Database.MigrateAsync(ct);
        await using (var db = new RepDb(ContextoAreas67.OpcionesReporteria(cadenas.Reporteria)))
            await db.Database.MigrateAsync(ct);
    }

    public static async Task SembrarCalendarioAsync(
        CadenasDeConexion cadenas, ContextoAreas67 contexto, CancellationToken ct = default)
    {
        await using var db = contexto.CrearContextoAdministracion(cadenas.Identidad);
        await AsegurarSinPendientesAsync(db, "ascenso_identidad", ct);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var m = contexto.Manifiesto.Calendario;
        var ahora = contexto.Ahora;
        var hoy = DateOnly.FromDateTime(ahora.ToOffset(TimeSpan.FromHours(-4)).DateTime);

        var calendario = await db.Calendarios.AsTracking()
            .Include(c => c.Periodos)
            .SingleOrDefaultAsync(c => c.Id == CalendarioAcademico.IdUnico, ct);
        var esNuevo = calendario is null;
        calendario ??= CalendarioAcademico.Nuevo();

        var actuales = calendario.Periodos.Where(p => p.Estado == EstadoDePeriodo.Actual).ToList();
        if (actuales.Count > 1)
            throw new InvalidOperationException("Ya existen varios periodos Actual en ascenso_identidad; deje uno solo.");
        if (actuales.Count == 0)
            AsegurarPeriodo(calendario, m.Actual, EstadoDePeriodo.Actual, hoy, ahora);
        if (!calendario.Periodos.Any(p => p.Estado == EstadoDePeriodo.Futuro))
            AsegurarPeriodo(calendario, m.Futuro, EstadoDePeriodo.Futuro, hoy, ahora);

        if (esNuevo) db.Calendarios.Add(calendario);
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    public static async Task SembrarAsync(
        CadenasDeConexion cadenas, ContextoAreas67 contexto, CancellationToken ct = default)
    {
        await AsegurarMigracionesAplicadasAsync(cadenas, ct);
        await SembrarCalendarioAsync(cadenas, contexto, ct);
        await SembradorComunicaciones.SembrarAsync(cadenas, contexto, ct);
        await SembradorReporteria.SembrarAsync(cadenas, contexto, ct);
    }

    public static async Task<ResumenVerificacionAreas67> VerificarAsync(
        CadenasDeConexion cadenas, ContextoAreas67 contexto, CancellationToken ct = default)
    {
        await AsegurarMigracionesAplicadasAsync(cadenas, ct);
        var errores = new List<string>();
        var m = contexto.Manifiesto;

        await using var dbAdmin = contexto.CrearContextoAdministracion(cadenas.Identidad);
        await using var dbCom = contexto.CrearContextoComunicaciones(cadenas.Comunicaciones);
        await using var dbRep = contexto.CrearContextoReporteria(cadenas.Reporteria);

        var calendario = await dbAdmin.Calendarios.AsNoTracking()
            .Include(c => c.Periodos)
            .SingleOrDefaultAsync(c => c.Id == CalendarioAcademico.IdUnico, ct);
        var periodos = calendario?.Periodos ?? Array.Empty<PeriodoAcademico>();
        if (calendario is null)
            errores.Add("Ãrea 7: falta el calendario acadÃ©mico.");
        else
        {
            var actuales = periodos.Where(p => p.Estado == EstadoDePeriodo.Actual).ToList();
            if (actuales.Count != 1)
                errores.Add($"Ãrea 7: se esperaba exactamente un periodo Actual y hay {actuales.Count}.");
            if (!periodos.Any(p => p.Estado == EstadoDePeriodo.Futuro))
                errores.Add("Ãrea 7: falta un periodo Futuro para HU-78.");
        }

        var notificaciones = await dbCom.Notificaciones.AsNoTracking().ToListAsync(ct);
        foreach (var esperada in m.Comunicaciones.Notificaciones)
        {
            var id = Identificadores.Id(esperada.NumeroReservado);
            if (!notificaciones.Any(n => n.Id.Valor == id))
                errores.Add($"Ãrea 6: falta la notificaciÃ³n reservada {esperada.NumeroReservado}.");
        }
        if (!notificaciones.Any(n => n.LeidaEn is null))
            errores.Add("Ãrea 6: falta una notificaciÃ³n no leÃ­da para la campana HU-62.");
        if (!await dbCom.PoliticasDeComunicacion.AsNoTracking()
                .AnyAsync(p => p.ProgramaId == contexto.ProgramaId, ct))
            errores.Add("Ãrea 6: falta la polÃ­tica de comunicaciÃ³n del programa principal.");

        var consultas = await dbCom.Consultas.AsNoTracking().Include(c => c.Mensajes).ToListAsync(ct);
        var consultaEsperadaId = Identificadores.Id(m.Comunicaciones.Consulta.NumeroReservado);
        var consulta = consultas.SingleOrDefault(c => c.Id == consultaEsperadaId);
        if (consulta is null)
            errores.Add("Ãrea 6: falta la consulta Abierta de postulante.demo.");
        else
        {
            if (consulta.Estado != EstadoDeConsulta.Abierta)
                errores.Add($"Ãrea 6: la consulta de demostraciÃ³n estÃ¡ en estado {consulta.Estado}.");
            if (consulta.SolicitanteId.Valor != contexto.CuentaPostulanteId)
                errores.Add("Ãrea 6: la consulta de demostraciÃ³n no pertenece a postulante.demo.");
            if (consulta.Mensajes.Count == 0)
                errores.Add("Ãrea 6: la consulta de demostraciÃ³n no tiene mensajes.");
        }

        foreach (var numero in new[] { 40, 43, 46, 49 })
            if (!consultas.Any(c => c.Id == Identificadores.Id(numero) &&
                c.SolicitanteId.Valor == contexto.CuentaPostulanteId && c.Mensajes.Count > 0))
                errores.Add($"Área 6: falta consulta QA {numero} o su titular no coincide.");
        if (!await dbRep.Donantes.AsNoTracking().AnyAsync(d => d.DonanteId == m.Reporteria.Donante.DonanteId, ct))
            errores.Add("Ãrea 6: falta el donante proyectado.");
        if (!await dbRep.Aportes.AsNoTracking().AnyAsync(a => a.AporteId == m.Reporteria.Aporte.AporteId &&
                                                              a.ProgramaId == contexto.ProgramaId, ct))
            errores.Add("Ãrea 6: falta el aporte proyectado del programa principal.");
        if (!await dbRep.Presupuestos.AsNoTracking().AnyAsync(p => p.ProgramaId == contexto.ProgramaId, ct))
            errores.Add("Ãrea 6: falta el presupuesto proyectado del programa principal.");
        foreach (var beca in m.Reporteria.Becas)
        {
            if (!await dbRep.Becas.AsNoTracking().AnyAsync(b => b.BecaId == beca.BecaId &&
                                                                 b.ProgramaId == contexto.ProgramaId, ct))
                errores.Add($"Ãrea 6: falta la beca proyectada {beca.BecaId}.");
        }
        foreach (var becario in m.Reporteria.Becarios)
        {
            if (!await dbRep.Becarios.AsNoTracking().AnyAsync(b => b.BecarioId == becario.BecarioId, ct))
                errores.Add($"Ãrea 6: falta el becario proyectado {becario.BecarioId}.");
        }
        foreach (var desembolso in m.Reporteria.Desembolsos)
        {
            if (!await dbRep.Desembolsos.AsNoTracking().AnyAsync(d => d.DesembolsoId == desembolso.DesembolsoId, ct))
                errores.Add($"Ãrea 6: falta el desembolso proyectado {desembolso.DesembolsoId}.");
        }
        foreach (var postulacion in m.Reporteria.Postulaciones)
        {
            if (!await dbRep.Set<PostulacionProyectada>().AsNoTracking().AnyAsync(p => p.PostulacionId == postulacion.PostulacionId, ct))
                errores.Add($"Ãrea 6: falta la postulaciÃ³n proyectada {postulacion.PostulacionId}.");
        }
        foreach (var riesgo in m.Reporteria.Riesgos)
        {
            if (!await dbRep.Set<RiesgoDeBecaProyectado>().AsNoTracking().AnyAsync(r => r.BecaId == riesgo.BecaId, ct))
                errores.Add($"Ãrea 6: falta el riesgo proyectado de la beca {riesgo.BecaId}.");
        }
        var consentimiento = await dbRep.Consentimientos.AsNoTracking()
            .SingleOrDefaultAsync(c => c.BecaId == m.Reporteria.Consentimiento.BecaId, ct);
        if (consentimiento is null)
            errores.Add("Ãrea 6: falta el consentimiento de presentaciÃ³n de becario.demo.");
        else if (consentimiento.Estado != Ascenso.Reporteria.Domain.Consentimientos.EstadoDeConsentimiento.Otorgado ||
                 consentimiento.BecarioId != m.Reporteria.Consentimiento.BecarioId)
            errores.Add("Ãrea 6: el consentimiento de presentaciÃ³n no corresponde al otorgamiento de becario.demo.");

        var registros = await dbRep.RegistrosDeBitacora.AsNoTracking()
            .OrderBy(r => r.Secuencia)
            .ToListAsync(ct);
        var verificador = new VerificadorDeIntegridad();
        if (!verificador.Verificar(registros) || verificador.Falla is not null)
            errores.Add(verificador.Falla is { } falla
                ? $"Ãrea 6: la cadena de bitÃ¡cora estÃ¡ rota en la secuencia {falla.Secuencia}: {falla.Motivo}"
                : "Ãrea 6: no se pudo verificar la cadena de bitÃ¡cora.");
        foreach (var entrada in m.Reporteria.Bitacora)
        {
            var clave = Identificadores.Id(entrada.NumeroReservado);
            if (!registros.Any(r => r.ClaveDeIdempotencia == clave))
                errores.Add($"Ãrea 6: falta el registro de bitÃ¡cora reservado {entrada.NumeroReservado}.");
        }

        await VerificarHistorialDeMigracionesAsync(cadenas, errores, ct);

        var proyecciones =
            await dbRep.Donantes.CountAsync(ct) +
            await dbRep.Aportes.CountAsync(ct) +
            await dbRep.Presupuestos.CountAsync(ct) +
            await dbRep.Becas.CountAsync(ct) +
            await dbRep.Becarios.CountAsync(ct) +
            await dbRep.Desembolsos.CountAsync(ct) +
            await dbRep.Set<PostulacionProyectada>().CountAsync(ct) +
            await dbRep.Set<RiesgoDeBecaProyectado>().CountAsync(ct);

        return new ResumenVerificacionAreas67(
            errores,
            periodos.Count,
            periodos.SingleOrDefault(p => p.Estado == EstadoDePeriodo.Actual)?.Codigo.Valor,
            notificaciones.Count,
            notificaciones.Count(n => n.LeidaEn is null),
            consultas.Count,
            proyecciones,
            registros.Count);
    }

    private static void AsegurarPeriodo(
        CalendarioAcademico calendario,
        PeriodoCalendarioManifiesto definicion,
        EstadoDePeriodo estadoEsperado,
        DateOnly hoy,
        DateTimeOffset ahora)
    {
        var codigo = Valor(CodigoDePeriodo.Crear(definicion.Codigo), "cÃ³digo de periodo acadÃ©mico");
        if (calendario.Buscar(codigo) is { } existente)
        {
            if (existente.Estado == estadoEsperado) return;
            throw new InvalidOperationException(
                $"El periodo {codigo.Valor} ya existe en estado {existente.Estado} y se esperaba {estadoEsperado}.");
        }

        var rango = Valor(RangoDeFechas.Crear(
            hoy.AddDays(definicion.InicioDias),
            hoy.AddDays(definicion.FinDias)), "rango del periodo acadÃ©mico");
        var periodo = Valor(calendario.CrearPeriodo(codigo, rango, hoy, ahora), "crear periodo acadÃ©mico");
        if (periodo.Estado != estadoEsperado)
            throw new InvalidOperationException(
                $"El periodo {codigo.Valor} quedÃ³ en estado {periodo.Estado} y se esperaba {estadoEsperado}; revise las fechas del manifiesto.");
        ReflexionDeEntidades.Fijar(periodo, "Id", new PeriodoId(Identificadores.Id(definicion.NumeroReservado)));
    }

    private static async Task AsegurarMigracionesAplicadasAsync(CadenasDeConexion cadenas, CancellationToken ct)
    {
        await using (var db = new AdminDb(ContextoAreas67.OpcionesAdministracion(cadenas.Identidad)))
            await AsegurarSinPendientesAsync(db, "ascenso_identidad", ct);
        await using (var db = new ComDb(ContextoAreas67.OpcionesComunicaciones(cadenas.Comunicaciones)))
            await AsegurarSinPendientesAsync(db, "ascenso_comunicaciones", ct);
        await using (var db = new RepDb(ContextoAreas67.OpcionesReporteria(cadenas.Reporteria)))
            await AsegurarSinPendientesAsync(db, "ascenso_reporteria", ct);
    }

    private static async Task AsegurarSinPendientesAsync(DbContext db, string nombreBase, CancellationToken ct)
    {
        var pendientes = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        if (pendientes.Count > 0)
            throw new InvalidOperationException(
                $"Aplique las migraciones pendientes de {nombreBase} antes de ejecutar la herramienta de demostraciÃ³n.");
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

        var admin = await TablasAsync(cadenas.Identidad, "administracion");
        if (!admin.Contains("__historial_migraciones"))
            errores.Add("Ãrea 7: falta __historial_migraciones en administracion.");
        if (admin.Contains("__ef_migrations_history"))
            errores.Add("Ãrea 7: no debe existir __ef_migrations_history en administracion.");

        var com = await TablasAsync(cadenas.Comunicaciones, "comunicaciones");
        if (!com.Contains("__historial_migraciones"))
            errores.Add("Ãrea 6: falta __historial_migraciones en comunicaciones.");
        if (com.Contains("__ef_migrations_history"))
            errores.Add("Ãrea 6: no debe existir __ef_migrations_history en comunicaciones.");

        var rep = await TablasAsync(cadenas.Reporteria, "reporteria");
        if (!rep.Contains("__historial_migraciones"))
            errores.Add("Ãrea 6: falta __historial_migraciones en reporteria.");
        if (rep.Contains("__ef_migrations_history"))
            errores.Add("Ãrea 6: no debe existir __ef_migrations_history en reporteria.");
    }

    private static T Valor<T>(Ascenso.Administracion.Domain.Comun.Result<T> resultado, string accion) =>
        resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException($"{accion}: {resultado.Error.Codigo} - {resultado.Error.Descripcion}");
}

