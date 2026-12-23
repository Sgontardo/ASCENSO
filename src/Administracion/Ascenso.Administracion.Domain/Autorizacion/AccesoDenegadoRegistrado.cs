using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Autorizacion;

/// <summary>
/// Un acceso denegado sobre datos sensibles u operaciones restringidas (HU-77 FA-2, FA-3). Lo registran el servicio de
/// autorización y los demás servicios. Al llegar a 10 de un mismo usuario en 10 minutos se avisa a la Dirección una
/// sola vez por ventana (FA-4, CA-77.5; <c>DetectorDeAccesosDenegados</c> en docs/ddd/area-7/09 §3).
/// </summary>
public sealed class AccesoDenegadoRegistrado : RaizDeAgregado
{
    public const int UmbralDeAlerta = 10;
    public static readonly TimeSpan Ventana = TimeSpan.FromMinutes(10);
    public const int LongitudMaxima = 100;

    private AccesoDenegadoRegistrado() { } // EF Core

    public AccesoDenegadoId Id { get; private set; }
    public UsuarioId UsuarioId { get; private set; }
    public string Operacion { get; private set; } = string.Empty;
    public MotivoDeDenegacion Motivo { get; private set; }
    public string Servicio { get; private set; } = string.Empty;
    public Guid? ProgramaId { get; private set; }
    public Guid? RecursoId { get; private set; }
    public DateTimeOffset OcurridoEn { get; private set; }
    public bool DisparoAlerta { get; private set; }

    /// <param name="previosEnVentana">Denegados del usuario en los últimos 10 minutos, sin contar este.</param>
    /// <param name="alertaEnVentana">Si ya se avisó a la Dirección por este usuario en la ventana.</param>
    public static Result<AccesoDenegadoRegistrado> Registrar(
        UsuarioId usuario, string? operacion, MotivoDeDenegacion motivo, string? servicio, Guid? programa, Guid? recurso,
        int previosEnVentana, bool alertaEnVentana, DateTimeOffset ahora)
    {
        if (usuario == default) return AutorizacionErrors.UsuarioRequerido;
        var op = Limpio(operacion);
        var origen = Limpio(servicio);
        if (op is null || origen is null) return AutorizacionErrors.OperacionRequerida;

        var registro = new AccesoDenegadoRegistrado
        {
            Id = AccesoDenegadoId.Nuevo(),
            UsuarioId = usuario,
            Operacion = op,
            Motivo = motivo,
            Servicio = origen,
            ProgramaId = programa,
            RecursoId = recurso,
            OcurridoEn = ahora,
            DisparoAlerta = !alertaEnVentana && previosEnVentana + 1 >= UmbralDeAlerta
        };
        registro.Registrar(new AccesoDenegado(registro.Id, usuario, op, motivo, origen, programa, recurso, ahora));
        if (registro.DisparoAlerta)
            registro.Registrar(new AccesosDenegadosRepetidos(usuario, previosEnVentana + 1, (int)Ventana.TotalMinutes, ahora));
        return registro;
    }

    private static string? Limpio(string? texto) =>
        string.IsNullOrWhiteSpace(texto) || texto.Trim().Length > LongitudMaxima ? null : texto.Trim();
}

/// <summary>Bitácora: alguien intentó una operación o un dato sin permiso. El motivo nunca sale hacia el usuario.</summary>
public sealed record AccesoDenegado(
    AccesoDenegadoId AccesoId, UsuarioId UsuarioId, string Operacion, MotivoDeDenegacion Motivo, string Servicio,
    Guid? ProgramaId, Guid? RecursoId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IHechoDeLaPersona;

/// <summary>10 accesos denegados de un usuario en 10 minutos: Comunicaciones avisa a la Dirección (CA-77.5).</summary>
public sealed record AccesosDenegadosRepetidos(UsuarioId UsuarioId, int Cantidad, int VentanaEnMinutos, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

public static class AutorizacionErrors
{
    public static readonly Error UsuarioRequerido = new("Validacion.UsuarioRequerido", "Indique el usuario.");
    public static readonly Error OperacionRequerida = new("Validacion.OperacionRequerida",
        $"Indique la operación y el servicio (hasta {AccesoDenegadoRegistrado.LongitudMaxima} caracteres).");
}
