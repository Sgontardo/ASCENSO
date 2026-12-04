using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

/// <summary>Agregado de los datos de pago de un becario. Un solo registro por becario (INV-PAG-01).</summary>
public sealed class DatosDePagoDelBecario : RaizDeAgregado
{
    private readonly List<RegistroHistoricoDePago> _historial = new();

    private DatosDePagoDelBecario(
        BecarioId becarioId, DatosBancarios datos, bool titularTerceroConfirmado,
        DateTimeOffset registradoEn, DateTimeOffset actualizadoEn,
        string? identificacionDelBecario = null,
        IEnumerable<RegistroHistoricoDePago>? historial = null)
    {
        BecarioId = becarioId;
        Datos = datos;
        TitularTerceroConfirmado = titularTerceroConfirmado;
        RegistradoEn = registradoEn;
        ActualizadoEn = actualizadoEn;
        IdentificacionDelBecario = identificacionDelBecario;
        if (historial is not null) _historial.AddRange(historial);
    }

    public BecarioId BecarioId { get; }
    public DatosBancarios Datos { get; private set; }
    public bool TitularTerceroConfirmado { get; private set; }
    public DateTimeOffset RegistradoEn { get; }
    public DateTimeOffset ActualizadoEn { get; private set; }
    public string? IdentificacionDelBecario { get; private set; }

    /// <summary>Cuentas anteriores, de la más antigua a la más reciente.</summary>
    public IReadOnlyList<RegistroHistoricoDePago> Historial => _historial;

    public static Result<DatosDePagoDelBecario> Registrar(
        BecarioId becarioId,
        string identificacionDelBecario,
        DatosBancarios datos,
        bool confirmaTitularTercero,
        DateTimeOffset ahora)
    {
        var esTercero = Identificacion.Normalizar(datos.Titular.Identificacion)
                        != Identificacion.Normalizar(identificacionDelBecario);

        if (esTercero && !confirmaTitularTercero)
            return Result.Fallo<DatosDePagoDelBecario>(DatosDePagoErrors.TitularTerceroSinConfirmar());

        var terceroConfirmado = esTercero && confirmaTitularTercero;
        var idBecario = string.IsNullOrWhiteSpace(identificacionDelBecario) ? null : identificacionDelBecario.Trim();
        var agregado = new DatosDePagoDelBecario(becarioId, datos, terceroConfirmado, ahora, ahora, idBecario);

        agregado.Registrar(new DatosDePagoRegistrados(
            becarioId, datos.UltimosCuatro(), terceroConfirmado, ahora));

        return Result.Exito(agregado);
    }

    /// <summary>
    /// Validación previa sin efectos: la usa el paso 1 (Solicitar) para no emitir un OTP inútil
    /// y la reutiliza Modificar. Comprueba SinCambios y la regla del titular tercero.
    /// </summary>
    public Result ValidarModificacion(
        DatosBancarios nuevos, bool confirmaTitularTercero, string? identificacionDelBecario) =>
        EvaluarCambio(nuevos, confirmaTitularTercero, identificacionDelBecario ?? IdentificacionDelBecario);

    /// <summary>
    /// Sustituye los datos vigentes por los nuevos (RN-11). Exige un comprobante de OTP validado para
    /// esta operación, este actor Y estos datos (huella). Si falla, no cambia nada ni emite eventos.
    /// El formato de la cuenta ya lo validó DatosBancarios.Crear.
    /// </summary>
    /// <param name="identificacionDelBecario">
    /// Null cuando modifica Finanzas y no se conoce: exige confirmación expresa (fail-closed, INV-PAG-03).
    /// </param>
    /// <param name="actorRol">Rol de quien hace el cambio; viaja en el evento para el aviso.</param>
    public Result Modificar(
        DatosBancarios nuevos,
        bool confirmaTitularTercero,
        string? identificacionDelBecario,
        ComprobanteOtp? otp,
        UsuarioId actorId,
        string actorRol,
        DateTimeOffset ahora)
    {
        if (otp is null)
            return Result.Fallo(DatosDePagoErrors.OtpRequerido());

        var huella = HuellaDeModificacion.Calcular(BecarioId, nuevos, confirmaTitularTercero);
        var okOtp = otp.Exigir(OperacionesSensibles.ModificarDatosDePago, actorId.Valor, huella);
        if (okOtp.EsFallo)
            return okOtp;

        var idEfectiva = string.IsNullOrWhiteSpace(identificacionDelBecario)
            ? IdentificacionDelBecario
            : identificacionDelBecario.Trim();

        var cambio = EvaluarCambio(nuevos, confirmaTitularTercero, idEfectiva);
        if (cambio.EsFallo)
            return Result.Fallo(cambio.Error);

        var terceroConfirmado = cambio.Valor;
        var ultimosCuatroAnterior = Datos.UltimosCuatro();
        _historial.Add(new RegistroHistoricoDePago(Datos, TitularTerceroConfirmado, ActualizadoEn, ahora));

        Datos = nuevos;
        TitularTerceroConfirmado = terceroConfirmado;
        ActualizadoEn = ahora;
        if (!string.IsNullOrWhiteSpace(idEfectiva))
            IdentificacionDelBecario = idEfectiva;

        Registrar(new DatosDePagoModificados(
            BecarioId, ultimosCuatroAnterior, nuevos.UltimosCuatro(), actorId, actorRol, ahora));

        return Result.Exito();
    }

    /// <summary>Devuelve si el titular queda marcado como tercero confirmado.</summary>
    private Result<bool> EvaluarCambio(
        DatosBancarios nuevos, bool confirmaTitularTercero, string? identificacionDelBecario)
    {
        if (nuevos.Banco == Datos.Banco
            && nuevos.TipoDeCuenta == Datos.TipoDeCuenta
            && nuevos.Numero == Datos.Numero
            && nuevos.Titular == Datos.Titular)
            return Result.Fallo<bool>(DatosDePagoErrors.SinCambios());

        if (string.IsNullOrWhiteSpace(identificacionDelBecario))
        {
            return confirmaTitularTercero
                ? Result.Exito(true)
                : Result.Fallo<bool>(DatosDePagoErrors.TitularTerceroSinConfirmar());
        }

        var esTercero = Identificacion.Normalizar(nuevos.Titular.Identificacion)
                        != Identificacion.Normalizar(identificacionDelBecario);
        if (esTercero && !confirmaTitularTercero)
            return Result.Fallo<bool>(DatosDePagoErrors.TitularTerceroSinConfirmar());

        return Result.Exito(esTercero && confirmaTitularTercero);
    }

    /// <summary>
    /// Reconstituye desde persistencia. No emite eventos. Los parámetros adicionales son opcionales
    /// para mantener compatibilidad con reconstituciones sin historial.
    /// </summary>
    internal static DatosDePagoDelBecario Reconstituir(
        BecarioId becarioId, DatosBancarios datos, bool titularTerceroConfirmado,
        DateTimeOffset registradoEn,
        DateTimeOffset? actualizadoEn = null,
        IEnumerable<RegistroHistoricoDePago>? historial = null,
        string? identificacionDelBecario = null) =>
        new(becarioId, datos, titularTerceroConfirmado, registradoEn,
            actualizadoEn ?? registradoEn, identificacionDelBecario, historial);
}
