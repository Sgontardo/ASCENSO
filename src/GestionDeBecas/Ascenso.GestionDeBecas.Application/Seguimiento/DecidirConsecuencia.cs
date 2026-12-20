using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;
namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public record DatosConsecuencia(Guid Id, Guid Actor, string? Justificacion, C? Nueva = null, string? Motivo = null,
    string? AccionEsperada = null, DateOnly? FechaDeRevision = null, bool? RevisionIndefinida = null, string? Codigo = null)
{
    public static C[] Permitidas(ConfiguracionAcademica config) => config.Condiciones.Select(x => x.Consecuencia)
        .Append(config.ConsecuenciaPorReporteNoEntregado).OfType<C>().Distinct().ToArray();

    public string Huella(Guid beca, Guid programa, Guid persona, long version) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            operacion = Operacion.RevocarBeca,
            causa = "IncumplimientoGrave",
            Actor,
            Id,
            beca,
            programa,
            persona,
            version,
            ajuste = Nueva.HasValue,
            consecuencia = "Revocacion",
            motivo = Motivo?.Trim(),
            justificacion = Justificacion?.Trim()
        })));
}

public record DecisionRegistrada(string Estado, bool BecaModificada, string? Motivo = null);
internal record AplicarConsecuencia(DatosConsecuencia Datos, ReferenciaPropuesta Fila, C? Final, C[] Permitidas,
    ComprobanteOtp? Otp = null) : IComando<DecisionRegistrada>
{
    public string Huella => Datos.Huella(Fila.BecaId, Fila.ProgramaId, Fila.PersonaId, Fila.Version);
}

public class DecidirConsecuenciaHandler(IConsecuencias repo, IAccesoConsecuencias acceso, IConflictoDeInteresPort suspension,
    IAutorizacionDeRevocacion revocacion, IConfiguracionDelPrograma programas, IServicioOtp otp, ISender sender,
    ILimiteDeValidacionesOtp limite) :
    IRequestHandler<ConfirmarConsecuencia, Result<DecisionRegistrada>>,
    IRequestHandler<AjustarConsecuencia, Result<DecisionRegistrada>>,
    IRequestHandler<DescartarConsecuencia, Result<DecisionRegistrada>>,
    IRequestHandler<SolicitarOtpDeConsecuencia, Result<EmisionDeOtp>>
{
    public Task<Result<DecisionRegistrada>> Handle(ConfirmarConsecuencia cmd, CancellationToken ct)
        => Ejecutar(cmd.Datos with { Nueva = null }, false, ct);
    public Task<Result<DecisionRegistrada>> Handle(DescartarConsecuencia cmd, CancellationToken ct)
        => Ejecutar(cmd.Datos with { Nueva = null }, true, ct);
    public Task<Result<DecisionRegistrada>> Handle(AjustarConsecuencia cmd, CancellationToken ct)
        => cmd.Datos.Nueva == null ? Task.FromResult(Result.Fallo<DecisionRegistrada>(Error.Validacion("Indique la nueva consecuencia.")))
            : Ejecutar(cmd.Datos, false, ct);

    public async Task<Result<EmisionDeOtp>> Handle(SolicitarOtpDeConsecuencia cmd, CancellationToken ct)
    {
        var r = await Preparar(cmd.Datos, false, ct);
        if (r.EsFallo) return r.Error;
        if (r.Valor.Fila.Terminal || r.Valor.Final != C.Revocacion)
            return Error.Conflicto("No corresponde solicitar un código.");
        return await otp.EmitirAsync(cmd.Datos.Actor, Operacion.RevocarBeca, r.Valor.Huella, ct);
    }

    async Task<Result<DecisionRegistrada>> Ejecutar(DatosConsecuencia d, bool descartar, CancellationToken ct)
    {
        var r = await Preparar(d, descartar, ct);
        if (r.EsFallo) return r.Error;
        var cmd = r.Valor;
        if (!cmd.Fila.Terminal && cmd.Final == C.Revocacion)
        {
            if (string.IsNullOrWhiteSpace(d.Codigo)) return ComprobanteOtpErrors.OtpRequerido;
            if (limite.Excedido(d.Actor)) return OtpErrors.DemasiadasSolicitudes();
            var comprobante = await otp.ValidarAsync(d.Actor, Operacion.RevocarBeca, cmd.Huella, d.Codigo, ct);
            if (comprobante.EsFallo) return comprobante.Error;
            cmd = cmd with { Otp = comprobante.Valor };
        }
        return await sender.Send(cmd, ct);
    }

    async Task<Result<AplicarConsecuencia>> Preparar(DatosConsecuencia d, bool descartar, CancellationToken ct)
    {
        if (d.Actor == Guid.Empty) return Error.AccesoDenegado;
        if (string.IsNullOrWhiteSpace(d.Justificacion)) return ContextoDeDecisionErrors.JustificacionRequerida;
        var f = await repo.Buscar(d.Id, ct);
        if (f == null) return Error.NoEncontrado("Propuesta inexistente.");
        var permiso = await acceso.VerificarAsync(d.Actor, f.ProgramaId, f.PersonaId, ct);
        if (permiso.EsFallo) return permiso.Error;
        var conflicto = await acceso.Conflicto(d.Actor, f.PersonaId, ct);
        if (conflicto.EsFallo) return conflicto.Error;
        if (conflicto.Valor) return Error.AccesoDenegado;
        if (f.Propuesta.Estado != "Pendiente") return Error.Conflicto("La propuesta ya fue decidida.");
        C? final = descartar ? null : d.Nueva ?? f.Propuesta.Consecuencia;
        C[] permitidas = [];
        if (!f.Terminal && d.Nueva != null)
        {
            var config = await programas.Obtener(f.ProgramaId, f.UniversidadId, ct);
            if (config.EsFallo) return config.Error;
            permitidas = DatosConsecuencia.Permitidas(config.Valor);
            if (d.Nueva == f.Propuesta.Consecuencia || !permitidas.Contains(d.Nueva.Value))
                return Error.Validacion("Elija otra consecuencia configurada en el programa.");
        }
        if (!f.Terminal && final is C.Revocacion or C.Suspension)
        {
            var autorizacion = final == C.Revocacion ? revocacion : suspension;
            var autorizado = await autorizacion.VerificarAsync(d.Actor, f.ProgramaId, f.PersonaId, ct);
            if (autorizado.EsFallo) return autorizado.Error;
        }
        return new AplicarConsecuencia(d with
        {
            Motivo = string.IsNullOrWhiteSpace(d.Motivo) ? f.Motivo : d.Motivo.Trim(),
            AccionEsperada = string.IsNullOrWhiteSpace(d.AccionEsperada) ? f.Accion : d.AccionEsperada.Trim(),
            Codigo = null
        }, f, final, permitidas);
    }
}

