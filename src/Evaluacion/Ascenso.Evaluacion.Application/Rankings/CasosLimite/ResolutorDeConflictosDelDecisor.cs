using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Rankings.CasosLimite;

/// <summary>
/// Obtiene los conflictos del decisor sobre los postulantes implicados en un caso límite (HU-23 FA-4, RD-100):
/// Área 7 para el Coordinador (permanentes, cerrado ante fallo) y los conflictos declarados en el ciclo para la
/// Jefatura del comité.
/// </summary>
public sealed class ResolutorDeConflictosDelDecisor
{
    private readonly IConflictosDelCoordinador _conflictosDelCoordinador;
    private readonly IEvaluacionRepository _evaluaciones;

    public ResolutorDeConflictosDelDecisor(
        IConflictosDelCoordinador conflictosDelCoordinador, IEvaluacionRepository evaluaciones)
    {
        _conflictosDelCoordinador = conflictosDelCoordinador;
        _evaluaciones = evaluaciones;
    }

    public async Task<Result<ConflictosDelDecisor>> Obtener(
        Decisor decisor,
        CicloId cicloId,
        IReadOnlyCollection<PostulanteId> postulantes,
        CancellationToken ct = default)
    {
        var conflictivos = new HashSet<PostulanteId>();

        foreach (var postulante in postulantes.Distinct())
        {
            if (decisor.Rol == RolDecisor.Coordinador)
            {
                var conflicto = await _conflictosDelCoordinador.Obtener(decisor.UsuarioId, postulante, ct);
                if (conflicto.EsFallo)
                    return Error.AccesoDenegado; // fallo cerrado: sin Área 7 no se decide

                if (conflicto.Valor.TieneConflictoCon(postulante))
                    conflictivos.Add(postulante);
            }
            else
            {
                var miembros = await _evaluaciones.MiembrosConConflictoCon(postulante, cicloId, ct);
                if (miembros.Contains(decisor.UsuarioId))
                    conflictivos.Add(postulante);
            }
        }

        return new ConflictosDelDecisor(conflictivos);
    }
}
