using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;
namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public record ObtenerMiPermanencia(string Periodo, Guid? BecaId) : IConsulta<MiPermanencia>;
public record MiPermanencia(Guid BecaId, string Periodo, string Resultado, DateTimeOffset EvaluadoEn,
    string OrigenReporte, Incumplimiento[] CondicionesIncumplidas, string? Consecuencia, string? EstadoPropuesta,
    string SiguientePaso);

public sealed class ConsultarPermanencia(ISeguimientos repo, IUsuarioActual usuario)
    : IRequestHandler<ObtenerMiPermanencia, Result<MiPermanencia>>
{
    public async Task<Result<MiPermanencia>> Handle(ObtenerMiPermanencia q, CancellationToken ct)
    {
        if (usuario.PersonaId == Guid.Empty) return Error.AccesoDenegado;
        if (PeriodoAcademico.Crear(q.Periodo).EsFallo) return Error.Validacion("Periodo inválido.");
        var contexto = await repo.Buscar(usuario.PersonaId, q.Periodo, q.BecaId, null, false, ct);
        if (contexto.EsFallo) return contexto.Error;
        var b = contexto.Valor;
        if (b.PersonaId != usuario.PersonaId) return Error.AccesoDenegado;
        var s = b.Seguimiento;
        if (s.EvaluacionVigente is not { } e) return Error.NoEncontrado("Sin evaluación vigente.");
        var paso = e.Resultado == "Cumple" ? "Cumpliste las condiciones de permanencia del periodo."
            : s.EstadoPropuesta == "Pendiente" ? "Tu caso está en revisión por el Coordinador."
            : e.Consecuencia == Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia.LlamadoDeAtencion
                ? "Se registró un llamado de atención. Alcanza los objetivos indicados el próximo periodo."
                : "Consulta el resultado de la revisión administrativa con el Coordinador.";
        return new MiPermanencia(b.BecaId, q.Periodo, e.Resultado, e.EvaluadaEn, s.Vigente!.Origen,
            e.Incumplidas, e.Consecuencia?.ToString(), s.EstadoPropuesta, paso);
    }
}
