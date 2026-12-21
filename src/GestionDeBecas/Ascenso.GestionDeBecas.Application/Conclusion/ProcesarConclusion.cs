using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Application.Conclusion;

public interface IConsultaDeDesembolsosPendientes
{
    // null indica que no existe una respuesta financiera autoritativa.
    Task<bool?> HayProgramados(Guid becaId, Guid periodoId, CancellationToken ct);
}

public interface IFinDePeriodo
{
    Task<DateOnly?> Obtener(Guid periodoId, CancellationToken ct);
}

public interface IAvanceDeConclusion
{
    Task<DateOnly?> Primero(Beca beca, string proceso, CancellationToken ct);
    void Registrar(Beca beca, string proceso, DateOnly dia, DateTimeOffset instante,
        Guid? coordinador = null, bool? excepcion = null, DateOnly? vence = null);
}

public sealed class PoliticaDeGracia(int dias)
{
    public int Dias { get; } = dias >= 0 ? dias : throw new ArgumentOutOfRangeException(nameof(dias));
    public bool Permite(bool? pagos, DateOnly? inicio, DateOnly hoy) =>
        pagos == false || pagos == true && (Dias == 0 || inicio?.AddDays(Dias) <= hoy);
}

public sealed class ProcesarConclusion(IBecaRepository repo, IUnidadDeTrabajo unidad, IReloj reloj,
    TimeZoneInfo zona, IFinDePeriodo calendario, IConsultaDeDesembolsosPendientes pagos,
    IContextosDeRenovacion contextos, IConfiguracionDelPrograma programas,
    PoliticaDeGracia gracia, IAvanceDeConclusion avance)
{
    public async Task Ejecutar(Guid id, bool fin, CancellationToken ct)
    {
        var previa = await repo.ObtenerPorIdAsync(new BecaId(id), ct);
        if (previa == null || previa.Estado.EsFinal()) return;
        var ahora = reloj.Ahora;
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(ahora, zona).DateTime);
        bool? programados = null;
        bool? excepcion = null;
        Guid? responsable = null;
        if (fin)
        {
            var fecha = await calendario.Obtener(previa.PeriodoAcademicoId, ct);
            if (fecha == null || fecha >= hoy) return;
            if (previa.Estado != EstadoBeca.Suspendida)
            {
                if (previa.CausaPosible(ahora) == null) return;
                programados = await pagos.HayProgramados(id, previa.PeriodoAcademicoId, ct);
                if (programados == null) return;
            }
        }
        else
        {
            var contexto = await contextos.ObtenerAsync(previa, ct, false);
            if (contexto == null || contexto.Ventana.Hasta >= ahora || previa.Cierre != null ||
                previa.PeriodosCubiertos >= previa.DuracionEnPeriodos) return;
            var cfg = await programas.Obtener(previa.ProgramaId.Valor, previa.UniversidadId.Valor, ct);
            if (cfg.EsFallo || cfg.Valor.ExcepcionAConclusionAutomatica == null) return;
            excepcion = cfg.Valor.ExcepcionAConclusionAutomatica;
            responsable = cfg.Valor.CoordinadorId;
        }

        await unidad.IniciarTransaccionAsync(ct);
        try
        {
            var b = await repo.ObtenerPorIdConBloqueoAsync(previa.Id, ct);
            if (b == null || b.PeriodoAcademicoId != previa.PeriodoAcademicoId ||
                b.VersionDeEstado != previa.VersionDeEstado) return;
            ContextoDeDecision Sistema(string motivo) => ContextoDeDecision.Crear(id, "Sistema", ahora, motivo).Valor;
            if (!fin)
            {
                var contexto = await contextos.ObtenerAsync(b, ct);
                if (contexto == null || contexto.Ventana.Hasta >= ahora || contexto.CoordinadorId != responsable ||
                    b.MarcarSinSolicitud(contexto.Ventana.PeriodoAcademicoId, Sistema("Sin solicitud de renovación")).EsFallo) return;
                avance.Registrar(b, "Cierre", hoy, ahora, responsable, excepcion);
            }
            else if (b.Estado == EstadoBeca.Suspendida)
            {
                if (await avance.Primero(b, "Suspendida", ct) != null) return;
                var contexto = await contextos.ObtenerAsync(b, ct);
                avance.Registrar(b, "Suspendida", hoy, ahora, contexto?.CoordinadorId);
                await unidad.ConfirmarAsync(ct);
                return;
            }
            else
            {
                if (b.CausaPosible(ahora) is not { } causa) return;
                var inicio = await avance.Primero(b, "Gracia", ct);
                if (programados == true && inicio == null && gracia.Dias > 0)
                {
                    inicio = hoy;
                    avance.Registrar(b, "Gracia", hoy, ahora, vence: hoy.AddDays(gracia.Dias));
                }
                if (gracia.Permite(programados, inicio, hoy))
                {
                    var resultado = b.Concluir(causa, Sistema(causa.ToString()));
                    if (resultado.EsFallo) throw new InvalidOperationException(resultado.Error.Codigo);
                    avance.Registrar(b, "Conclusion", hoy, ahora);
                }
                else
                {
                    await unidad.ConfirmarAsync(ct);
                    return;
                }
            }
            await repo.GuardarAsync(b, ct);
            await unidad.ConfirmarAsync(ct);
        }
        finally { await unidad.RevertirAsync(CancellationToken.None); }
    }
}
