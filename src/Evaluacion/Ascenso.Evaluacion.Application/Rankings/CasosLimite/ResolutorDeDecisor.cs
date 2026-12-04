using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Rankings.CasosLimite;

/// <summary>
/// Resuelve quién decide sobre un ranking o un caso límite (HU-23 CA-23.5, RD-99): el Coordinador responsable del
/// programa o el miembro activo designado como Jefatura del comité. Cualquier otro caso recibe acceso denegado.
/// </summary>
public sealed class ResolutorDeDecisor
{
    public const string RolCoordinador = "Coordinador";
    public const string RolMiembroDelComite = "MiembroDelComite";

    private readonly IUsuarioActual _usuario;
    private readonly IComiteEvaluadorRepository _comites;

    public ResolutorDeDecisor(IUsuarioActual usuario, IComiteEvaluadorRepository comites)
    {
        _usuario = usuario;
        _comites = comites;
    }

    public async Task<Result<Decisor>> Desde(ProgramaId programaId, CancellationToken ct = default)
    {
        if (string.Equals(_usuario.Rol, RolCoordinador, StringComparison.Ordinal))
        {
            return _usuario.ProgramasACargo.Contains(programaId)
                ? new Decisor(_usuario.Id, RolDecisor.Coordinador)
                : Error.AccesoDenegado;
        }

        if (string.Equals(_usuario.Rol, RolMiembroDelComite, StringComparison.Ordinal))
        {
            var comite = await _comites.ObtenerDelPrograma(programaId, ct);
            return comite is not null && comite.EsMiembroActivo(_usuario.Id) && comite.EsJefatura(_usuario.Id)
                ? new Decisor(_usuario.Id, RolDecisor.JefaturaDelComite)
                : Error.AccesoDenegado;
        }

        return Error.AccesoDenegado;
    }
}
