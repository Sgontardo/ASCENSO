using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Domain.Usuarios;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.Administracion.Application.Cuentas;

// HU-73 (docs/ddd/area-7/06-agregado-usuario.md). Rutas anónimas: la persona todavía no tiene cuenta o no puede entrar.

/// <summary>Crear cuenta de postulante (pasos 1 a 5, FA-1, FA-2).</summary>
public sealed record CrearCuentaDePostulante(string? Nombre, string? Correo, string? Contrasena, bool AceptaTratamientoDeDatos)
    : IRequest<Result<CuentaCreadaDto>>, IComando;

/// <summary>Reenviar el enlace de verificación (FA-3). Responde igual exista o no la cuenta.</summary>
public sealed record ReenviarVerificacionDeCorreo(string? Correo) : IRequest<Result>, IConsulta;

/// <summary>Pedir el enlace para definir una contraseña nueva (FA-5). Responde igual exista o no la cuenta.</summary>
public sealed record SolicitarRecuperacionDeContrasena(string? Correo) : IRequest<Result>, IConsulta;

/// <summary>Al aceptar una oferta, la misma cuenta recibe el rol Becario y, si viene, el atributo becarioId (FA-6, CA-73.5). Idempotente.</summary>
public sealed record AsignarRolDeBecario(Guid CuentaId, Guid? BecarioId = null) : IRequest<Result>, IComando;

/// <summary>
/// Propaga el atributo <c>identificacion</c> a la cuenta de Keycloak desde los eventos de perfil de Postulaciones
/// (HU-40, HU-41, HU-73; contrato §4). RD-25: no lo registra en bitácora ni en eventos.
/// </summary>
public sealed record PropagarIdentificacionDeCuenta(Guid CuentaId, string Identificacion) : IRequest<Result>, IComando;

/// <summary>Traduce los eventos nuevos de Keycloak a la bitácora (trabajo cada minuto).</summary>
public sealed record TraducirEventosDeIdentidad : IRequest<Result<int>>, IComando;

