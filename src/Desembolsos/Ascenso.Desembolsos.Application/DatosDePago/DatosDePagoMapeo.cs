using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Application.DatosDePago;

internal sealed record ContextoActorDatosDePago(
    BecarioId BecarioId,
    string ActorRol,
    string? IdentificacionDelBecario);

internal static class DatosDePagoMapeo
{
    public static DatosDePagoDto ADto(DatosDePagoDelBecario d) => new(
        d.Datos.Banco,
        d.Datos.TipoDeCuenta.ToString(),
        d.Datos.Enmascarado(),
        d.Datos.Titular.Nombre,
        d.Datos.Titular.Identificacion,
        d.TitularTerceroConfirmado,
        d.RegistradoEn);

    public static Result<ContextoActorDatosDePago> ResolverActor(
        IUsuarioActual usuario, bool comoFinanzas, Guid? becarioIdObjetivo)
    {
        if (!comoFinanzas)
        {
            if (usuario.BecarioId is not { } becarioId || !usuario.TieneRol(RolesDeAscenso.Becario))
                return Result.Fallo<ContextoActorDatosDePago>(Error.AccesoDenegado);

            return Result.Exito(new ContextoActorDatosDePago(
                becarioId, RolesDeAscenso.Becario, usuario.Identificacion));
        }

        if (!usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero) || !usuario.Tiene2FA)
            return Result.Fallo<ContextoActorDatosDePago>(Error.AccesoDenegado);

        if (becarioIdObjetivo is not { } objetivo || objetivo == Guid.Empty)
            return Result.Fallo<ContextoActorDatosDePago>(Error.Validacion("Falta el campo obligatorio: becario."));

        return Result.Exito(new ContextoActorDatosDePago(
            new BecarioId(objetivo), RolesDeAscenso.AdministradorFinanciero, null));
    }

    public static async Task<Result<DatosBancarios>> ConstruirDatosBancariosAsync(
        string banco,
        string? tipoDeCuenta,
        string? numeroDeCuenta,
        TitularDto? titularDto,
        IReglasDeCuentaPorBanco reglas,
        CancellationToken ct)
    {
        var bancoLimpio = banco.Trim();
        var regla = await reglas.ObtenerAsync(bancoLimpio, ct);
        if (regla is null)
            return Result.Fallo<DatosBancarios>(
                Error.Validacion($"No hay reglas de cuenta configuradas para el banco {bancoLimpio}."));

        // Solo por nombre: se rechazan valores numéricos como "1".
        var nombreTipo = Enum.GetNames<TipoDeCuenta>().FirstOrDefault(
            n => string.Equals(n, tipoDeCuenta?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (nombreTipo is null)
            return Result.Fallo<DatosBancarios>(
                Error.Validacion("El tipo de cuenta debe ser Corriente o Ahorro."));
        var tipo = Enum.Parse<TipoDeCuenta>(nombreTipo);

        var titular = TitularDeLaCuenta.Crear(titularDto?.Nombre, titularDto?.Identificacion);
        if (titular.EsFallo)
            return Result.Fallo<DatosBancarios>(titular.Error);

        return DatosBancarios.Crear(bancoLimpio, tipo, numeroDeCuenta, titular.Valor, regla);
    }
}