internal class AplicarConsecuenciaHandler(IBecaRepository becas, IConsecuencias repo, IReloj reloj)
    : IRequestHandler<AplicarConsecuencia, Result<DecisionRegistrada>>
{
    public async Task<Result<DecisionRegistrada>> Handle(AplicarConsecuencia cmd, CancellationToken ct)
    {
        var (d, f, final, permitidas, otp) = cmd;
        var b = await becas.ObtenerPorIdConBloqueoAsync(new(f.BecaId), ct);
        if (b == null) return Error.NoEncontrado("Beca inexistente.");
        var actual = await repo.Bloquear(f.Propuesta.SeguimientoId, d.Id, f.BecaId, ct);
        if (actual == null || actual.Propuesta.Estado != "Pendiente" || actual.Propuesta.Consecuencia != f.Propuesta.Consecuencia ||
            b.ProgramaId.Valor != f.ProgramaId || b.PersonaId.Valor != f.PersonaId || b.UniversidadId.Valor != f.UniversidadId)
            return Error.Conflicto("El caso cambió. Actualice la bandeja.");
        var (s, p) = actual;
        var terminal = b.Estado is EstadoBeca.Concluida or EstadoBeca.Revocada;
        var motivo = terminal ? $"La beca ya está {b.Estado}." : null;
        var contexto = ContextoDeDecision.Crear(d.Actor, "Coordinador", reloj.Ahora, motivo ?? d.Justificacion);
        if (contexto.EsFallo) return contexto.Error;
        var decision = contexto.Valor;
        if (!terminal && b.VersionDeEstado != f.Version) return Error.Conflicto("La beca cambió.");
        var cambia = !terminal && final is C.Suspension or C.Revocacion;
        if (cambia)
        {
            var cambio = final == C.Suspension
                ? b.Suspender(TipoDeSuspension.PorIncumplimientoORevision, d.Motivo,
                    d.AccionEsperada,
                    d.FechaDeRevision, d.RevisionIndefinida ?? d.FechaDeRevision == null, decision)
                : b.Revocar(CausaDeRevocacion.IncumplimientoGrave, d.Motivo, otp!,
                    d.Huella(b.Id.Valor, b.ProgramaId.Valor, b.PersonaId.Valor, b.VersionDeEstado), decision);
            if (cambio.EsFallo)
                return cambio.Error.Codigo == "Beca.TransicionNoPermitida"
                    ? Error.Conflicto(cambio.Error.Mensaje) : cambio.Error;
        }
        var caso = new CasoDeConsecuencia(b.BecarioId.Valor, b.PersonaId.Valor, b.ProgramaId.Valor);
        var resultado = terminal ? s.CerrarConsecuenciaNoAplicable(p, decision)
            : final == null ? s.DescartarConsecuencia(p, decision, caso)
            : d.Nueva is C nueva ? s.AjustarConsecuencia(p, nueva, permitidas, decision, caso)
            : s.ConfirmarConsecuencia(p, decision, caso);
        if (resultado.EsFallo) return resultado.Error;
        if (cambia) await becas.GuardarAsync(b, ct);
        repo.Guardar(s);
        return new DecisionRegistrada(s.Decidida!.Estado, cambia, motivo);
    }
}
