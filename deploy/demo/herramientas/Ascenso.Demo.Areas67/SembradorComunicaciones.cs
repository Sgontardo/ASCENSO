using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Demo.Areas67;

internal static class SembradorComunicaciones
{
    public static async Task SembrarAsync(CadenasDeConexion cadenas, ContextoAreas67 contexto, CancellationToken ct)
    {
        await using var db = contexto.CrearContextoComunicaciones(cadenas.Comunicaciones);
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ahora = contexto.Ahora;
        var m = contexto.Manifiesto.Comunicaciones;
        var hoy = DateOnly.FromDateTime(ahora.ToOffset(TimeSpan.FromHours(-4)).DateTime);

        if (await db.PoliticasDeComunicacion.FindAsync(new object[] { contexto.ProgramaId }, ct) is null)
        {
            var politica = PoliticaDeComunicacion.PorDefecto(contexto.ProgramaId, ahora);
            Exigir(politica.CambiarAntelaciones(m.Politica.AntelacionesDias, hoy, ahora), "cambiar antelaciones del programa");
            Exigir(politica.CambiarDiasSinRespuesta(m.Politica.DiasSinRespuesta, ahora), "cambiar días sin respuesta");
            Exigir(politica.CambiarAntelacionesDelComite(m.Politica.AntelacionesDelComiteHoras, ahora),
                "cambiar antelaciones del comité");
            db.PoliticasDeComunicacion.Add(politica);
        }

        foreach (var definicion in m.Notificaciones)
        {
            var notificacionId = new NotificacionId(Identificadores.Id(definicion.NumeroReservado));
            if (await db.Notificaciones.AnyAsync(n => n.Id == notificacionId, ct)) continue;

            var cuentaId = ResolverCuenta(contexto, definicion.Destinatario);
            var destinatario = Valor(Destinatario.Crear(
                new UsuarioId(cuentaId),
                Enum.Parse<TipoDeDestinatario>(definicion.Destinatario, ignoreCase: true),
                definicion.Nombre,
                definicion.Correo,
                definicion.Telefono), "destinatario de notificación");
            var fechaLimite = definicion.FechaLimiteDias is { } dias
                ? ahora.AddDays(definicion.Dias + dias)
                : (DateTimeOffset?)null;
            var accion = Valor(AccionEsperada.Crear(definicion.Accion, fechaLimite), "acción esperada");
            var contenido = Valor(ContenidoDeNotificacion.Crear(definicion.QueOcurrio, accion, definicion.Enlace),
                "contenido de notificación");
            var evento = new ReferenciaDeEvento(
                Identificadores.Id(definicion.EventoNumero),
                definicion.EventoNombre,
                ahora.AddDays(definicion.Dias).AddMinutes(-5));
            var canales = definicion.Sms ? new[] { Canal.Sms } : Array.Empty<Canal>();
            var creadaEn = ahora.AddDays(definicion.Dias);
            var notificacion = Valor(Notificacion.Crear(
                definicion.Tipo, evento, destinatario, contenido, canales, contexto.ProgramaId, creadaEn),
                "crear notificación");
            ReflexionDeEntidades.Fijar(notificacion, "Id", notificacionId);
            if (definicion.Leida)
                Exigir(notificacion.MarcarLeida(new UsuarioId(cuentaId), creadaEn.AddHours(2)), "marcar notificación leída");
            db.Notificaciones.Add(notificacion);
        }

        var definicionConsulta = m.Consulta;
        var consultaId = Identificadores.Id(definicionConsulta.NumeroReservado);
        var expedienteId = ReferenciasAreas.Areas123(definicionConsulta.ExpedienteNumero);
        var personaId = ReferenciasAreas.Areas123(definicionConsulta.PersonaNumero);
        if (!await db.Consultas.AnyAsync(c => c.Id == consultaId, ct))
        {
            var solicitante = new Solicitante(
                new UsuarioId(contexto.CuentaPostulanteId),
                TipoDeSolicitante.Postulante,
                personaId,
                null);
            var expediente = new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, expedienteId, contexto.ProgramaId);
            var consulta = Valor(Consulta.Abrir(
                solicitante, expediente, definicionConsulta.Asunto, definicionConsulta.Mensaje,
                null, null, ahora.AddDays(definicionConsulta.Dias)), "abrir consulta de demostración");
            ReflexionDeEntidades.Fijar(consulta, "Id", consultaId);
            ReflexionDeEntidades.Fijar(consulta.Mensajes[0], "Id", Identificadores.Id(definicionConsulta.MensajeNumero));
            db.Consultas.Add(consulta);
        }

        await AsegurarConsultasQa(db, contexto, personaId, expedienteId, contexto.ProgramaId, null, false, ct);

