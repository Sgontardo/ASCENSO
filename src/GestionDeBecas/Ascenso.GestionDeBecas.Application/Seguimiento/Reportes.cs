using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;
namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public record ProcesarPeriodoDeReporteAbierto(Guid EventoId, Guid PeriodoAcademicoId, string Periodo, DateOnly FechaLimiteDeEntrega, Guid? ProgramaId) : IComando;
public record ContextoReporte(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId, Guid UniversidadId, Guid PeriodoId,
    SeguimientoAcademico Seguimiento, Certificado? Certificado);
public interface ISeguimientos
{
    Task<bool> Procesado(Guid evento, CancellationToken ct);
    Task<Result> Abrir(ProcesarPeriodoDeReporteAbierto e, CancellationToken ct);
    Task<Result<ContextoReporte>> Buscar(Guid persona, string periodo, Guid? beca, Guid? reporte, bool bloquear, CancellationToken ct);
    Task Guardar(SeguimientoAcademico seguimiento, CancellationToken ct);
}
public interface IUsuarioActual { Guid PersonaId { get; } }
public interface IConfiguracionDelPrograma { Task<Result<ConfiguracionAcademica>> Obtener(Guid programa, Guid universidad, CancellationToken ct); }
public interface IAlmacenDeArchivos
{
    Task Subir(string ruta, Constancia archivo, CancellationToken ct);
    Task Compensar();
}
public record Constancia(string Campo, string Nombre, string Mime, byte[] Bytes)
{
    public bool Valida() => Bytes.Length is > 0 and <= 10485760 && Path.GetExtension(Nombre).ToLowerInvariant() switch
    {
        ".pdf" => Mime == "application/pdf" && Bytes.AsSpan().StartsWith("%PDF-"u8),
        ".jpeg" or ".jpg" => Mime == "image/jpeg" && Bytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 }),
        ".png" => Mime == "image/png" && Bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        _ => false
    };
}
public sealed class AbrirPeriodo(ISeguimientos repo, IConsultaDePeriodos calendario) : IRequestHandler<ProcesarPeriodoDeReporteAbierto, Result>
{
    public async Task<Result> Handle(ProcesarPeriodoDeReporteAbierto e, CancellationToken ct)
    {
        if (e.EventoId == Guid.Empty || e.PeriodoAcademicoId == Guid.Empty || e.ProgramaId == Guid.Empty ||
           e.FechaLimiteDeEntrega == default || PeriodoAcademico.Crear(e.Periodo).EsFallo) return Error.Validacion("Apertura inválida.");
        if (await repo.Procesado(e.EventoId, ct)) return Result.Exito();
        var p = await calendario.ObtenerPorIdAsync(e.PeriodoAcademicoId, ct);
        if (p.EsFallo) return p.Error;
        if (p.Valor.Codigo != e.Periodo) return Error.Validacion("El código no corresponde al periodo.");
        return await repo.Abrir(e, ct);
    }
}

public record ObtenerFormulario(string Periodo, Guid? BecaId) : IConsulta<Formulario>;
public record Formulario(Guid BecaId, string Periodo, DateOnly FechaLimiteDeEntrega, decimal EscalaMinima, decimal EscalaMaxima,
    Condicion[] Condiciones, DatosAcademicos? Certificado, bool RequiereMatricula, Guid? ReporteId, DatosAcademicos? Vigente, bool PuedeCorregir);
public record EntregarReporteAcademico(string Periodo, Guid? BecaId, DatosAcademicos Datos, Constancia[] Archivos, Guid? Corregir = null) : IComando<Acuse>;
public record Acuse(Guid ReporteId, int Version, bool EntregaTardia, string Estado);

