using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public record Condicion(string Nombre, int TipoDeDato, bool Obligatoria, bool EsPromedioMinimo = false,
    decimal? Minimo = null, decimal? Maximo = null, bool? ValorEsperado = null,
    [property: System.Text.Json.Serialization.JsonIgnore] string? CampoAcademico = null,
    [property: System.Text.Json.Serialization.JsonIgnore] CicloDeVida.Becas.ConsecuenciaDePermanencia? Consecuencia = null)
{
    internal bool EsPromedio => EsPromedioMinimo || CampoAcademico == "Promedio";
    public bool EsDatoBase => EsPromedio || CampoAcademico is "Aprobadas" or "Reprobadas";
    internal bool Evaluable => CampoAcademico != "Desconocido" && (!EsDatoBase || TipoDeDato == 1)
        && (TipoDeDato != 1 || ((Minimo.HasValue || Maximo.HasValue) && !(Minimo > Maximo)));
}
public record ConfiguracionAcademica(decimal EscalaMinima, decimal EscalaMaxima, Condicion[] Condiciones, Guid CoordinadorId, bool IntercambioDeDatosHabilitado = false, bool ConvenioVigente = false,
    [property: System.Text.Json.Serialization.JsonIgnore] CicloDeVida.Becas.ConsecuenciaDePermanencia? ConsecuenciaPorReporteNoEntregado = null, decimal? PromedioMinimoDeRenovacion = null,
    bool? ExcepcionAConclusionAutomatica = null,
    [property: System.Text.Json.Serialization.JsonIgnore] int? DuracionMaximaDePausaEnDias = null);
public record Certificado(long Version, DatosAcademicos Datos, decimal EscalaMaxima, string Referencia);
public record DatosAcademicos(decimal? Promedio, int? Aprobadas, int? Reprobadas, string? Matricula, Dictionary<string, string> Valores)
{
    public IEnumerable<string> Errores(ConfiguracionAcademica c, ICollection<string> archivos, Certificado? certificado = null)
    {
        var nota = Seguimiento.Promedio.Crear(Promedio, c.EscalaMinima, c.EscalaMaxima);
        if (nota.EsFallo) yield return nota.Error.Mensaje;
        if (Aprobadas is null or < 0) yield return "Aprobadas debe ser entero no negativo.";
        if (Reprobadas is null or < 0) yield return "Reprobadas debe ser entero no negativo.";
        if (!EstadoDeMatricula.Valido(Matricula)) yield return "Matrícula inválida.";
        if (certificado is null)
            foreach (var nombre in new[] { "notas", "inscripcion" })
                if (!archivos.Contains(nombre)) yield return $"Falta constancia {nombre}.";
        foreach (var regla in c.Condiciones.Where(x => !x.EsDatoBase))
        {
            if (certificado?.Datos.Valores.ContainsKey(regla.Nombre) == true) continue;
            var valor = Valores.GetValueOrDefault(regla.Nombre);
            bool hayArchivo = archivos.Contains(regla.Nombre);
            if (!regla.Obligatoria && valor is null && !hayArchivo) continue;
            if (!ValorDeCondicion.Valido(regla.TipoDeDato, valor, hayArchivo))
                yield return $"Falta o es inválida la condición {regla.Nombre} (tipo {regla.TipoDeDato}).";
        }
    }
}

public record ReporteAcademico(Guid Id, int Version, string Estado, DatosAcademicos Datos, Dictionary<string, string> Constancias,
    bool EntregaTardia, DateTimeOffset EntregadoEn, Certificado? Certificacion, decimal EscalaMinima, decimal EscalaMaxima)
{
    public string Origen => Certificacion == null ? "Becario" : "Universidad";
}
public record HechoAcademico(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId, Guid PeriodoAcademicoId,
    string Periodo, Guid ReporteId, int Version, string Origen, decimal Promedio, decimal EscalaMaxima, bool EntregaTardia,
    Guid CoordinadorId, DateOnly FechaLimiteDeEntrega, DateTimeOffset Instante);
public record ReporteAcademicoRecibido(Guid AgregadoId, ContextoDeDecision Decision, HechoAcademico Contenido)
    : EventoDeDominio(Decision.Instante), IEventoConDecision;
public record ReporteAcademicoTardio(Guid AgregadoId, ContextoDeDecision Decision, HechoAcademico Contenido)
    : EventoDeDominio(Decision.Instante), IEventoConDecision;

