using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;

public sealed record SolicitudDeEmision(Guid ProgramaId, Guid PostulacionId, Guid PeriodoAcademicoId,
    decimal Monto, string CartaReferencia, DatosDePublicacion? Publicacion = null);

public sealed record DatosDePublicacion(Guid CicloId, Guid PostulanteId, Guid UniversidadId, Guid CarreraId,
    int DuracionEnPeriodos, bool ExigeCompromiso, DateTimeOffset FechaLimiteDeRespuesta, string Origen, Guid ActorId = default,
    DatosDeCartaDeEnsayo? Carta = null, Guid? OfertaExpiradaId = null, string TipoDeCobertura = "MontoFijo",
    decimal? CostoDeReferencia = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RolEmisor = null);

public sealed record DatosDeCartaDeEnsayo(string NombreDelPostulante, string Identificacion, string Programa,
    string Universidad, string Carrera, string Cobertura, IReadOnlyList<string> Condiciones);

public sealed record ResultadoDeEmision(Guid OfertaId, Guid? ReservaId, string Estado);
public sealed record SolicitudDeReservaDeRenovacion(Guid BecaId, Guid PeriodoAcademicoId, decimal Monto);

public sealed partial class EmisionDeEnsayo(GestionDeBecasDbContext db, IHttpClientFactory clientes, IConfiguration configuracion, IReloj reloj,
    IHostEnvironment ambiente, ILogger<EmisionDeEnsayo> logger, IBecaRepository becas,
    IConsultaDePeriodos calendario, OpcionesDeGestionDeBecas opciones, UnidadDeTrabajo unidad)
{
    internal const string ClienteHttp = "PresupuestoDeEnsayo";
    internal const string TrabajoDeRecuperacion = "gestion-becas-recuperar-emisiones-de-ensayo";
    internal const string TrabajoDeVencimiento = "gestion-becas-vencer-ofertas";
    internal const string EventoDeEmision = "OfertaEmitida";
    internal const string OrigenBandeja = "Ascenso.GestionDeBecas.Otorgamiento";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool Habilitado(IConfiguration configuracion, IHostEnvironment ambiente)
        => ambiente.IsDevelopment()
            && !EscritorHabilitado(configuracion)
            && bool.TryParse(configuracion["Otorgamiento:EnsayoHabilitado"], out var habilitado)
            && habilitado;

    public static bool EscritorHabilitado(IConfiguration configuracion) =>
        bool.TryParse(configuracion["Otorgamiento:EscritorHabilitado"], out var habilitado) && habilitado;

    public async Task VencerOfertasAsync(CancellationToken ct)
    {
        if (!EscritorHabilitado(configuracion)
            || !Guid.TryParse(configuracion["GESTION_BECAS_OTORGAMIENTO_ACTOR_ID"], out var actorId) || actorId == Guid.Empty)
            return;

        var vencidas = await db.Database.SqlQuery<Guid>($"""
            SELECT o.id AS "Value" FROM ofertas_de_beca o
            LEFT JOIN respuestas_de_ofertas_ensayo r ON r.oferta_id = o.id
            WHERE o.estado = 'Emitida' AND o.fecha_limite_de_respuesta < {reloj.Ahora}
                AND (r.oferta_id IS NULL OR r.estado_objetivo = 'Expirada')
            ORDER BY o.fecha_limite_de_respuesta, o.id
            LIMIT 25
            """).ToListAsync(ct);
        foreach (var ofertaId in vencidas)
        {
            try
            {
                await ResponderAsync(ofertaId, actorId, null, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Sigue pendiente el vencimiento de la oferta {OfertaId}", ofertaId);
            }
        }
    }

    public async Task<Guid?> ReservarRenovacionAsync(Guid renovacionId, SolicitudDeReservaDeRenovacion solicitud, CancellationToken ct)
    {
        var beca = await db.Becas.AsNoTracking().SingleOrDefaultAsync(b => b.Id == solicitud.BecaId, ct);
        if (beca is null || beca.Estado is not ("Activa" or "Renovada") ||
            beca.PeriodoAcademicoId == solicitud.PeriodoAcademicoId)
            return null;

        using var respuesta = await EnviarAsync(beca.ProgramaId, "", new
        {
            origen = "Renovacion", origenId = renovacionId, solicitud.PeriodoAcademicoId, solicitud.Monto,
            becaDeRenovacionId = solicitud.BecaId, operacionId = renovacionId
        }, ct);
        if (respuesta.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.Conflict)
            return null;

        respuesta.EnsureSuccessStatusCode();
        var reserva = await respuesta.Content.ReadFromJsonAsync<Reserva>(ct);
        return reserva is { ReservaId: var id } && id != Guid.Empty
            ? id : throw new HttpRequestException("Programas no devolvió un identificador de reserva de renovación.");
    }

    public Task<Guid?> ReservarAsync(Guid becaId, Guid renovacionId, Guid periodoId, decimal monto, CancellationToken ct) =>
        ReservarRenovacionAsync(renovacionId, new SolicitudDeReservaDeRenovacion(becaId, periodoId, monto), ct);

    public async Task RecuperarPendientesAsync(CancellationToken ct)
    {
        var ensayo = Habilitado(configuracion, ambiente);
        var escritor = EscritorHabilitado(configuracion);
        if (!ensayo && !escritor)
            return;

        var pendientes = await db.Database.SqlQuery<Intento>($"""
            SELECT * FROM intentos_de_emision
            WHERE estado IN ('Pendiente', 'PorCompensar', 'Compensando', 'Revirtiendo')
            ORDER BY oferta_id
            """).ToListAsync(ct);
        foreach (var pendiente in pendientes)
        {
            // Un ensayo no debe confirmar operaciones públicas pendientes, ni el escritor tomar datos de prueba.
            if ((pendiente.Solicitud.Publicacion?.RolEmisor is not null) != escritor) continue;
            try
            {
                if (pendiente.Estado is "Compensando" or "Revirtiendo")
                    await FinalizarLiberacionAsync(pendiente.OfertaId, ct);
                else
                    await EjecutarAsync(pendiente.OfertaId, pendiente.Solicitud, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Sigue pendiente la recuperación de la oferta {OfertaId}", pendiente.OfertaId);
            }
        }
        var respuestas = await db.Database.SqlQuery<Guid>($"""
            SELECT r.oferta_id AS "Value" FROM respuestas_de_ofertas_ensayo r
            JOIN ofertas_de_beca o ON o.id = r.oferta_id WHERE o.estado = 'Emitida'
                AND ({ensayo} OR r.datos_aceptacion IS NOT NULL OR r.estado_objetivo IN ('Expirada', 'Rechazada'))
            ORDER BY r.decidida_en
            """).ToListAsync(ct);
        foreach (var ofertaId in respuestas)
        {
            try
            {
                await ConfirmarRespuestaAsync(ofertaId, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Sigue pendiente la respuesta de ensayo de la oferta {OfertaId}", ofertaId);
            }
        }
    }

    public async Task<ResultadoDeEmision?> EjecutarAsync(Guid ofertaId, SolicitudDeEmision solicitud, CancellationToken ct)
    {
        if (solicitud.Publicacion is { OfertaExpiradaId: Guid anterior } datos &&
            !await ValidarReemplazoAsync(ofertaId, solicitud, datos, anterior, ct))
            return null;

        var publicacion = solicitud.Publicacion is null ? null : JsonSerializer.Serialize(solicitud.Publicacion, Json);
        // Confirma la identidad de la operación antes de que Programas pueda reservar.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO intentos_de_emision (oferta_id, programa_id, postulacion_id, periodo_academico_id, monto,
                carta_referencia, operacion_reserva_id, operacion_liberacion_id, estado, datos_publicacion)
            VALUES ({ofertaId}, {solicitud.ProgramaId}, {solicitud.PostulacionId}, {solicitud.PeriodoAcademicoId},
                {solicitud.Monto}, {solicitud.CartaReferencia}, {Guid.NewGuid()}, {Guid.NewGuid()}, 'Pendiente', {publicacion})
            ON CONFLICT (oferta_id) DO NOTHING
            """, ct);

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var intento = await BloquearAsync(ofertaId, ct);
            if (intento.Solicitud with { Publicacion = null } != solicitud with { Publicacion = null }
                || intento.DatosPublicacion != publicacion) return null;

            if (intento.Estado == "Pendiente")
            {
                var reservaId = await ReservarAsync(ofertaId, intento, ct);
                var estado = reservaId is null ? "SinReserva" : "PorCompensar";
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE intentos_de_emision SET reserva_id = {reservaId}, estado = {estado}
                    WHERE oferta_id = {ofertaId}
                    """, ct);
            }

            await tx.CommitAsync(ct);
        }

        var resultado = await ConfirmarORegistrarCompensacionAsync(ofertaId, ct);
        return resultado.Estado == "Compensando"
            ? await FinalizarLiberacionAsync(ofertaId, ct) ?? resultado
            : resultado;
    }

    public async Task<ResultadoDeEmision?> RevertirAsync(Guid ofertaId, CancellationToken ct)
    {
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            var intento = await ObtenerConBloqueoAsync(ofertaId, ct);
            if (intento is null) return null;
            var publica = intento.Solicitud.Publicacion?.RolEmisor is not null;
            if (publica && !EscritorHabilitado(configuracion)) return null;
            if (intento.Estado == "Emitida")
            {
                var oferta = await BloquearOfertaAsync(ofertaId, ct);
                if (oferta is not null)
                {
                    var respuesta = await ObtenerRespuestaAsync(ofertaId, ct);
                    if (oferta.Estado != "Emitida" || respuesta is not null)
                        return new(ofertaId, intento.ReservaId, oferta.Estado);
                    var entregas = await db.Database.SqlQuery<int>($"""
                        SELECT intentos AS "Value" FROM outbox_mensajes WHERE id = {ofertaId} FOR UPDATE
                        """).ToListAsync(ct);
                    // Una emisión pública entregada también actualiza Postulaciones. Requiere conciliación antes de revertir.
                    if (entregas.SingleOrDefault() > 0 && (publica || intento.Solicitud.Publicacion?.OfertaExpiradaId is null))
                        return new(ofertaId, intento.ReservaId, oferta.Estado);
                    await db.OutboxMensajes.Where(m => m.Id == ofertaId && m.Tipo == EventoDeEmision && m.ProcesadoEn == null)
                        .ExecuteDeleteAsync(ct);
                    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM ofertas_de_beca WHERE id = {ofertaId}", ct);
                }
                await CambiarEstadoAsync(ofertaId, "Revirtiendo", ct);
            }
            await tx.CommitAsync(ct);
        }
        return await FinalizarLiberacionAsync(ofertaId, ct);
    }

    private async Task<ResultadoDeEmision?> FinalizarLiberacionAsync(Guid ofertaId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var intento = await ObtenerConBloqueoAsync(ofertaId, ct);
        if (intento is null) return null;
        if (intento.Estado is not ("Revirtiendo" or "Compensando")) return new(ofertaId, intento.ReservaId, intento.Estado);

        await LiberarAsync(ofertaId, intento, ct);
        if (intento.Solicitud.Publicacion?.Carta is not null)
        {
            using var respuesta = await EnviarRutaAsync(HttpMethod.Delete, RutaCarta(intento), null, ct);
            respuesta.EnsureSuccessStatusCode();
        }
        await CambiarEstadoAsync(ofertaId, "Compensada", ct);
        await db.OutboxMensajes.Where(m => m.Id == ofertaId && m.Tipo == EventoDeEmision && m.ProcesadoEn == null)
            .ExecuteDeleteAsync(ct);
        if (intento.Estado == "Revirtiendo" && intento.Solicitud.Publicacion is { OfertaExpiradaId: not null, RolEmisor: null } datos)
        {
            db.OutboxMensajes.Add(new OutboxMensajeFila
            {
                Id = intento.OperacionLiberacionId, Tipo = "OfertaRevertida", Origen = OrigenRespuestasDeEnsayo,
                Correlacion = datos.CicloId.ToString(), OcurridoEn = reloj.Ahora, CreadoEn = reloj.Ahora,
                Contenido = JsonSerializer.Serialize(new { ofertaId, datos.CicloId, intento.PostulacionId, intento.ProgramaId }, Json)
            });
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return new(ofertaId, intento.ReservaId, "Compensada");
    }

    private async Task<ResultadoDeEmision> ConfirmarORegistrarCompensacionAsync(Guid ofertaId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var intento = await BloquearAsync(ofertaId, ct);
        if (intento.Estado != "PorCompensar")
            return new(ofertaId, intento.ReservaId, intento.Estado);

        const string punto = "confirmar_emision";
        await tx.CreateSavepointAsync(punto, ct);
        var estado = "Emitida";
        try
        {
            await CambiarEstadoAsync(ofertaId, estado, ct);
            await RegistrarPublicacionAsync(intento, ct);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation
            && ex.ConstraintName is "ux_intentos_emision_postulacion" or "reemplazos_de_ofertas_ensayo_pkey"
                or "ux_ofertas_gestion_postulacion_vigente")
        {
            // La decisión se confirma antes de liberar. Una reversión de la oferta ganadora no puede resucitar la perdedora.
            await tx.RollbackToSavepointAsync(punto, ct);
            estado = "Compensando";
            await CambiarEstadoAsync(ofertaId, estado, ct);
        }

        await tx.CommitAsync(ct);
        return new(ofertaId, intento.ReservaId, estado);
    }

    private async Task RegistrarPublicacionAsync(Intento intento, CancellationToken ct)
    {
        if (intento.Solicitud.Publicacion is not { } datos) return;
        var referencia = intento.CartaReferencia;
        long tamano = 0;
        if (datos.Carta is { } carta)
        {
            using var respuesta = await EnviarRutaAsync(HttpMethod.Put, RutaCarta(intento), new
            {
                carta.NombreDelPostulante, carta.Identificacion, carta.Programa, carta.Universidad, carta.Carrera,
                carta.Cobertura, carta.Condiciones, montoPorPeriodo = intento.Monto, datos.DuracionEnPeriodos,
                datos.ExigeCompromiso, datos.FechaLimiteDeRespuesta
            }, ct);
            respuesta.EnsureSuccessStatusCode();
            var guardada = await respuesta.Content.ReadFromJsonAsync<CartaGuardada>(ct);
            referencia = guardada?.Ruta
                ?? throw new HttpRequestException("Programas no devolvió la ruta de la carta.");
            tamano = guardada!.Tamano;
            if (datos.RolEmisor is not null && (referencia != intento.CartaReferencia || tamano <= 0))
                throw new HttpRequestException("La carta devuelta no corresponde a la oferta de Gestión.");
        }
        var ahora = reloj.Ahora;
        var condiciones = datos.Carta?.Condiciones.ToArray() ?? [];
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ofertas_de_beca (id, programa_id, ciclo_id, postulacion_id, postulante_id, universidad_id,
                carrera_id, periodo_academico_id, origen, tipo_de_cobertura, costo_de_referencia_aplicado, monto_por_periodo, duracion_en_periodos,
                exige_compromiso, fecha_limite_de_respuesta, carta_ruta, carta_tipo, carta_tamano, reserva_id, estado,
                emitida_en, version, condiciones)
            VALUES ({intento.OfertaId}, {intento.ProgramaId}, {datos.CicloId}, {intento.PostulacionId},
                {datos.PostulanteId}, {datos.UniversidadId}, {datos.CarreraId}, {intento.PeriodoAcademicoId},
                {datos.Origen}, {datos.TipoDeCobertura}, {datos.CostoDeReferencia}, {intento.Monto}, {datos.DuracionEnPeriodos}, {datos.ExigeCompromiso},
                {datos.FechaLimiteDeRespuesta}, {referencia}, 'application/pdf', {tamano}, {intento.ReservaId},
                'Emitida', {ahora}, 1, {condiciones})
            """, ct);
        if (datos.OfertaExpiradaId is Guid anterior)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO reemplazos_de_ofertas_ensayo (oferta_expirada_id, oferta_id)
                VALUES ({anterior}, {intento.OfertaId})
                """, ct);
        var contenido = JsonSerializer.Serialize(new
        {
            intento.OfertaId, intento.ProgramaId, datos.CicloId, intento.PostulacionId, datos.PostulanteId,
            datos.UniversidadId, datos.CarreraId, intento.PeriodoAcademicoId, montoPorPeriodo = intento.Monto,
            datos.DuracionEnPeriodos, datos.ExigeCompromiso, datos.FechaLimiteDeRespuesta,
            carta = referencia, datos.Origen
        }, Json);
        db.Bitacora.Add(new BitacoraFila
        {
            Id = Guid.NewGuid(), EventoId = intento.OfertaId, AgregadoId = intento.OfertaId,
            TipoDeEvento = EventoDeEmision, ActorId = datos.ActorId, ActorRol = datos.RolEmisor ?? "Integracion",
            Justificacion = datos.RolEmisor is null ? "Emisión desde la ruta de ensayo." : "Emisión desde la bandeja de seleccionados.",
            OcurridoEn = ahora, RegistradoEn = ahora, Datos = contenido
        });
        db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = intento.OfertaId, Tipo = EventoDeEmision,
            Origen = datos.RolEmisor is not null ? OrigenBandeja
                : datos.OfertaExpiradaId.HasValue ? OrigenRespuestasDeEnsayo : TraductorDeEventosDeOutbox.OrigenDelServicio,
            OcurridoEn = ahora, CreadoEn = ahora, Correlacion = datos.CicloId.ToString(), Contenido = contenido
        });
        await db.SaveChangesAsync(ct);
    }

    private Task<int> CambiarEstadoAsync(Guid ofertaId, string estado, CancellationToken ct)
        => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE intentos_de_emision SET estado = {estado} WHERE oferta_id = {ofertaId}", ct);

    private async Task<Intento> BloquearAsync(Guid ofertaId, CancellationToken ct)
        => await ObtenerConBloqueoAsync(ofertaId, ct)
            ?? throw new InvalidOperationException("Falta el intento de emisión.");

    private async Task<Intento?> ObtenerConBloqueoAsync(Guid ofertaId, CancellationToken ct)
    {
        // Materializar antes de Single evita que EF componga una subconsulta para el FOR UPDATE.
        var filas = await db.Database.SqlQuery<Intento>($"""
            SELECT * FROM intentos_de_emision WHERE oferta_id = {ofertaId} FOR UPDATE
            """).ToListAsync(ct);
        return filas.SingleOrDefault();
    }

    private async Task<Guid?> ReservarAsync(Guid ofertaId, Intento intento, CancellationToken ct)
    {
        using var respuesta = await EnviarAsync(intento.ProgramaId, "", new
        {
            origen = "Oferta", origenId = ofertaId, intento.PeriodoAcademicoId, intento.Monto,
            operacionId = intento.OperacionReservaId
        }, ct);
        if (respuesta.StatusCode == HttpStatusCode.UnprocessableEntity) return null;
        respuesta.EnsureSuccessStatusCode();
        var reserva = await respuesta.Content.ReadFromJsonAsync<Reserva>(ct);
        return reserva is { ReservaId: var id } && id != Guid.Empty
            ? id : throw new HttpRequestException("Programas no devolvió un identificador de reserva.");
    }

    private async Task LiberarAsync(Guid ofertaId, Intento intento, CancellationToken ct)
    {
        using var respuesta = await EnviarAsync(intento.ProgramaId, $"/{ofertaId}/liberacion",
            new { operacionId = intento.OperacionLiberacionId, repetirMontoConfirmado = true }, ct);
        respuesta.EnsureSuccessStatusCode();
    }

    private Task<HttpResponseMessage> EnviarAsync(Guid programaId, string ruta, object datos, CancellationToken ct)
        => EnviarRutaAsync(HttpMethod.Post, $"/api/programas/{programaId}/reservas{ruta}", datos, ct);

    internal static string ReferenciaDeGestion(Guid programaId, Guid ofertaId) => $"cartas/gestion/{programaId}/{ofertaId}.pdf";

    private static string RutaDeGestion(Guid programaId, Guid ofertaId) =>
        $"/internos/otorgamiento/programas/{programaId}/cartas/{ofertaId}/gestion";

    private static string RutaCarta(Intento intento) => intento.Solicitud.Publicacion?.RolEmisor is not null
        ? RutaDeGestion(intento.ProgramaId, intento.OfertaId)
        : $"/internos/ensayo/programas/{intento.ProgramaId}/cartas/{intento.OfertaId}";

    public async Task<byte[]?> LeerCartaAsync(OfertaDelTitular oferta, CancellationToken ct)
    {
        var ensayo = oferta.Carta == $"cartas/ensayo/{oferta.ProgramaId}/{oferta.OfertaId}.pdf";
        var gestion = oferta.Carta == ReferenciaDeGestion(oferta.ProgramaId, oferta.OfertaId);
        if (!gestion && !ensayo && oferta.Carta != $"cartas/{oferta.ProgramaId}/{oferta.OfertaId}.pdf")
            return null;

        var ruta = gestion ? RutaDeGestion(oferta.ProgramaId, oferta.OfertaId)
            : $"/internos/otorgamiento/programas/{oferta.ProgramaId}/cartas/{oferta.OfertaId}?ensayo={ensayo}";
        using var respuesta = await EnviarRutaAsync(HttpMethod.Get, ruta, null, ct);
        if (respuesta.StatusCode == HttpStatusCode.NotFound) return null;
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadAsByteArrayAsync(ct);
    }

    internal async Task<HttpResponseMessage> EnviarRutaAsync(HttpMethod metodo, string ruta, object? datos, CancellationToken ct)
    {
        using var cliente = clientes.CreateClient(ClienteHttp);
        var programas = ResolverUrl("GESTION_BECAS_PRESUPUESTO_URL");
        var keycloak = ResolverUrl("KEYCLOAK_URL");
        var realm = Uri.EscapeDataString(configuracion["KEYCLOAK_REALM"] ?? "ascenso");
        var id = configuracion["GESTION_BECAS_PRESUPUESTO_CLIENT_ID"];
        var secreto = configuracion["GESTION_BECAS_PRESUPUESTO_CLIENT_SECRET"];
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secreto))
            throw new HttpRequestException("Faltan las credenciales de presupuesto de Gestión de la Beca.");

        using var credenciales = new FormUrlEncodedContent(new Dictionary<string, string>
            { ["client_id"] = id, ["client_secret"] = secreto, ["grant_type"] = "client_credentials" });
        using var autenticada = await cliente.PostAsync($"{keycloak}/realms/{realm}/protocol/openid-connect/token", credenciales, ct);
        autenticada.EnsureSuccessStatusCode();
        var token = await autenticada.Content.ReadFromJsonAsync<Token>(ct);
        if (string.IsNullOrWhiteSpace(token?.Valor)) throw new HttpRequestException("Keycloak no devolvió un token.");

        using var peticion = new HttpRequestMessage(metodo, $"{programas}{ruta}")
        {
            Content = datos is null ? null : JsonContent.Create(datos)
        };
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Valor);
        return await cliente.SendAsync(peticion, ct);
    }

    private string ResolverUrl(string clave) =>
        Uri.TryCreate(configuracion[clave], UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0
            ? uri.AbsoluteUri.TrimEnd('/') : throw new HttpRequestException($"Falta una URL válida en {clave}.");

    private sealed record Reserva(Guid ReservaId);
    private sealed record CartaGuardada(string Ruta, long Tamano);
    private sealed record Token([property: JsonPropertyName("access_token")] string Valor);
    private sealed record Intento(Guid OfertaId, Guid ProgramaId, Guid PostulacionId, Guid PeriodoAcademicoId, decimal Monto,
        string CartaReferencia, Guid OperacionReservaId, Guid OperacionLiberacionId, Guid? ReservaId, string Estado, string? DatosPublicacion)
    {
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public SolicitudDeEmision Solicitud => new(ProgramaId, PostulacionId, PeriodoAcademicoId, Monto, CartaReferencia,
            DatosPublicacion is null ? null : JsonSerializer.Deserialize<DatosDePublicacion>(DatosPublicacion, Json));
    }
}