internal sealed class CasosDeCuentas :
    IRequestHandler<CrearCuentaDePostulante, Result<CuentaCreadaDto>>,
    IRequestHandler<ReenviarVerificacionDeCorreo, Result>,
    IRequestHandler<SolicitarRecuperacionDeContrasena, Result>,
    IRequestHandler<AsignarRolDeBecario, Result>,
    IRequestHandler<PropagarIdentificacionDeCuenta, Result>
{
    public const string MensajeDeVerificacion = "Le enviamos un enlace a su correo para verificarlo. Vence en 24 horas.";
    public const string MensajeSinCorreo = "La cuenta se creó, pero no pudimos enviar el enlace de verificación. Pida que se lo reenviemos.";

    private readonly ICuentasRepository _cuentas;
    private readonly IProveedorDeIdentidad _identidad;
    private readonly IReloj _reloj;
    private readonly ILogger<CasosDeCuentas> _logger;

    public CasosDeCuentas(ICuentasRepository cuentas, IProveedorDeIdentidad identidad, IReloj reloj, ILogger<CasosDeCuentas> logger)
    {
        _cuentas = cuentas;
        _identidad = identidad;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<Result<CuentaCreadaDto>> Handle(CrearCuentaDePostulante comando, CancellationToken ct)
    {
        var solicitud = Cuenta.ValidarSolicitud(comando.Nombre, comando.Correo, comando.Contrasena, comando.AceptaTratamientoDeDatos);
        if (solicitud.EsFallo) return solicitud.Error;
        var (nombre, correo) = solicitud.Valor;

        var existente = await _identidad.BuscarPorCorreoAsync(correo, ct);
        if (existente.EsFallo) return existente.Error;
        if (existente.Valor is not null) return CuentasErrors.CorreoNoDisponible; // CA-73.3: sin decir de qué cuenta se trata

        var creada = await _identidad.CrearCuentaDePostulanteAsync(correo, nombre, comando.Contrasena!, ct);
        if (creada.EsFallo) return creada.Error;
        var cuenta = Cuenta.Crear(creada.Valor, correo, nombre, _reloj.Ahora);
        _cuentas.Agregar(cuenta);

        // Si el correo no sale, la cuenta igual existe en Keycloak: se informa y se ofrece reenviar (FA-3).
        var enviado = await _identidad.EnviarVerificacionAsync(cuenta.Id, ct);
        if (enviado.EsFallo)
            _logger.LogWarning("No se pudo enviar la verificación de la cuenta {Cuenta}: {Error}", cuenta.Id, enviado.Error.Codigo);
        return new CuentaCreadaDto(cuenta.Id.Valor, cuenta.Estado.ToString(), cuenta.Roles, enviado.EsExito,
            enviado.EsExito ? MensajeDeVerificacion : MensajeSinCorreo);
    }

    public async Task<Result> Handle(ReenviarVerificacionDeCorreo consulta, CancellationToken ct) =>
        await ConLaCuenta(consulta.Correo, async cuenta =>
            await _cuentas.ObtenerAsync(cuenta, ct) is { Estado: EstadoDeCuenta.PendienteDeVerificacion }
                ? await _identidad.EnviarVerificacionAsync(cuenta, ct)
                : Result.Exito(), ct);

    public async Task<Result> Handle(SolicitarRecuperacionDeContrasena consulta, CancellationToken ct) =>
        await ConLaCuenta(consulta.Correo, cuenta => _identidad.EnviarRecuperacionAsync(cuenta, ct), ct);

    public async Task<Result> Handle(AsignarRolDeBecario comando, CancellationToken ct)
    {
        var id = new UsuarioId(comando.CuentaId);
        var rol = await _identidad.AgregarRolAsync(id, Cuenta.RolBecario, ct);
        if (rol.EsFallo) return rol;
        if (comando.BecarioId is { } b && b != Guid.Empty)
        {
            var atributo = await _identidad.EstablecerAtributoAsync(id, "becarioId", b.ToString(), ct);
            if (atributo.EsFallo) return atributo;
        }
        if (await _cuentas.ObtenerAsync(id, ct) is { } cuenta) cuenta.AsignarRolBecario(_reloj.Ahora);
        return Result.Exito();
    }

    public async Task<Result> Handle(PropagarIdentificacionDeCuenta comando, CancellationToken ct)
    {
        var identificacion = comando.Identificacion?.Trim() ?? string.Empty;
        if (comando.CuentaId == Guid.Empty || identificacion.Length == 0)
            return Result.Exito();
        return await _identidad.EstablecerAtributoAsync(new UsuarioId(comando.CuentaId), "identificacion", identificacion, ct);
    }

    /// <summary>No revela si el correo tiene cuenta: con correo inválido, sin cuenta o con ella, responde lo mismo.</summary>
    private async Task<Result> ConLaCuenta(string? texto, Func<UsuarioId, Task<Result>> accion, CancellationToken ct)
    {
        var correo = Correo.Crear(texto);
        if (correo.EsFallo) return correo.Error;
        var existente = await _identidad.BuscarPorCorreoAsync(correo.Valor, ct);
        if (existente.EsFallo) return existente.Error;
        if (existente.Valor is null) return Result.Exito();
        var resultado = await accion(existente.Valor.Id);
        if (resultado.EsFallo)
            _logger.LogWarning("No se pudo enviar el enlace a la cuenta {Cuenta}: {Error}", existente.Valor.Id, resultado.Error.Codigo);
        return resultado.EsFallo && resultado.Error.Codigo.StartsWith("Integracion.", StringComparison.Ordinal) ? resultado : Result.Exito();
    }
}

/// <summary>
/// Traduce los eventos de Keycloak a la bitácora. Cada evento se traduce una sola vez.
/// <para>Cuentas de postulantes y becarios (HU-73): <c>VERIFY_EMAIL</c> (o la acción pedida por correo
/// <c>CUSTOM_REQUIRED_ACTION</c> con <c>VERIFY_EMAIL</c>) → <see cref="CorreoVerificado"/>;
/// <c>USER_DISABLED_BY_TEMPORARY_LOCKOUT</c> tras los intentos configurados → <see cref="CuentaBloqueada"/>;
/// <c>UPDATE_PASSWORD</c> → <see cref="ContrasenaRestablecida"/> (Keycloak emite además <c>UPDATE_CREDENTIAL</c>, que se
/// ignora para no duplicarlo).</para>
/// <para>Personal (HU-74): el realm exige el código de la aplicación autenticadora a todo rol interno, así que su
/// <c>LOGIN</c> → <see cref="SesionIniciadaConDosPasos"/>; <c>UPDATE_CREDENTIAL</c> de tipo <c>otp</c> →
/// <see cref="SegundoFactorConfigurado"/>; y un bloqueo cuyo último intento fallido fue en el formulario del código
/// (Keycloak marca ese error con <c>selected_credential_id</c>) → <see cref="VerificacionEnDosPasosFallida"/>.</para>
/// </summary>
internal sealed class TraductorDeEventosDeIdentidad : IRequestHandler<TraducirEventosDeIdentidad, Result<int>>
{
    private readonly IFuenteDeEventosDeIdentidad _fuente;
    private readonly IRegistroDeEventosDeIdentidad _registro;
    private readonly ICuentasRepository _cuentas;
    private readonly IUsuariosRepository _usuarios;
    private readonly IReloj _reloj;
    private readonly int _intentos;

    public TraductorDeEventosDeIdentidad(IFuenteDeEventosDeIdentidad fuente, IRegistroDeEventosDeIdentidad registro, ICuentasRepository cuentas,
        IUsuariosRepository usuarios, IReloj reloj, PoliticaDeBloqueo politica)
    {
        _fuente = fuente;
        _registro = registro;
        _cuentas = cuentas;
        _usuarios = usuarios;
        _reloj = reloj;
        _intentos = politica.Intentos;
    }

    public async Task<Result<int>> Handle(TraducirEventosDeIdentidad comando, CancellationToken ct)
    {
        // Se relee un margen hacia atrás: Keycloak filtra por día y dos eventos pueden caer en el mismo milisegundo.
        var desde = (await _registro.UltimoInstanteAsync(ct) ?? _reloj.Ahora.AddDays(-1)).AddMinutes(-5);
        var eventos = await _fuente.LeerDesdeAsync(desde, ct);
        if (eventos.EsFallo) return eventos.Error;
        var procesados = await _registro.ProcesadosDesdeAsync(desde, ct);

        // Los ya procesados también cuentan para saber en qué paso falló cada usuario antes de un bloqueo.
        var ultimoFalloFueElCodigo = new Dictionary<UsuarioId, bool>();
        var traducidos = 0;
        foreach (var evento in eventos.Valor)
        {
            var anterior = ultimoFalloFueElCodigo.GetValueOrDefault(evento.UsuarioId);
            if (evento.Tipo == EventosDeKeycloak.ErrorDeInicio)
                ultimoFalloFueElCodigo[evento.UsuarioId] = evento.Detalle("selected_credential_id") is not null;
            if (procesados.Contains(evento.Clave)) continue;
            if (await Traducir(evento, anterior, ct)) traducidos++;
            _registro.MarcarProcesado(evento);
        }
        return traducidos;
    }

    private async Task<bool> Traducir(EventoDeIdentidad evento, bool ultimoFalloFueElCodigo, CancellationToken ct)
    {
        if (await _cuentas.ObtenerAsync(evento.UsuarioId, ct) is { } cuenta)
            return TraducirDeCuenta(cuenta, evento);
        if (await _usuarios.ObtenerAsync(evento.UsuarioId, ct) is { } usuario)
            return TraducirDelPersonal(usuario, evento, ultimoFalloFueElCodigo);
        return false;
    }

    private bool TraducirDeCuenta(Cuenta cuenta, EventoDeIdentidad evento)
    {
        switch (evento.Tipo)
        {
            case EventosDeKeycloak.CorreoVerificado:
            case EventosDeKeycloak.AccionRequerida when evento.Detalle("custom_required_action") == EventosDeKeycloak.CorreoVerificado:
                if (cuenta.Estado == EstadoDeCuenta.Activa) return false;
                cuenta.VerificarCorreo(evento.Instante);
                return true;
            case EventosDeKeycloak.ContrasenaActualizada:
                cuenta.RegistrarContrasenaRestablecida(evento.Instante);
                return true;
            case EventosDeKeycloak.BloqueoTemporal when Fallos(evento) >= _intentos:
                return cuenta.Bloquear(FinDelBloqueo(evento), evento.Instante);
            default:
                return false;
        }
    }

    private bool TraducirDelPersonal(Usuario usuario, EventoDeIdentidad evento, bool ultimoFalloFueElCodigo)
    {
        switch (evento.Tipo)
        {
            case EventosDeKeycloak.Inicio:
                usuario.RegistrarSesionConDosPasos(evento.Instante);
                return true;
            case EventosDeKeycloak.CredencialActualizada when evento.Detalle("credential_type") == "otp":
                usuario.RegistrarSegundoFactorConfigurado(evento.Instante);
                return true;
            case EventosDeKeycloak.BloqueoTemporal when Fallos(evento) >= _intentos && ultimoFalloFueElCodigo:
                usuario.RegistrarVerificacionEnDosPasosFallida(Math.Min(Fallos(evento), 1000), FinDelBloqueo(evento), evento.Instante);
                return true;
            default:
                return false;
        }
    }

    private static int Fallos(EventoDeIdentidad evento) => int.TryParse(evento.Detalle("num_failures"), out var n) ? n : int.MaxValue;

    /// <summary><c>not_before</c> viene en UTC sin zona; si falta, los 15 minutos de la política.</summary>
    private static DateTimeOffset FinDelBloqueo(EventoDeIdentidad evento) =>
        DateTime.TryParse(evento.Detalle("not_before"), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var fin)
            ? new DateTimeOffset(fin, TimeSpan.Zero)
            : evento.Instante.AddMinutes(15);
}
