using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Desembolsos.Integration.Tests.Apoyo;

public sealed class RelojManual : IReloj
{
    public RelojManual(DateTimeOffset inicio) => Ahora = inicio;
    public DateTimeOffset Ahora { get; private set; }
    public void Avanzar(TimeSpan t) => Ahora += t;
}

internal static class ApoyoDePersistencia
{
    public const string IdBecario = "V-12345678";
    public static readonly DateTimeOffset T0 = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Ahora = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    public static readonly ReglaDeCuenta Regla = new(20, null);

    // Una sola instancia: con claves efímeras distintas no se podría descifrar entre contextos.
    public static readonly IProtectorDeDatos Protector = new ProtectorDeDatos(new EphemeralDataProtectionProvider());

    public static string Cuenta(string ultimosCuatro) => new string('1', 16) + ultimosCuatro;

    public static DatosBancarios Bancarios(string ultimosCuatro, string idTitular = IdBecario) =>
        DatosBancarios.Crear(
            "Banco Uno", TipoDeCuenta.Ahorro, Cuenta(ultimosCuatro),
            TitularDeLaCuenta.Crear("Ana Pérez", idTitular).Valor, Regla).Valor;

    public static DatosDePagoDelBecario Registrado(BecarioId becario, string ultimosCuatro = "1234") =>
        DatosDePagoDelBecario.Registrar(becario, IdBecario, Bancarios(ultimosCuatro), false, T0).Valor;

    public static ComprobanteOtp Comprobante(
        UsuarioId actor, BecarioId becario, DatosBancarios datos, bool confirma = false)
    {
        var almacen = new AlmacenDeOtpSimulado();
        var svc = new ServicioOtpSimulado(almacen, new RelojManual(Ahora), NullLogger<ServicioOtpSimulado>.Instance);
        var huella = HuellaDeModificacion.Calcular(becario, datos, confirma);
        const string op = OperacionesSensibles.ModificarDatosDePago;

        svc.EmitirAsync(actor.Valor, op, huella, default).GetAwaiter().GetResult();
        var codigo = almacen.CodigoPendiente(actor.Valor, op, huella)!;
        return svc.ValidarAsync(actor.Valor, op, huella, codigo, default).GetAwaiter().GetResult().Valor;
    }
}
