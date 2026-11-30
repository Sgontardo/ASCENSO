using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Ciclos;

public enum EstadoCiclo
{
    Programado = 1,
    Abierto = 2,
    Cerrado = 3
}

public sealed record CicloDePostulacionPublicado(Guid EventoId, Guid CicloId, Guid ProgramaId, DateTimeOffset OcurridoEn) : IEventoDeDominio;
public sealed record CicloDePostulacionModificado(Guid EventoId, Guid CicloId, DateTimeOffset OcurridoEn) : IEventoDeDominio;
public sealed record CicloDePostulacionAbierto(Guid EventoId, Guid CicloId, DateTimeOffset OcurridoEn) : IEventoDeDominio;
public sealed record CicloDePostulacionCerrado(Guid EventoId, Guid CicloId, Guid ProgramaId, DateTimeOffset OcurridoEn) : IEventoDeDominio;

public sealed class CicloPostulacion : RaizDeAgregado<Guid>
{
    public Guid ProgramaId { get; private set; }
    public string PeriodoAcademico { get; private set; } = string.Empty;
    public VentanaCiclo Ventana { get; private set; } = default!;
    public Cupo Cupo { get; private set; } = default!;
    public CriteriosAdicionales Criterios { get; private set; } = default!;
    public IReadOnlyList<DocumentoRequerido> Documentos { get; private set; } = Array.Empty<DocumentoRequerido>();
    public ElegibilidadHeredada Elegibilidad { get; private set; } = default!;
    public EstadoCiclo Estado { get; private set; }

    private CicloPostulacion() { }

    public static Result<CicloPostulacion> Publicar(
        Guid programaId,
        string estadoPrograma,
        string periodoAcademico,
        VentanaCiclo ventana,
        Cupo cupo,
        CriteriosAdicionales criterios,
        IReadOnlyList<DocumentoRequerido> documentos,
        ElegibilidadHeredada elegibilidad,
        DateTimeOffset ahora,
        bool aperturaInmediata = false)
    {
        if (!string.Equals(estadoPrograma, "Vigente", StringComparison.OrdinalIgnoreCase))
            return Error.ReglaDeNegocio("Ciclo.ProgramaNoVigente", $"El programa está en estado {estadoPrograma} y no permite publicar ciclos.");

        var validacionDocs = ValidarDocumentos(documentos);
        if (validacionDocs.EsFallido)
            return Result.Fallo<CicloPostulacion>(validacionDocs.Error);

        var ciclo = new CicloPostulacion
        {
            Id = Guid.NewGuid(),
            ProgramaId = programaId,
            PeriodoAcademico = periodoAcademico,
            Ventana = ventana,
            Cupo = cupo,
            Criterios = criterios,
            Documentos = documentos.ToArray(),
            Elegibilidad = elegibilidad,
            Estado = aperturaInmediata ? EstadoCiclo.Abierto : EstadoCiclo.Programado
        };

        ciclo.AgregarEvento(new CicloDePostulacionPublicado(Guid.NewGuid(), ciclo.Id, programaId, ahora));
        if (aperturaInmediata)
            ciclo.AgregarEvento(new CicloDePostulacionAbierto(Guid.NewGuid(), ciclo.Id, ahora));

        return ciclo;
    }

    public Result Modificar(
        VentanaCiclo ventana,
        Cupo cupo,
        CriteriosAdicionales criterios,
        IReadOnlyList<DocumentoRequerido> documentos,
        DateTimeOffset ahora)
    {
        if (Estado != EstadoCiclo.Programado)
            return Result.Fallo(Error.ReglaDeNegocio("Ciclo.NoEditable", "Solo se puede editar un ciclo en estado Programado."));

        var validacionDocs = ValidarDocumentos(documentos);
        if (validacionDocs.EsFallido)
            return validacionDocs;

        Ventana = ventana;
        Cupo = cupo;
        Criterios = criterios;
        Documentos = documentos.ToArray();

        AgregarEvento(new CicloDePostulacionModificado(Guid.NewGuid(), Id, ahora));
        return Result.Exito();
    }

    public void Abrir(DateTimeOffset ahora)
    {
        if (Estado != EstadoCiclo.Programado)
            return;

        Estado = EstadoCiclo.Abierto;
        AgregarEvento(new CicloDePostulacionAbierto(Guid.NewGuid(), Id, ahora));
    }

    public void Cerrar(DateTimeOffset ahora)
    {
        if (Estado != EstadoCiclo.Abierto)
            return;

        Estado = EstadoCiclo.Cerrado;
        AgregarEvento(new CicloDePostulacionCerrado(Guid.NewGuid(), Id, ProgramaId, ahora));
    }

    public bool AdmiteEnvio(DateTimeOffset ahora) => Ventana.AdmiteEnvio(ahora);

    private static Result ValidarDocumentos(IReadOnlyList<DocumentoRequerido> documentos)
    {
        if (documentos.Count == 0 || !documentos.Any(d => d.Obligatorio))
            return Result.Fallo(Error.Validacion("Ciclo.SinDocumentoObligatorio", "Debe haber al menos un documento obligatorio."));

        var repetidos = documentos
            .GroupBy(d => d.TipoDocumento.Trim(), StringComparer.OrdinalIgnoreCase)
            .Any(g => g.Count() > 1);

        if (repetidos)
            return Result.Fallo(Error.Validacion("Ciclo.TipoDocumentoRepetido", "No puede haber tipos de documento repetidos."));

        return Result.Exito();
    }
}

public static class PoliticaVentanaSinSuperposicion
{
    public static Result Validar(VentanaCiclo nueva, IEnumerable<(Guid CicloId, VentanaCiclo Ventana)> existentes)
    {
        foreach (var (cicloId, ventana) in existentes)
        {
            if (nueva.SeSuperponeCon(ventana))
                return Result.Fallo(Error.ReglaDeNegocio("Ciclo.VentanaSuperpuesta", $"La ventana se superpone con el ciclo existente {cicloId}."));
        }

        return Result.Exito();
    }
}
