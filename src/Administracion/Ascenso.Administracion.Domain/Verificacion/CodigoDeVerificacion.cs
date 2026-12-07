using System.Security.Cryptography;
using System.Text;
using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Verificacion;

public enum EstadoDeCodigo
{
    Vigente,
    Usado,
    Bloqueado,
    Reemplazado
}

/// <summary>Resultado de comparar un código: no es un error del sistema, se guarda igual (un intento fallido cuenta).</summary>
public sealed record ResultadoDeVerificacion(string? CodigoDeError, int? IntentosRestantes, DateTimeOffset? ValidadoEn)
{
    public bool EsValido => CodigoDeError is null;

    public static ResultadoDeVerificacion Valido(DateTimeOffset en) => new(null, null, en);
    public static ResultadoDeVerificacion Rechazado(string codigo, int? intentosRestantes = null) => new(codigo, intentosRestantes, null);
}

/// <summary>
/// Código de un solo uso que confirma una operación sensible (modificar datos de pago, confirmar un desembolso).
/// Queda atado a la persona, a la operación y a la huella de los datos: no sirve para otra operación ni para otros
/// datos. Invariantes:
/// <list type="bullet">
/// <item>6 dígitos, vigente 5 minutos y 3 intentos; al tercer intento fallido queda bloqueado.</item>
/// <item>Solo se guarda el hash con sal: el código en claro existe únicamente al emitirlo, para enviarlo.</item>
/// <item>Se usa una sola vez; pedir otro para la misma operación reemplaza al anterior.</item>
/// </list>
/// </summary>
public sealed class CodigoDeVerificacion : RaizDeAgregado
{
    public const int Digitos = 6;
    public const int IntentosMaximos = 3;
    public const int LongitudMaximaDeOperacion = 100;
    public const int LongitudMaximaDeHuella = 200;
    public static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(5);

    public CodigoDeVerificacionId Id { get; private set; }
    public UsuarioId ActorId { get; private set; }
    public string Operacion { get; private set; } = string.Empty;
    public string Huella { get; private set; } = string.Empty;
    public byte[] Sal { get; private set; } = Array.Empty<byte>();
    public byte[] Hash { get; private set; } = Array.Empty<byte>();
    public DateTimeOffset EmitidoEn { get; private set; }
    public DateTimeOffset VenceEn { get; private set; }
    public int IntentosFallidos { get; private set; }
    public EstadoDeCodigo Estado { get; private set; }
    public DateTimeOffset? UsadoEn { get; private set; }

    private CodigoDeVerificacion() { }

    /// <summary>Crea el código y devuelve también el valor en claro, que solo se usa para enviarlo.</summary>
    public static Result<(CodigoDeVerificacion Codigo, string EnClaro)> Emitir(
        UsuarioId actor, string? operacion, string? huella, DateTimeOffset ahora)
    {
        if (actor.Valor == Guid.Empty)
            return VerificacionErrors.ActorRequerido;
        if (string.IsNullOrWhiteSpace(operacion) || operacion.Length > LongitudMaximaDeOperacion)
            return VerificacionErrors.OperacionInvalida;
        if (string.IsNullOrWhiteSpace(huella) || huella.Length > LongitudMaximaDeHuella)
            return VerificacionErrors.HuellaInvalida;

        var enClaro = RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, Digitos)).ToString($"D{Digitos}");
        var sal = RandomNumberGenerator.GetBytes(16);
        var codigo = new CodigoDeVerificacion
        {
            Id = CodigoDeVerificacionId.Nuevo(),
            ActorId = actor,
            Operacion = operacion,
            Huella = huella,
            Sal = sal,
            Hash = Calcular(sal, enClaro),
            EmitidoEn = ahora,
            VenceEn = ahora + Vigencia,
            Estado = EstadoDeCodigo.Vigente
        };
        codigo.Registrar(new CodigoDeVerificacionEmitido(codigo.Id, actor, operacion, codigo.VenceEn, ahora));
        return (codigo, enClaro);
    }

    /// <summary>Compara el código ingresado. Un intento fallido se cuenta y se guarda aunque la respuesta sea un rechazo.</summary>
    public ResultadoDeVerificacion Verificar(string? ingresado, DateTimeOffset ahora)
    {
        switch (Estado)
        {
            case EstadoDeCodigo.Usado:
                return ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoYaUsado);
            case EstadoDeCodigo.Bloqueado:
                return ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoIntentosAgotados);
            case EstadoDeCodigo.Reemplazado:
                return ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoNoSolicitado);
        }

        if (ahora >= VenceEn)
            return ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoVencido);

        var coincide = ingresado is { Length: Digitos }
                       && CryptographicOperations.FixedTimeEquals(Hash, Calcular(Sal, ingresado));
        if (!coincide)
        {
            IntentosFallidos++;
            if (IntentosFallidos < IntentosMaximos)
                return ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoIncorrecto, IntentosMaximos - IntentosFallidos);

            Estado = EstadoDeCodigo.Bloqueado;
            Registrar(new CodigoDeVerificacionBloqueado(Id, ActorId, Operacion, ahora));
            return ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoIntentosAgotados);
        }

        Estado = EstadoDeCodigo.Usado;
        UsadoEn = ahora;
        Registrar(new CodigoDeVerificacionUsado(Id, ActorId, Operacion, ahora));
        return ResultadoDeVerificacion.Valido(ahora);
    }

    /// <summary>Se pidió un código nuevo para la misma operación: este deja de servir.</summary>
    public void Reemplazar()
    {
        if (Estado == EstadoDeCodigo.Vigente)
            Estado = EstadoDeCodigo.Reemplazado;
    }

    private static byte[] Calcular(byte[] sal, string codigo) =>
        SHA256.HashData([.. sal, .. Encoding.UTF8.GetBytes(codigo)]);
}
