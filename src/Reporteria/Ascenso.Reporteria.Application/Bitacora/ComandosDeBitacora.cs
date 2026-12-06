using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Comun;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.Reporteria.Application.Bitacora;

/// <summary>Constantes de la bitácora de este servicio.</summary>
public static class Auditoria
{
    public const string Origen = "Ascenso.Reporteria";
    public const string ProcesoDeVerificacion = "VerificacionDiariaDeIntegridadDeBitacora";
    public const string EntidadBitacora = "RegistroDeBitacora";
}

/// <summary>
/// Agrega a la cadena un registro publicado por otro servicio (HU-70, consolidación). Idempotente por el id del
/// registro de origen. Devuelve false si ya estaba.
/// </summary>
public sealed record ConsolidarRegistroDeBitacora(RegistroRecibido Registro) : IRequest<Result<bool>>, IComando;

internal sealed class ConsolidarRegistroDeBitacoraHandler : IRequestHandler<ConsolidarRegistroDeBitacora, Result<bool>>
{
    private readonly ICadenaDeBitacora _cadena;
    private readonly ICorrelacion _correlacion;
    private readonly ILogger<ConsolidarRegistroDeBitacoraHandler> _logger;

    public ConsolidarRegistroDeBitacoraHandler(ICadenaDeBitacora cadena, ICorrelacion correlacion,
        ILogger<ConsolidarRegistroDeBitacoraHandler> logger)
    {
        _cadena = cadena;
        _correlacion = correlacion;
        _logger = logger;
    }

    public async Task<Result<bool>> Handle(ConsolidarRegistroDeBitacora comando, CancellationToken ct)
    {
        var r = comando.Registro;
        if (await _cadena.ExisteAsync(r.ClaveDeIdempotencia, ct))
            return false;

        var creada = FabricaDeEntradas.Crear(r, _correlacion.Id);
        if (creada.EsFallo) return creada.Error;
        var entrada = creada.Valor;

        var validacion = RegistroDeBitacora.Validar(entrada);
        if (validacion.EsFallo && validacion.Error.Codigo.StartsWith("Validacion.", StringComparison.Ordinal))
            return validacion.Error;
        if (validacion.EsFallo)
            // La decisión ya se tomó en su servicio: se guarda igual para no perder el rastro, y se avisa.
            _logger.LogWarning("Registro {Clave} de {Origen} sin cumplir una regla de la bitácora: {Error}",
                r.ClaveDeIdempotencia, r.Origen, validacion.Error);

        await _cadena.AgregarAsync(entrada, ct);
        return true;
    }
}

/// <summary>
/// Convierte un registro recibido (o un evento de dominio de este servicio con la misma forma) en una entrada de
/// bitácora: actor, entidad y datos enmascarados.
/// </summary>
public static class FabricaDeEntradas
{
    /// <summary>Id fijo con el que la plantilla de servicios firma las acciones del sistema.</summary>
    public static readonly Guid UsuarioDelSistema = Guid.Parse("00000000-0000-0000-0000-00000000a5c0");

    public static Result<EntradaDeBitacora> Crear(RegistroRecibido r, string correlacion)
    {
        var actor = ActorDe(r);
        if (actor.EsFallo) return actor.Error;
        var entidad = EntidadAfectada.Crear(r.EntidadTipo, r.EntidadId);
        if (entidad.EsFallo) return entidad.Error;

        return new EntradaDeBitacora(r.ClaveDeIdempotencia, r.Origen, r.OcurridoEn, actor.Valor, r.Accion ?? string.Empty,
            entidad.Valor, r.ProgramaId, r.PersonaAfectadaId, r.EstadoAnterior, r.EstadoNuevo, r.Justificacion,
            PoliticaDeEnmascaramiento.Enmascarar(r.Datos), correlacion);
    }

    private static Result<Actor> ActorDe(RegistroRecibido r)
    {
        var esSistema = string.Equals(r.ActorTipo, nameof(TipoDeActor.Sistema), StringComparison.OrdinalIgnoreCase)
                        || string.Equals(r.ActorRol, Actor.RolDelSistema, StringComparison.OrdinalIgnoreCase)
                        || r.ActorUsuarioId == UsuarioDelSistema;
        if (esSistema)
            return Actor.DelSistema(r.ActorNombre ?? $"{r.Origen} (proceso no informado)");
        return Actor.DeUsuario(r.ActorUsuarioId ?? Guid.Empty, r.ActorRol ?? string.Empty, r.ActorNombre);
    }
}

/// <summary>
/// Deja constancia de un intento de editar o borrar la bitácora (HU-70 FA-2, CA-70.3). El intento se rechaza siempre;
/// este comando solo lo registra con el usuario que lo hizo.
/// </summary>
public sealed record RegistrarIntentoDeAlteracion(string Metodo, string Ruta) : IRequest<Result>, IComando;

internal sealed class RegistrarIntentoDeAlteracionHandler : IRequestHandler<RegistrarIntentoDeAlteracion, Result>
{
    private readonly ICadenaDeBitacora _cadena;
    private readonly IUsuarioActual _usuario;
    private readonly ICorrelacion _correlacion;
    private readonly IReloj _reloj;

