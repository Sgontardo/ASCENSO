using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;
namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public record IncumplimientosPorDecidir(Guid Actor) : IConsulta<IncumplimientoPendiente[]>;
public record IncumplimientoPendiente(Guid Id, Guid SeguimientoId, Guid BecaId, Guid BecarioId, Guid ProgramaId,
    string Origen, DateTimeOffset PropuestaEn, string Consecuencia, string Motivo, string AccionEsperada,
    string[] Permitidas, DetalleIncumplimiento Detalle);

public class IncumplimientosHandler(IIncumplimientos consultas, IAccesoConsecuencias acceso, IConfiguracionDelPrograma programas)
    : IRequestHandler<IncumplimientosPorDecidir, Result<IncumplimientoPendiente[]>>
{
    public async Task<Result<IncumplimientoPendiente[]>> Handle(IncumplimientosPorDecidir solicitud, CancellationToken ct)
    {
        var casos = new List<IncumplimientoPendiente>();
        var conflictos = new Dictionary<Guid, bool>();
        var permisos = new Dictionary<(Guid, Guid), bool>();
        var opciones = new Dictionary<(Guid, Guid), string[]>();
        foreach (var f in await consultas.Pendientes(ct))
        {
            var alcance = (f.ProgramaId, f.PersonaId);
            if (!permisos.ContainsKey(alcance))
            {
                var permiso = await acceso.VerificarVisibilidadAsync(solicitud.Actor, f.ProgramaId, f.PersonaId, ct);
                if (permiso.EsFallo && permiso.Error != Error.AccesoDenegado) return permiso.Error;
                permisos[alcance] = permiso.EsExito;
            }
            if (!permisos[alcance]) continue;
            if (!conflictos.ContainsKey(f.PersonaId))
            {
                var conflicto = await acceso.Conflicto(solicitud.Actor, f.PersonaId, ct);
                if (conflicto.EsFallo) return conflicto.Error;
                conflictos[f.PersonaId] = conflicto.Valor;
            }
            if (conflictos[f.PersonaId]) continue;
            var clave = (f.ProgramaId, f.UniversidadId);
            if (!opciones.ContainsKey(clave))
            {
                var config = await programas.Obtener(f.ProgramaId, f.UniversidadId, ct);
                if (config.EsFallo) return config.Error;
                opciones[clave] = DatosConsecuencia.Permitidas(config.Valor).Select(c => c.ToString()).ToArray();
            }
            var detalle = await consultas.Detalle(f, ct);
            var p = f.Propuesta;
            if (detalle != null) casos.Add(new(p.Id, p.SeguimientoId, f.BecaId, f.BecarioId, f.ProgramaId, p.Origen,
                p.PropuestaEn, p.Consecuencia.ToString(), f.Motivo, f.Accion, opciones[clave], detalle));
        }
        return casos.ToArray();
    }
}
