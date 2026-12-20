using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Renovaciones;

public record RenovacionesPorEvaluar(Guid Actor) : IConsulta<CasoRenovacion[]>;
public record CasoRenovacion(Guid RenovacionId, Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId,
    string PeriodoActual, string PeriodoSiguiente, Guid PeriodoAcademicoId, decimal? Monto, string? Moneda,
    string ResultadoDeReserva, bool ReservaEfectiva, string? Permanencia, decimal? Promedio, decimal? PromedioMinimo,
    bool? HayConsecuenciaPendiente, string EstadoDeEvaluacion, bool PuedeAprobar, bool PuedeRechazar,
    decimal? UltimoDisponibleInformado, DateTimeOffset? DisponibleConsultadoEn, Hito[] Historial);

public sealed class BandejaRenovaciones(ILecturaRenovaciones lectura, IAccesoRenovaciones acceso,
    IBecaRepository becas, IContextosDeRenovacion contextos, Seguimiento.IConfiguracionDelPrograma programas)
    : IRequestHandler<RenovacionesPorEvaluar, Result<CasoRenovacion[]>>
{
    public async Task<Result<CasoRenovacion[]>> Handle(RenovacionesPorEvaluar cmd, CancellationToken ct)
    {
        var casos = new List<CasoRenovacion>();
        var permisos = new Dictionary<(Guid,Guid),bool>();
        var conflictos = new Dictionary<Guid,bool>();
        var cifras = new Dictionary<Guid,Cifras>();
        var configuraciones = new Dictionary<(Guid,Guid),Domain.Seguimiento.ConfiguracionAcademica?>();
        foreach (var f in await lectura.Pendientes(ct))
        {
            var clave = (f.Programa,f.Persona);
            if (!permisos.ContainsKey(clave))
            {
                var p = await acceso.VerificarVisibilidadAsync(cmd.Actor,f.Programa,f.Persona,ct);
                if (p.EsFallo && p.Error != Error.AccesoDenegado) return p.Error;
                permisos[clave] = p.EsExito;
            }
            if (!permisos[clave]) continue;
            if (!conflictos.ContainsKey(f.Persona))
            {
                var conflicto = await acceso.Conflicto(cmd.Actor,f.Persona,ct);
                if (conflicto.EsFallo) return conflicto.Error;
                conflictos[f.Persona] = conflicto.Valor;
            }
            if (conflictos[f.Persona]) continue;
            var b = await becas.ObtenerPorIdAsync(new(f.BecaId),ct);
            var r = b?.BuscarRenovacion(f.Id);
            if (b == null || r?.Estado != EstadoDeRenovacion.PendienteDeEvaluacion ||
                b.PersonaId.Valor != f.Persona || b.ProgramaId.Valor != f.Programa) continue;
            var contexto = await contextos.ObtenerAsync(b,ct,false);
            if (contexto != null && (contexto.ConflictoDeInteres || contexto.CoordinadorId != cmd.Actor)) continue;
            var origen = (f.Programa,f.Universidad);
            if (!configuraciones.TryGetValue(origen,out var config))
            {
                var c = await programas.Obtener(f.Programa,f.Universidad,ct);
                configuraciones[origen] = config = c.EsExito ? c.Valor : null;
            }
            var minimo = config?.PromedioMinimoDeRenovacion ?? contexto?.PromedioMinimo;
            var e = await lectura.Evaluar(b,contexto,ct);
            var d = DictamenDeRenovacion.Evaluar(b,r,e,minimo ?? -1);
            var habilitada = b.Estado is EstadoBeca.Activa or EstadoBeca.Renovada &&
                r.Periodo > b.PeriodoActual && (contexto == null || contexto.Ventana.PeriodoAcademicoId == r.PeriodoAcademicoId);
            if (!cifras.ContainsKey(f.Programa)) cifras[f.Programa] = await lectura.UltimasCifras(f.Programa,ct);
            var presupuesto = cifras[f.Programa];
            casos.Add(new(r.Id,f.BecaId,b.BecarioId.Valor,f.Persona,f.Programa,b.PeriodoActual.Codigo,r.Periodo.Codigo,
                r.PeriodoAcademicoId,r.Monto?.Monto,r.Monto?.Moneda,r.Resultado.ToString(),r.ReservaId.HasValue,
                e == null ? null : e.CumplePermanencia ? "Cumple" : "NoCumple",e?.Promedio,minimo,e?.HayConsecuenciaPendiente,
                e == null ? "En espera del reporte académico" : minimo == null ? "Sin mínimo configurado" : d.Motivo.ToString(),
                habilitada && !r.LiberacionPendiente && d.Motivo == MotivoDeDictamen.Aprobable,
                habilitada && d.Motivo != MotivoDeDictamen.EvaluacionNoDisponible,
                presupuesto.Disponible,presupuesto.ConsultadoEn,await lectura.Historial(f.BecaId,ct)));
        }
        return casos.ToArray();
    }
}