public sealed class Reportes(ISeguimientos repo, IUsuarioActual usuario, IConfiguracionDelPrograma programas,
    IAlmacenDeArchivos almacen, IReloj reloj, TimeZoneInfo? zonaHoraria = null) :
    IRequestHandler<ObtenerFormulario, Result<Formulario>>, IRequestHandler<EntregarReporteAcademico, Result<Acuse>>
{
    async Task<Result<(ContextoReporte, ConfiguracionAcademica)>> Resolver(string periodo, Guid? beca, Guid? reporte, bool escritura, CancellationToken ct)
    {
        if (usuario.PersonaId == Guid.Empty) return Error.AccesoDenegado;
        if (PeriodoAcademico.Crear(periodo).EsFallo) return Error.Validacion("Periodo inválido.");
        var encontrado = await repo.Buscar(usuario.PersonaId, periodo, beca, reporte, escritura, ct);
        if (encontrado.EsFallo) return encontrado.Error;
        var b = encontrado.Valor;
        if (b.PersonaId != usuario.PersonaId) return Error.AccesoDenegado;
        var c = await programas.Obtener(b.ProgramaId, b.UniversidadId, ct);
        if (c.EsFallo) return c.Error;
        if (b.Certificado != null && b.Certificado.EscalaMaxima != c.Valor.EscalaMaxima)
            return new Error("Seguimiento.Dependencia", "Escalas incompatibles.");
        return (b, c.Valor);
    }
    public async Task<Result<Formulario>> Handle(ObtenerFormulario q, CancellationToken ct)
    {
        var r = await Resolver(q.Periodo, q.BecaId, null, false, ct);
        if (r.EsFallo) return r.Error;
        var (b, c) = r.Valor;
        var vigente = b.Seguimiento.Vigente;
        var d = b.Certificado?.Datos;
        return new Formulario(b.BecaId, q.Periodo, b.Seguimiento.Limite, c.EscalaMinima, c.EscalaMaxima,
            c.Condiciones.Where(x => !x.EsDatoBase && d?.Valores.ContainsKey(x.Nombre) != true).ToArray(),
            d, d?.Matricula == null, vigente?.Id,
            vigente?.Certificacion is { } original ? vigente.Datos with { Promedio = original.Datos.Promedio } : vigente?.Datos, vigente?.Estado is "Recibido" or "Pendiente");
    }
    public async Task<Result<Acuse>> Handle(EntregarReporteAcademico q, CancellationToken ct)
    {
        var r = await Resolver(q.Periodo, q.BecaId, q.Corregir, true, ct);
        if (r.EsFallo) return r.Error;
        var (b, c) = r.Valor;
        if (q.Archivos.Any(a => !a.Valida() || (a.Campo is not ("notas" or "inscripcion") &&
            !c.Condiciones.Any(x => x.Nombre == a.Campo && x.TipoDeDato == 3))) ||
            q.Archivos.DistinctBy(a => a.Campo).Count() != q.Archivos.Length)
            return Error.Validacion("Constancias únicas PDF, JPEG o PNG de hasta 10 MiB por archivo.");
        if (q.Datos.Valores.Keys.Any(k => !c.Condiciones.Any(x => x.Nombre == k && !x.EsDatoBase)))
            return Error.Validacion("Condición desconocida.");
        var rutas = q.Archivos.ToDictionary(a => a.Campo, a => $"becas/{b.BecaId}/periodos/{b.PeriodoId}/{Guid.NewGuid():N}{Path.GetExtension(a.Nombre).ToLowerInvariant()}");
        var ahora = reloj.Ahora;
        var decision = ContextoDeDecision.Crear(usuario.PersonaId, "Becario", ahora, "Entrega de reporte académico");
        if (decision.EsFallo) return decision.Error;
        var resultado = b.Seguimiento.Recibir(q.Datos, c, rutas, q.Corregir, b.Certificado,
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(ahora,
                zonaHoraria ?? TimeZoneInfo.FindSystemTimeZoneById("America/Caracas")).DateTime),
            decision.Valor, b.BecarioId, b.PersonaId, b.ProgramaId);
        if (resultado.EsFallo) return resultado.Error;
        EvaluarPermanencia.AlRecibir(b, c);
        foreach (var archivo in q.Archivos) await almacen.Subir(rutas[archivo.Campo], archivo, ct);
        await repo.Guardar(b.Seguimiento, ct);
        var v = b.Seguimiento.Vigente!;
        return new Acuse(v.Id, v.Version, v.EntregaTardia, v.Estado);
    }
}
