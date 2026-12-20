using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public static class ErroresDePersistencia
{
    public static bool EsClaveDuplicada(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>Traduce un error de guardado a un error de negocio, o null si no es uno conocido.</summary>
    public static Error? Traducir(DbUpdateException ex) => ex switch
    {
        DbUpdateConcurrencyException =>
            Error.Conflicto("Los datos cambiaron mientras se guardaban. Intente de nuevo."),
        { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "pk_datos_de_pago" } } =>
            DatosDePagoErrors.YaRegistrados(),
        { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_calendarios_beca_periodo" } } =>
            CalendarioErrors.YaProgramado,
        { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
            Error.Conflicto("Ya existe un registro con esos datos."),
        _ => null
    };
}
