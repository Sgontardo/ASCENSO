using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Calendario;

internal sealed record ContextoDeProgramacion(
    BecaParaPagos Beca, PeriodoDelCalendario Periodo, CondicionesParaProgramar Condiciones);

/// <summary>Carga y traducción compartidas por programar y agregar. Solo orquesta; las reglas viven en el agregado.</summary>
internal static class ProgramacionComun
{
    public static async Task<Result<ContextoDeProgramacion>> CargarAsync(
        Guid becaGuid,
        IUsuarioActual usuario,
        IBecasParaPagosRepository becas,
        IBecaOtorgadaPort respaldo,
        IConsultaDePeriodo periodos,
        IDatosDePagoRepository datosDePago,
        CancellationToken ct)
    {
        if (!usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero) || !usuario.Tiene2FA)
            return Error.AccesoDenegado;
        if (becaGuid == Guid.Empty)
            return Error.Validacion("Falta el campo obligatorio: beca.");

        var becaId = new BecaId(becaGuid);
        var beca = await becas.ObtenerAsync(becaId, ct) ?? await respaldo.ObtenerAsync(becaId, ct);
        if (beca is null)
            return Error.NoEncontrado("La beca indicada no existe.");

        var periodo = await periodos.ObtenerAsync(beca.Periodo, ct);
        if (periodo is null)
            return Error.NoEncontrado($"El periodo {beca.Periodo.Codigo} no existe en el calendario académico.");

        var tieneDatos = await datosDePago.ExisteParaBecarioAsync(beca.BecarioId, ct);
        var condiciones = new CondicionesParaProgramar(
            beca.BecaId, beca.BecarioId, beca.Estado.ACalendario(),
            beca.CompromisoExigido, beca.CompromisoAprobado, tieneDatos);

        return new ContextoDeProgramacion(beca, periodo, condiciones);
    }

    public static Result<DesembolsoPropuesto> APropuesta(DesembolsoSolicitado? solicitado, BecaParaPagos beca)
    {
        if (solicitado is null)
            return Error.Validacion("Cada desembolso debe incluir monto, fecha y destinatario.");
        if (solicitado.Monto <= 0m)
            return CalendarioErrors.MontoNoPositivo;

        var monto = Dinero.Crear(solicitado.Monto, beca.MontoAprobadoDelPeriodo.Moneda);
        if (monto.EsFallo)
            return monto.Error;

        var destinatario = ResolverDestinatario(solicitado.Destinatario, beca);
        if (destinatario.EsFallo)
            return destinatario.Error;

        return new DesembolsoPropuesto(monto.Valor, solicitado.Fecha, destinatario.Valor);
    }

    private static Result<Destinatario> ResolverDestinatario(TipoDeDestinatario tipo, BecaParaPagos beca)
    {
        if (tipo == TipoDeDestinatario.Becario)
            return Destinatario.ParaBecario(beca.BecarioId);

        if (tipo == TipoDeDestinatario.UniversidadAliada)
        {
            if (beca.UniversidadId is not { } universidad)
                return PlanificacionErrors.SinUniversidadAliada;
            return Destinatario.ParaUniversidad(universidad);
        }

        return Error.Validacion("El tipo de destinatario no es válido.");
    }

    /// <summary>HU-42 FA-3: el aviso sale aunque el comando se rechace (su puerto escribe en su propia transacción).</summary>
    public static async Task AvisarSiFaltanDatosDePagoAsync(
        Error error, BecaParaPagos beca, IAvisosAlBecario avisos, CancellationToken ct)
    {
        if (error == CalendarioErrors.SinDatosDePago)
            await avisos.SolicitarRegistroDeDatosDePagoAsync(beca.BecaId, beca.BecarioId, ct);
    }
}
