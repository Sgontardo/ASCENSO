using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using MediatR;

namespace Ascenso.Evaluacion.Application.ListasDeEspera.Consultas;

/// <summary>
/// Consulta la lista de espera del ciclo para el Coordinador responsable del programa (HU-24 FA-4, RD-46, RD-107).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.EmitirRanking)]
public sealed record ObtenerListaDeEspera(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<ListaDeEsperaDto>>, IConsulta;

public sealed class ObtenerListaDeEsperaHandler : IRequestHandler<ObtenerListaDeEspera, Result<ListaDeEsperaDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ILecturaDeListaDeEspera _lectura;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public ObtenerListaDeEsperaHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ILecturaDeListaDeEspera lectura,
        IUsuarioActual usuario,
        IReloj reloj)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _lectura = lectura;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<ListaDeEsperaDto>> Handle(ObtenerListaDeEspera q, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        // FA-4: solo el Coordinador responsable del programa; se responde 404 sin revelar la lista de otro programa.
        if (!_usuario.ProgramasACargo.Contains(new ProgramaId(q.ProgramaId)))
            return CicloErrors.NoEncontrado;

        var hoy = DateOnly.FromDateTime(_reloj.Ahora.UtcDateTime);
        var lista = await _lectura.Obtener(cicloDePostulacion.Valor.CicloId, hoy, ct);
        return lista is null ? ListaDeEsperaErrors.NoEncontrado : lista;
    }
}
