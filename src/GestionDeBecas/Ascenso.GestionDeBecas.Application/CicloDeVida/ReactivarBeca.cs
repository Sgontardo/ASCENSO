using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.CicloDeVida;

public sealed record ReactivarBeca(Guid BecaId, Guid CoordinadorId, string? Justificacion,
    string? OrigenVerificacion, string? ReferenciaConstancia) : IComando;

public interface IConflictoDeInteresPort : IAutorizacionDeSuspension { }

public sealed record PeriodoVigente(Guid Id, PeriodoAcademico Codigo);

public interface IPeriodoDeReactivacion
{
    Task<Result<PeriodoVigente>> ActualAsync(CancellationToken ct);
}

public interface IConstanciasDeMatricula
{
    Task<bool> VerificadaAsync(Beca beca, Guid periodo, string referencia, CancellationToken ct);
}

public sealed class ReactivarBecaHandler(IBecaRepository becas, IConflictoDeInteresPort permiso,
    IPeriodoDeReactivacion calendario, IConstanciasDeMatricula constancias, IFabricaDeProveedores fabrica,
    IIdentificacionAcademica identidades, IConfiguracionDelPrograma programas, IReloj reloj, TimeZoneInfo zona) : IRequestHandler<ReactivarBeca, Result>
{
    public async Task<Result> Handle(ReactivarBeca cmd, CancellationToken ct)
    {
        if (cmd.CoordinadorId == Guid.Empty) return Error.AccesoDenegado;
        if (cmd.BecaId == Guid.Empty || cmd.OrigenVerificacion is not ("Proveedor" or "Constancia") ||
            (cmd.OrigenVerificacion == "Constancia" && string.IsNullOrWhiteSpace(cmd.ReferenciaConstancia)))
            return Error.Validacion("Indique beca, origen de verificación y, si aplica, referencia de constancia.");
        var id = new BecaId(cmd.BecaId);
        var previa = await becas.ObtenerPorIdAsync(id, ct);
        if (previa is null) return Error.NoEncontrado("No se encontró la beca.");
        if (previa.PersonaId.Valor == Guid.Empty || previa.ProgramaId.Valor == Guid.Empty) return Error.AccesoDenegado;
        var acceso = await permiso.VerificarAsync(cmd.CoordinadorId, previa.ProgramaId.Valor, previa.PersonaId.Valor, ct);
        if (acceso.EsFallo) return acceso;
        if (previa.Estado != EstadoBeca.Suspendida)
            return BecaErrors.TransicionNoPermitida(previa.Estado, EstadoBeca.Activa);
        var decision = ContextoDeDecision.Crear(cmd.CoordinadorId, "Coordinador",
            TimeZoneInfo.ConvertTime(reloj.Ahora, zona), cmd.Justificacion);
        if (decision.EsFallo) return decision.Error;
        var actual = await calendario.ActualAsync(ct);
        if (actual.EsFallo) return actual.Error;
        var periodo = actual.Valor;
        bool vigente = false;
        if (cmd.OrigenVerificacion == "Proveedor")
        {
            var universidad = previa.UniversidadId.Valor;
            var config = await programas.Obtener(previa.ProgramaId.Valor, universidad, ct);
            if (config.EsFallo) return config.Error;
            if (!config.Valor.IntercambioDeDatosHabilitado || !config.Valor.ConvenioVigente)
                return Error.Validacion("El convenio no permite consultar la matrícula.");
            var proveedor = fabrica.Obtener(universidad);
            var identidad = await identidades.Obtener(previa.OfertaId.Valor, previa.ProgramaId.Valor, ct);
            if (proveedor is null || string.IsNullOrWhiteSpace(identidad) || identidad == "—")
                return new Error("Transitorio.Matricula", "No se pudo consultar la matrícula.");
            var r = await proveedor.ObtenerMatriculaVigente(universidad, identidad, periodo.Codigo.Codigo, ct);
            if (r.Estado is EstadoConsulta.Configuracion or EstadoConsulta.Fallo)
                return new Error("Transitorio.Matricula", "Proveedor académico no disponible.");
            vigente = r is { Estado: EstadoConsulta.Certificada, Reporte: { Valido: true, Original.Datos.Matricula: "Inscrito" } };
        }

        var lectura = await becas.ObtenerParaSuspensionAsync(id, ct);
        if (lectura.EsFallo) return lectura.Error;
        var beca = lectura.Valor;
        if (beca.VersionDeEstado != previa.VersionDeEstado || beca.PersonaId != previa.PersonaId ||
            beca.ProgramaId != previa.ProgramaId || beca.UniversidadId != previa.UniversidadId)
            return new Error("Concurrencia.Conflicto", "La beca cambió durante la verificación.");
        // La certificación comparte el bloqueo de la beca con RegistrarAsync.
        if (cmd.OrigenVerificacion == "Constancia")
            vigente = await constancias.VerificadaAsync(beca, periodo.Id, cmd.ReferenciaConstancia!, ct);
        var evidencia = VerificacionDeMatricula.Crear(cmd.BecaId, periodo.Id, periodo.Codigo, vigente);
        if (evidencia.EsFallo) return evidencia.Error;
        var resultado = beca.Reactivar(evidencia.Valor, decision.Valor);
        if (resultado.EsExito) await becas.GuardarAsync(beca, ct);
        return resultado;
    }
}

public sealed class AutorizacionParaReactivar(IAutorizacionDeSuspension autorizacion) : IConflictoDeInteresPort
{
    public Task<Result> VerificarAsync(Guid coordinador, Guid programa, Guid persona, CancellationToken ct)
        => autorizacion.VerificarAsync(coordinador, programa, persona, ct);
}
