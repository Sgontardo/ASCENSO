using Ascenso.GestionDeBecas.Domain.Comun;
namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public record EstatusAcademicoNormalizado(Certificado Original)
{
    public bool Valido => Original is { Version: > 0, Referencia.Length: <= 1024, Datos: { Aprobadas: >= 0, Reprobadas: >= 0, Valores: not null } d }
        && !string.IsNullOrWhiteSpace(Original.Referencia) && EstadoDeMatricula.Valido(d.Matricula)
        && !Promedio.Crear(d.Promedio, 0, Original.EscalaMaxima).EsFallo;
    public decimal Nota => Promedio.Crear(Original.Datos.Promedio, 0, Original.EscalaMaxima).Valor.NormalizarA20();
}

public static class ResolutorDeReporteVigente
{
    public static bool Difieren(ReporteAcademico previo, DatosAcademicos datos)
    {
        var p = previo.Datos;
        return Promedio.Crear(p.Promedio, previo.EscalaMinima, previo.EscalaMaxima).Valor.NormalizarA20() != datos.Promedio
            || p.Aprobadas != datos.Aprobadas || p.Reprobadas != datos.Reprobadas || p.Matricula != datos.Matricula
            || p.Valores.Any(x => datos.Valores.TryGetValue(x.Key, out var v) && v != x.Value);
    }
}

public record HechoUniversitario(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId, Guid UniversidadId,
    Guid PeriodoAcademicoId, string Periodo, Guid CoordinadorId, DateTimeOffset Instante, string[] Pendientes,
    decimal? Promedio, string Origen = "Universidad");
public record EventoUniversitario(Guid AgregadoId, ContextoDeDecision Decision, HechoUniversitario Contenido)
    : EventoDeDominio(Decision.Instante), IEventoConDecision;
public record ReporteAcademicoCertificadoPorUniversidad(Guid AgregadoId, ContextoDeDecision Decision, HechoUniversitario Contenido)
    : EventoUniversitario(AgregadoId, Decision, Contenido);
public record DiscrepanciaDeReporteDetectada(Guid AgregadoId, ContextoDeDecision Decision, HechoUniversitario Contenido)
    : EventoUniversitario(AgregadoId, Decision, Contenido);
public record RetiroUniversitarioInformado(Guid AgregadoId, ContextoDeDecision Decision, HechoUniversitario Contenido)
    : EventoUniversitario(AgregadoId, Decision, Contenido);
public record ConsultaAUniversidadFallida(Guid AgregadoId, ContextoDeDecision Decision, HechoUniversitario Contenido)
    : EventoUniversitario(AgregadoId, Decision, Contenido);
public record BecarioNoReconocidoPorUniversidad(Guid AgregadoId, ContextoDeDecision Decision, HechoUniversitario Contenido)
    : EventoUniversitario(AgregadoId, Decision, Contenido);
public record DatosAcademicosInvalidosRecibidos(Guid AgregadoId, ContextoDeDecision Decision, HechoUniversitario Contenido)
    : EventoUniversitario(AgregadoId, Decision, Contenido);

public sealed partial class SeguimientoAcademico
{
    public bool Discrepancia { get; private set; }
    public void RegistrarRetiroInformado(ContextoDeDecision d, HechoUniversitario h) =>
        Registrar(new RetiroUniversitarioInformado(Id, d, h));

    public void Incidencia(EventoUniversitario evento) => Registrar(evento);

    public Result RecibirReporteCertificado(EstatusAcademicoNormalizado e, ConfiguracionAcademica c,
        ContextoDeDecision d, Guid becario, Guid persona, Guid programa, Guid universidad)
    {
        var cert = e.Original;
        if (!e.Valido || c.EscalaMinima != 0 || cert.EscalaMaxima != c.EscalaMaxima)
            return Error.Validacion("Certificado inválido.");
        var previo = Vigente;
        if (previo?.Certificacion?.Version >= cert.Version) return Result.Exito();
        if (!PuedeReemplazarse) return Error.Conflicto("Seguimiento evaluado.");
        var datos = cert.Datos with { Promedio = e.Nota };
        var reglas = c.Condiciones.Where(x => !x.EsDatoBase).ToArray();
        foreach (var regla in reglas)
            if (datos.Valores.TryGetValue(regla.Nombre, out var valor) &&
                !(regla.TipoDeDato == 3 ? ReferenciaDeArchivo.Valida(valor) : ValorDeCondicion.Valido(regla.TipoDeDato, valor, false)))
                return Error.Validacion("Condición inválida.");
        var faltan = reglas.Where(x => x.Obligatoria && !datos.Valores.ContainsKey(x.Nombre)).Select(x => x.Nombre).ToArray();
        CerrarPropuesta();
        var manual = versiones.LastOrDefault(x => x.Certificacion == null);
        Discrepancia = manual != null && ResolutorDeReporteVigente.Difieren(manual, datos);
        if (previo != null) versiones[versiones.IndexOf(previo)] = previo with { Estado = "Reemplazado" };
        versiones.Add(new(Guid.NewGuid(), versiones.Count + 1, faltan.Length == 0 ? "Recibido" : "Pendiente", datos, new(), false, d.Instante, cert, 0, 20));
        var h = new HechoUniversitario(becaId, becario, persona, programa, universidad, periodoId, periodo, c.CoordinadorId, d.Instante, faltan, e.Nota);
        Registrar(new ReporteAcademicoCertificadoPorUniversidad(Id, d, h));
        if (Discrepancia) Registrar(new DiscrepanciaDeReporteDetectada(Id, d, h));
        if (datos.Matricula == "Retirado") RegistrarRetiroInformado(d, h);
        return Result.Exito();
    }
}