        if (!await db.Set<ExpedienteConocido>().AnyAsync(
                e => e.Tipo == TipoDeExpediente.Postulacion && e.Id == expedienteId, ct))
        {
            db.Set<ExpedienteConocido>().Add(new ExpedienteConocido
            {
                Tipo = TipoDeExpediente.Postulacion,
                Id = expedienteId,
                ProgramaId = contexto.ProgramaId,
                PostulanteId = personaId,
                CuentaId = contexto.CuentaPostulanteId
            });
        }

        var becarioDemoId = contexto.Manifiesto.Reporteria.Consentimiento.BecarioId;
        if (!await db.Set<CuentaDeBecario>().AnyAsync(c => c.BecarioId == becarioDemoId, ct))
        {
            db.Set<CuentaDeBecario>().Add(new CuentaDeBecario
            {
                BecarioId = becarioDemoId,
                UsuarioId = contexto.CuentaBecarioId
            });
        }

        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    internal static async Task AsegurarConsultasQa(ComunicacionesDbContext db, ContextoAreas67 contexto,
        Guid personaId, Guid expedienteId, Guid programaId, int? lote, bool verificar, CancellationToken ct)
    {
        var desplazamiento = lote is { } numeroLote ? 100000 + numeroLote * 1000 : 0;
        var prefijo = lote is { } l ? $"QA L{l:D2}" : "QA";
        var solicitante = new Solicitante(new UsuarioId(contexto.CuentaPostulanteId),
            TipoDeSolicitante.Postulante, personaId, null);
        var expediente = new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, expedienteId, programaId);
        var coordinador = new UsuarioId(contexto.CoordinadorId);
        foreach (var (numero, asunto, estado) in new[]
        {
            (40, "consulta sin respuesta", "Vencida"),
            (43, "consulta respondida", "Respondida"),
            (46, "consulta cerrada", "Cerrada"),
            (49, "consulta derivada a finanzas", "Derivada")
        })
        {
            Guid Reserva(int sufijo) => Identificadores.Id(desplazamiento + numero + sufijo);
            var id = Reserva(0);
            var existente = await db.Consultas.AsNoTracking().Include(c => c.Mensajes)
                .SingleOrDefaultAsync(c => c.Id == id, ct);
            if (existente != null)
            {
                if (existente.Expediente != expediente || existente.Solicitante != solicitante || existente.Mensajes.Count == 0)
                    throw new InvalidOperationException($"{prefijo}: la consulta {numero} no corresponde al expediente o titular reservado.");
                continue;
            }
            if (verificar) throw new InvalidOperationException($"{prefijo}: falta la consulta {numero}.");

            var abierta = contexto.Ahora.AddDays(estado == "Vencida" ? -14 : -1);
            var caso = Valor(Consulta.Abrir(solicitante, expediente, $"{prefijo}: {asunto}",
                "Mensaje ficticio para certificación manual.", null, null, abierta), "abrir consulta QA");
            ReflexionDeEntidades.Fijar(caso, "Id", id);
            ReflexionDeEntidades.Fijar(caso.Mensajes[0], "Id", Reserva(1));
            if (estado is "Respondida" or "Cerrada")
            {
                var respuesta = Valor(caso.Responder(coordinador, "Coordinador",
                    "Respuesta ficticia del equipo de prueba.", null, null, abierta.AddHours(1)), "responder consulta QA");
                ReflexionDeEntidades.Fijar(respuesta, "Id", Reserva(2));
            }
            if (estado == "Cerrada")
                Exigir(caso.Cerrar(solicitante.CuentaId, true, abierta.AddHours(2)), "cerrar consulta QA");
            if (estado == "Derivada")
                Exigir(caso.Derivar(Consulta.RolAdministradorFinanciero, coordinador, abierta.AddHours(1)), "derivar consulta QA");
            db.Consultas.Add(caso);
        }
    }

    private static Guid ResolverCuenta(ContextoAreas67 contexto, string destinatario) =>
        destinatario.Trim().ToLowerInvariant() switch
        {
            "postulante" => contexto.CuentaPostulanteId,
            "becario" => contexto.CuentaBecarioId,
            "coordinador" => contexto.CoordinadorId,
            "finanzas" => contexto.FinanzasId,
            _ => throw new InvalidOperationException($"Destinatario de notificación desconocido: {destinatario}.")
        };

    private static T Valor<T>(Ascenso.Comunicaciones.Domain.Comun.Result<T> resultado, string accion) =>
        resultado.EsExito
            ? resultado.Valor
            : throw new InvalidOperationException($"{accion}: {resultado.Error.Codigo} - {resultado.Error.Descripcion}");

    private static void Exigir(Ascenso.Comunicaciones.Domain.Comun.Result resultado, string accion)
    {
        if (resultado.EsFallo)
            throw new InvalidOperationException($"{accion}: {resultado.Error.Codigo} - {resultado.Error.Descripcion}");
    }
}