public sealed partial class SeguimientoAcademico(Guid id, Guid becaId, Guid periodoId, string periodo, DateOnly limite, IEnumerable<ReporteAcademico> anteriores) : RaizDeAgregado
{
    readonly List<ReporteAcademico> versiones = anteriores.ToList();
    public static Result<SeguimientoAcademico> Abrir(Guid beca, Guid periodoId, string periodo, DateOnly limite)
    {
        if (beca == Guid.Empty || periodoId == Guid.Empty || limite == default || PeriodoAcademico.Crear(periodo).EsFallo)
            return Error.Validacion("Se requiere beca, periodo y fecha límite.");
        return new SeguimientoAcademico(Guid.NewGuid(), beca, periodoId, periodo, limite, []);
    }
    public Guid Id => id;
    public DateOnly Limite => limite;
    public IReadOnlyList<ReporteAcademico> Reportes => versiones.AsReadOnly();
    public ReporteAcademico? Vigente => versiones.SingleOrDefault(x => x.Estado != "Reemplazado");

    public Result Recibir(DatosAcademicos datos, ConfiguracionAcademica config, Dictionary<string, string> archivos,
        Guid? corregir, Certificado? certificado, DateOnly hoy, ContextoDeDecision decision, Guid becario, Guid persona, Guid programa)
    {
        if (archivos.Values.Any(r => !ReferenciaDeArchivo.Valida(r))) return Error.Validacion("Referencia de archivo inválida.");
        var previo = Vigente;
        var correccionAutorizada = decision.Rol == "Coordinador" && decision.ActorId == config.CoordinadorId &&
            PuedeReemplazarse && previo?.Certificacion == null && certificado == null;
        if (previo?.Estado == "Evaluado" && !correccionAutorizada) return new Error("Seguimiento.Evaluado", "Solicite la corrección al Coordinador.");
        if (previo?.Id != corregir) return new Error("Concurrencia.Conflicto", "Verifique la versión vigente.");
        if (certificado is { Datos: var d })
        {
            if (datos.Promedio != null || datos.Aprobadas != null || datos.Reprobadas != null ||
                (d.Matricula != null && datos.Matricula != null) || (d.Matricula == null && datos.Matricula == "Inscrito") ||
                archivos.ContainsKey("notas") || archivos.ContainsKey("inscripcion") ||
                d.Valores.Keys.Any(k => datos.Valores.ContainsKey(k) || archivos.ContainsKey(k)))
                return Error.Validacion("Solo puede completar los campos pendientes del certificado.");
            datos = d with { Matricula = d.Matricula ?? datos.Matricula, Valores = d.Valores.Concat(datos.Valores).ToDictionary() };
        }
        var errores = datos.Errores(config, archivos.Keys, certificado).ToArray();
        if (errores.Length > 0) return Error.Validacion(string.Join(" ", errores));
        if (correccionAutorizada) CerrarPropuesta();
        if (previo != null) versiones[versiones.IndexOf(previo)] = previo with { Estado = "Reemplazado" };
        var tarde = previo?.EntregaTardia ?? hoy > limite;
        // HU-51 mantiene la escala de los certificados legados cuya matrícula faltaba.
        var normalizar = certificado?.Datos.Matricula != null;
        if (normalizar)
            datos = datos with { Promedio = Seguimiento.Promedio.Crear(datos.Promedio, config.EscalaMinima, config.EscalaMaxima).Valor.NormalizarA20() };
        var nuevo = new ReporteAcademico(Guid.NewGuid(), versiones.Count + 1, "Recibido", datos, archivos, tarde, decision.Instante,
            certificado, normalizar ? 0 : config.EscalaMinima, normalizar ? 20 : config.EscalaMaxima);
        versiones.Add(nuevo);
        var hecho = new HechoAcademico(becaId, becario, persona, programa, periodoId, periodo, nuevo.Id, nuevo.Version,
            certificado == null ? "Becario" : "Universidad", datos.Promedio!.Value, nuevo.EscalaMaxima, tarde, config.CoordinadorId, limite, decision.Instante);
        Registrar(new ReporteAcademicoRecibido(id, decision, hecho));
        if (tarde && previo == null) Registrar(new ReporteAcademicoTardio(id, decision, hecho));
        return Result.Exito();
    }
}