    public RegistrarIntentoDeAlteracionHandler(ICadenaDeBitacora cadena, IUsuarioActual usuario, ICorrelacion correlacion, IReloj reloj)
    {
        _cadena = cadena;
        _usuario = usuario;
        _correlacion = correlacion;
        _reloj = reloj;
    }

    public async Task<Result> Handle(RegistrarIntentoDeAlteracion comando, CancellationToken ct)
    {
        var actor = Actor.DeUsuario(_usuario.Id.Valor, _usuario.Rol);
        if (actor.EsFallo) return actor.Error;

        var objetivo = comando.Ruta.TrimEnd('/').Split('/').LastOrDefault() is { Length: > 0 } ultimo && ultimo != "bitacora"
            ? ultimo : "*";
        var datos = System.Text.Json.JsonSerializer.Serialize(new { metodo = comando.Metodo, ruta = comando.Ruta });

        await _cadena.AgregarAsync(new EntradaDeBitacora(Guid.NewGuid(), Auditoria.Origen, _reloj.Ahora, actor.Valor,
            CatalogoDeAcciones.IntentoDeAlteracion, new EntidadAfectada(Auditoria.EntidadBitacora, objetivo),
            null, null, null, null, null, PoliticaDeEnmascaramiento.Enmascarar(datos), _correlacion.Id), ct);
        return Result.Exito();
    }
}

/// <summary>Resultado de la verificación diaria.</summary>
public sealed record ResultadoDeVerificacion(long Verificados, bool Integra, long? SecuenciaAfectada, string? Motivo);

/// <summary>
/// Verificación diaria de la cadena completa (HU-70 FA-3, CA-70.5). Si un sello no coincide registra
/// <c>IntegridadDeBitacoraComprometida</c> y publica el aviso para que Comunicaciones alerte a la Dirección.
/// Mientras la falla siga, cada verificación vuelve a avisar.
/// </summary>
public sealed record VerificarIntegridadDeLaBitacora : IRequest<Result<ResultadoDeVerificacion>>, IComando
{
    public const int TamanoDelTramo = 1000;
    public const string EventoDeAlerta = "IntegridadDeBitacoraComprometida";
}

internal sealed class VerificarIntegridadDeLaBitacoraHandler
    : IRequestHandler<VerificarIntegridadDeLaBitacora, Result<ResultadoDeVerificacion>>
{
    private readonly ILecturaDeLaCadena _lectura;
    private readonly ICadenaDeBitacora _cadena;
    private readonly IAvisosDeIntegracion _avisos;
    private readonly ICorrelacion _correlacion;
    private readonly IReloj _reloj;
    private readonly ILogger<VerificarIntegridadDeLaBitacoraHandler> _logger;

    public VerificarIntegridadDeLaBitacoraHandler(ILecturaDeLaCadena lectura, ICadenaDeBitacora cadena,
        IAvisosDeIntegracion avisos, ICorrelacion correlacion, IReloj reloj, ILogger<VerificarIntegridadDeLaBitacoraHandler> logger)
    {
        _lectura = lectura;
        _cadena = cadena;
        _avisos = avisos;
        _correlacion = correlacion;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<Result<ResultadoDeVerificacion>> Handle(VerificarIntegridadDeLaBitacora comando, CancellationToken ct)
    {
        var verificador = new VerificadorDeIntegridad();
        while (true)
        {
            var tramo = await _lectura.TramoAsync(verificador.UltimaSecuencia, VerificarIntegridadDeLaBitacora.TamanoDelTramo, ct);
            if (tramo.Count == 0 || !verificador.Verificar(tramo))
                break;
        }

        if (verificador.Falla is not { } falla)
        {
            _logger.LogInformation("Bitácora íntegra: {Verificados} registros verificados", verificador.Verificados);
            return new ResultadoDeVerificacion(verificador.Verificados, true, null, null);
        }

        var ahora = _reloj.Ahora;
        var datos = System.Text.Json.JsonSerializer.Serialize(new { secuencia = falla.Secuencia, motivo = falla.Motivo });
        var registro = await _cadena.AgregarAsync(new EntradaDeBitacora(Guid.NewGuid(), Auditoria.Origen, ahora,
            Actor.DelSistema(Auditoria.ProcesoDeVerificacion).Valor, CatalogoDeAcciones.IntegridadComprometida,
            new EntidadAfectada(Auditoria.EntidadBitacora, falla.RegistroId?.ToString() ?? $"secuencia:{falla.Secuencia}"),
            null, null, null, null, null, datos, _correlacion.Id), ct);

        _avisos.Encolar(VerificarIntegridadDeLaBitacora.EventoDeAlerta, new
        {
            registroAfectadoId = falla.RegistroId,
            secuencia = falla.Secuencia,
            motivo = falla.Motivo,
            detectadaEn = ahora,
            registroDeAlertaId = registro.Id,
            destinatarios = new[] { "Direccion" }
        });
        _logger.LogCritical("Integridad de la bitácora comprometida en la secuencia {Secuencia}: {Motivo}", falla.Secuencia, falla.Motivo);
        return new ResultadoDeVerificacion(verificador.Verificados, false, falla.Secuencia, falla.Motivo);
    }
}
