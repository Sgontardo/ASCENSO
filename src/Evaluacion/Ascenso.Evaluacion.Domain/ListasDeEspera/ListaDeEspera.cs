using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Domain.ListasDeEspera;

/// <summary>
/// Lista de espera del ciclo (agregado core, identidad 1:1 con <see cref="CicloId"/>; HU-24).
/// Se conforma al emitirse el ranking con las postulaciones elegibles bajo la línea de corte, en posiciones
/// <c>1, 2, 3…</c>, sin alterar su estado <c>En evaluación</c> (RD-102). Al liberarse cupo propone la primera
/// entrada <c>EnEspera</c> cuyo monto cabe, sin emitir oferta ni autoasignar (RD-103, D-06).
/// </summary>
public sealed class ListaDeEspera : RaizDeAgregado
{
    private readonly List<EntradaDeListaDeEspera> _entradas = new();

    private ListaDeEspera() { } // EF Core

    private ListaDeEspera(
        CicloId cicloId, ProgramaId programaId, VigenciaDeListaDeEspera vigencia, DateTimeOffset conformadaEn)
    {
        CicloId = cicloId;
        ProgramaId = programaId;
        Vigencia = vigencia;
        ConformadaEn = conformadaEn;
    }

    public CicloId CicloId { get; private set; }
    public ProgramaId ProgramaId { get; private set; }
    public VigenciaDeListaDeEspera Vigencia { get; private set; } = null!;
    public bool EstaCerrada { get; private set; }
    public DateTimeOffset ConformadaEn { get; private set; }
    public DateTimeOffset? CerradaEn { get; private set; }

    /// <summary>Entradas de la lista en el orden de su posición, incluidas las ya <c>Llamada</c> (RD-104).</summary>
    public IReadOnlyList<EntradaDeListaDeEspera> Entradas => _entradas.AsReadOnly();

    /// <summary>
    /// Conforma la lista del ciclo con las postulaciones bajo la línea de corte, reenumeradas <c>1..K</c>, y registra
    /// <see cref="ListaDeEsperaConformada"/> con el detalle y la vigencia para CA-24.6 (RD-102). Exige un ranking
    /// Emitido con vigencia.
    /// </summary>
    public static Result<ListaDeEspera> Conformar(Ranking rankingEmitido, DateTimeOffset ahora)
    {
        if (rankingEmitido.Estado != EstadoRanking.Emitido || rankingEmitido.VigenciaListaDeEspera is null)
            return ListaDeEsperaErrors.RankingNoEmitido;

        var lista = new ListaDeEspera(
            rankingEmitido.CicloId, rankingEmitido.ProgramaId, rankingEmitido.VigenciaListaDeEspera, ahora);

        foreach (var posicion in rankingEmitido.ParaListaDeEspera.OrderBy(p => p.Posicion))
        {
            lista._entradas.Add(new EntradaDeListaDeEspera(
                posicion.PostulacionId,
                posicion.PostulanteId,
                posicion.NombreDelPostulante,
                lista._entradas.Count + 1,
                posicion.PuntajeConsolidado,
                posicion.MontoEstimado));
        }

        lista.Registrar(new ListaDeEsperaConformada(
            lista.CicloId,
            lista.ProgramaId,
            lista.Vigencia.Hasta,
            lista._entradas.Select(e => e.Resumir()).ToList(),
            ahora));

        return lista;
    }

    /// <summary>
    /// Propone la primera entrada <c>EnEspera</c>, por posición ascendente, cuyo monto estimado cabe en el
    /// presupuesto liberado (CA-24.3, CA-24.4). No vuelve a proponer una entrada <c>Propuesta</c> ni la salta
    /// (CA-24.5, FA-5). Si la lista está cerrada o vencida no propone ni registra eventos (FA-3); sin entradas
    /// <c>EnEspera</c> registra <see cref="CupoReintegradoPorListaVacia"/> (FA-1); si ninguna cabe registra
    /// <see cref="PresupuestoLiberadoInsuficienteParaListaDeEspera"/> con ambos montos (FA-2).
    /// </summary>
    public (ResultadoDePropuesta Resultado, EntradaDeListaDeEspera? Entrada) ProponerSiguiente(
        Dinero montoLiberado, MotivoDeLiberacionDeCupo motivo, DateTimeOffset ahora)
    {
        if (EstaCerrada || Vigencia.Vencio(DateOnly.FromDateTime(ahora.UtcDateTime)))
            return (ResultadoDePropuesta.ListaVencidaOCerrada, null);

        var enEspera = _entradas
            .Where(e => e.Estado == EstadoDeEntradaEnListaDeEspera.EnEspera)
            .OrderBy(e => e.Posicion)
            .ToList();

        if (enEspera.Count == 0)
        {
            Registrar(new CupoReintegradoPorListaVacia(
                CicloId, ProgramaId, montoLiberado.Valor, motivo, ahora));
            return (ResultadoDePropuesta.ListaVacia, null);
        }

        var elegida = enEspera.FirstOrDefault(e => e.MontoEstimado.CabeEn(montoLiberado));
        if (elegida is null)
        {
            var primera = enEspera[0];
            Registrar(new PresupuestoLiberadoInsuficienteParaListaDeEspera(
                CicloId,
                ProgramaId,
                montoLiberado.Valor,
                primera.PostulacionId,
                primera.MontoEstimado.Valor,
                motivo,
                ahora));
            return (ResultadoDePropuesta.PresupuestoInsuficiente, null);
        }

        elegida.Proponer(ahora, montoLiberado);
        Registrar(new PostulanteDeListaDeEsperaPropuesto(
            CicloId,
            ProgramaId,
            elegida.PostulacionId,
            elegida.PostulanteId,
            elegida.NombreDelPostulante,
            elegida.Posicion,
            elegida.PuntajeConsolidado.Valor,
            elegida.MontoEstimado.Valor,
            montoLiberado.Valor,
            motivo,
            ahora));

        return (ResultadoDePropuesta.PropuestaEmitida, elegida);
    }

    /// <summary>
    /// Pasa a <c>Llamada</c> la entrada de la postulación al recibirse <c>OfertaEmitida</c>, conservando intactas las
    /// posiciones y el orden relativo de las demás (RD-104). Si la postulación no está en la lista o ya era
    /// <c>Llamada</c>, termina sin error y devuelve <c>false</c>.
    /// </summary>
    public bool RegistrarOfertaEmitida(PostulacionId postulacionId, DateTimeOffset ahora)
    {
        var entrada = _entradas.SingleOrDefault(e => e.PostulacionId == postulacionId);
        if (entrada is null || entrada.Estado == EstadoDeEntradaEnListaDeEspera.Llamada)
            return false;

        entrada.MarcarLlamada(ahora);
        return true;
    }
}
