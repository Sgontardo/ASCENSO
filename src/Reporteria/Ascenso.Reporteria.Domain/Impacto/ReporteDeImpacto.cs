using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Consentimientos;

namespace Ascenso.Reporteria.Domain.Impacto;

// Reporte de impacto para un donante (HU-68; docs/ddd/area-6/10-agregado-reporte-de-impacto.md).

public enum EstadoDeReporte
{
    Generado,
    Enviado,
    GeneradoSinEnvio
}

/// <summary>Una carrera o universidad con su número de becarios, ya protegida contra la identificación por descarte.</summary>
public sealed record GrupoDelReporte(string Nombre, int Becarios);

/// <summary>
/// Aplica I-RI3 sobre cualquier distribución: los grupos con menos becarios que el umbral se suman en "Otras"; si
/// "Otras" también queda por debajo, se le suma el grupo visible más pequeño (supresión complementaria).
/// </summary>
public static class PoliticaDeAnonimizacion
{
    public const string Otras = "Otras";
    public const int UmbralPorDefecto = 5;

    public static IReadOnlyList<GrupoDelReporte> Agrupar(IEnumerable<GrupoDelReporte> grupos, int umbral)
    {
        var umbralValido = Math.Max(1, umbral);
        var todos = grupos.Where(g => g.Becarios > 0)
            .GroupBy(g => string.IsNullOrWhiteSpace(g.Nombre) ? Otras : g.Nombre.Trim())
            .Select(g => new GrupoDelReporte(g.Key, g.Sum(x => x.Becarios)))
            .ToList();
        var visibles = todos.Where(g => g.Becarios >= umbralValido && g.Nombre != Otras)
            .OrderByDescending(g => g.Becarios).ThenBy(g => g.Nombre, StringComparer.Ordinal).ToList();
        var otras = todos.Where(g => !visibles.Contains(g)).Sum(g => g.Becarios);
        while (otras > 0 && otras < umbralValido && visibles.Count > 0)
        {
            otras += visibles[^1].Becarios;
            visibles.RemoveAt(visibles.Count - 1);
        }
        if (otras > 0) visibles.Add(new GrupoDelReporte(Otras, otras));
        return visibles;
    }

    /// <summary>Un promedio de menos becarios que el umbral identificaría a alguien: no se muestra.</summary>
    public static decimal? PromedioAgregado(IEnumerable<decimal?> promedios, int umbral)
    {
        var conDato = promedios.Where(p => p is not null).Select(p => p!.Value).ToList();
        return conDato.Count == 0 || conDato.Count < Math.Max(1, umbral) ? null : Math.Round(conDato.Average(), 2);
    }
}

/// <summary>Una beca del programa en el periodo, tal como la arman las proyecciones. Sin datos socioeconómicos (I-RI1).</summary>
public sealed record BecaParaElReporte(
    Guid BecaId, string? Nombre, string Universidad, string Carrera, decimal? Promedio, bool Renovada, bool Concluida, bool Revocada,
    DateOnly? FinDeLaBeca);

/// <summary>Lo que el donante aportó al programa en el periodo y cómo va su ejecución.</summary>
public sealed record ProgramaParaElReporte(
    Guid ProgramaId, decimal AporteDelDonante, decimal Comprometido, decimal Desembolsado, IReadOnlyList<BecaParaElReporte> Becas);

public sealed record PeriodoDelReporte(string Codigo, DateOnly Inicio, DateOnly Fin);

/// <summary>Sección agregada de un programa (CA-68.1).</summary>
public sealed record ResumenDePrograma(
    Guid ProgramaId, int Becarios, IReadOnlyList<GrupoDelReporte> PorUniversidad, IReadOnlyList<GrupoDelReporte> PorCarrera,
    decimal AporteDelDonante, decimal Comprometido, decimal Desembolsado, decimal? PromedioAgregado, decimal TasaDeRenovacion,
    decimal TasaDeConclusion, decimal TasaDeRevocacion);

/// <summary>Un becario que consintió, solo con lo que autorizó; lo no autorizado queda vacío (CA-68.3).</summary>
public sealed record PerfilIndividual(
    Guid ProgramaId, string? Nombre, string? Universidad, string? Carrera, decimal? Promedio, string? Testimonio);

public sealed record ContenidoDelReporte(
    int Becarios, decimal AporteTotal, IReadOnlyList<ResumenDePrograma> Programas, IReadOnlyList<PerfilIndividual> Perfiles,
    int Umbral)
{
    public const string SinPerfiles = "Ningún becario autorizó compartir sus datos: el reporte solo tiene la sección agregada.";

    public string? AvisoDePerfiles => Perfiles.Count == 0 ? SinPerfiles : null;
}

public sealed class ReporteDeImpacto : RaizDeAgregado
{
    public const string NombreNoDisponible = "Nombre no disponible";

    private readonly List<Guid> _programas = new();

    private ReporteDeImpacto() { }

    public Guid Id { get; private set; }
    public Guid DonanteId { get; private set; }
    public string? NombreDelDonante { get; private set; }
    public IReadOnlyList<Guid> Programas => _programas.AsReadOnly();
    public string Periodo { get; private set; } = string.Empty;
    public DateOnly Desde { get; private set; }
    public DateOnly Hasta { get; private set; }
    public DateTimeOffset FechaDeCorte { get; private set; }
    public ContenidoDelReporte Contenido { get; private set; } = null!;
    public EstadoDeReporte Estado { get; private set; }

    /// <summary>Quién lo pidió; vacío si lo generó una programación (FA-5).</summary>
    public Guid? GeneradoPorId { get; private set; }

    public UsuarioId? GeneradoPor => GeneradoPorId is { } id ? new UsuarioId(id) : null;
    public Guid? ProgramacionId { get; private set; }
    public string? EnviadoA { get; private set; }
    public DateTimeOffset? EnviadoEn { get; private set; }
    public string? Aviso { get; private set; }

    public string NombreDelArchivo => $"reporte-de-impacto-{Periodo}-{Id.ToString()[..8]}.pdf";

    /// <summary>
    /// Fábrica (I-RI1 a I-RI5): sección agregada protegida y perfiles solo de quienes consintieron a la fecha de corte.
    /// Sin aportes ni becarios no hay reporte.
    /// </summary>
    public static Result<ReporteDeImpacto> Generar(Guid donanteId, string? nombreDelDonante, PeriodoDelReporte periodo,
        IReadOnlyList<ProgramaParaElReporte> programas, IReadOnlyDictionary<Guid, ConsentimientoDePresentacion> consentimientos,
        int umbral, UsuarioId? generadoPor, Guid? programacionId, DateTimeOffset fechaDeCorte)
    {
        if (donanteId == Guid.Empty) return ImpactoErrors.DonanteRequerido;
        if (programas.Count == 0 || programas.All(p => p.AporteDelDonante == 0 && p.Becas.Count == 0)) return ImpactoErrors.SinDatos;

        var resumenes = programas.OrderBy(p => p.ProgramaId).Select(p => Resumir(p, umbral)).ToList();
        var perfiles = programas.SelectMany(p => p.Becas.Select(b => (p.ProgramaId, Beca: b)))
            .Select(x => Perfil(x.ProgramaId, x.Beca, consentimientos.GetValueOrDefault(x.Beca.BecaId), periodo, fechaDeCorte))
            .Where(p => p is not null).Select(p => p!).ToList();
        var contenido = new ContenidoDelReporte(resumenes.Sum(r => r.Becarios), resumenes.Sum(r => r.AporteDelDonante), resumenes,
            perfiles, Math.Max(1, umbral));

        var reporte = new ReporteDeImpacto
        {
            Id = Guid.NewGuid(),
            DonanteId = donanteId,
            NombreDelDonante = nombreDelDonante,
            Periodo = periodo.Codigo,
            Desde = periodo.Inicio,
            Hasta = periodo.Fin,
            FechaDeCorte = fechaDeCorte,
            Contenido = contenido,
            Estado = EstadoDeReporte.Generado,
            GeneradoPorId = generadoPor?.Valor,
            ProgramacionId = programacionId
        };
        reporte._programas.AddRange(resumenes.Select(r => r.ProgramaId));
        reporte.Registrar(new ReporteDeImpactoGenerado(reporte.Id, donanteId, reporte.Programas, periodo.Codigo, contenido.Becarios,
            perfiles.Count, generadoPor?.Valor, programacionId, fechaDeCorte));
        return reporte;
    }

    /// <summary>Se envió el PDF al contacto del donante (CA-68.5). Puede reenviarse, por ejemplo tras corregir el contacto.</summary>
    public Result MarcarEnviado(string correo, string enlace, DateTimeOffset venceEn, UsuarioId? enviadoPor, DateTimeOffset ahora)
    {
        if (string.IsNullOrWhiteSpace(correo)) return ImpactoErrors.SinCorreo;
        Estado = EstadoDeReporte.Enviado;
        EnviadoA = correo.Trim();
        EnviadoEn = ahora;
        Aviso = null;
        Registrar(new ReporteDeImpactoEnviado(Id, DonanteId, NombreDelDonante, EnviadoA, Periodo, NombreDelArchivo, enlace, venceEn,
            enviadoPor?.Valor, ahora));
        return Result.Exito();
    }

    /// <summary>El donante no tiene correo válido: queda para descargar (FA-4, I-RI6).</summary>
    public void MarcarSinEnvio(string motivo, UsuarioId? solicitante, DateTimeOffset ahora)
    {
        if (Estado != EstadoDeReporte.Enviado) Estado = EstadoDeReporte.GeneradoSinEnvio;
        Aviso = motivo;
        Registrar(new ReporteDeImpactoGeneradoSinEnvio(Id, DonanteId, Periodo, motivo, solicitante?.Valor, ahora));
    }

    private static ResumenDePrograma Resumir(ProgramaParaElReporte p, int umbral)
    {
        var total = p.Becas.Count;
        decimal Tasa(int n) => total == 0 ? 0 : Math.Round(100m * n / total, 1);
        return new ResumenDePrograma(p.ProgramaId, total,
            PoliticaDeAnonimizacion.Agrupar(p.Becas.GroupBy(b => b.Universidad).Select(g => new GrupoDelReporte(g.Key, g.Count())), umbral),
            PoliticaDeAnonimizacion.Agrupar(p.Becas.GroupBy(b => b.Carrera).Select(g => new GrupoDelReporte(g.Key, g.Count())), umbral),
            p.AporteDelDonante, p.Comprometido, p.Desembolsado,
            PoliticaDeAnonimizacion.PromedioAgregado(p.Becas.Select(b => b.Promedio), umbral),
            Tasa(p.Becas.Count(b => b.Renovada)), Tasa(p.Becas.Count(b => b.Concluida)), Tasa(p.Becas.Count(b => b.Revocada)));
    }

    private static PerfilIndividual? Perfil(Guid programa, BecaParaElReporte beca, ConsentimientoDePresentacion? consentimiento,
        PeriodoDelReporte periodo, DateTimeOffset fechaDeCorte)
    {
        if (consentimiento?.PresentacionA(fechaDeCorte, periodo.Inicio, beca.FinDeLaBeca) is not { } cambio) return null;
        bool Autorizo(DatoAutorizado dato) => cambio.Datos.Contains(dato);
        decimal? promedio = Autorizo(DatoAutorizado.Promedio) && beca.Promedio is { } valor
            ? Math.Round(valor, 2, MidpointRounding.AwayFromZero)
            : null;
        return new PerfilIndividual(programa,
            Autorizo(DatoAutorizado.Nombre) ? beca.Nombre ?? NombreNoDisponible : null,
            Autorizo(DatoAutorizado.Universidad) ? beca.Universidad : null,
            Autorizo(DatoAutorizado.Carrera) ? beca.Carrera : null,
            promedio,
            Autorizo(DatoAutorizado.Testimonio) ? cambio.Testimonio : null);
    }
}

/// <summary>Envío automático al cierre de cada periodo académico (FA-5). Una activa por donante y programas.</summary>
public sealed class ProgramacionDeReporteDeImpacto : RaizDeAgregado
{
    private readonly List<Guid> _programas = new();

    private ProgramacionDeReporteDeImpacto() { }

    public Guid Id { get; private set; }
    public Guid DonanteId { get; private set; }

    /// <summary>Vacío: todos los programas que financie el donante en cada periodo.</summary>
    public IReadOnlyList<Guid> Programas => _programas.AsReadOnly();

    /// <summary>
    /// Contacto tomado del Área 3 al programar (el proceso en segundo plano no tiene la sesión de la Dirección para
    /// consultarlo); se actualiza cada vez que la Dirección envía un reporte de ese donante.
    /// </summary>
    public string? NombreDelDonante { get; private set; }
    public string? Correo { get; private set; }
    public bool Activa { get; private set; }
    public UsuarioId CreadaPor { get; private set; }
    public DateTimeOffset CreadaEn { get; private set; }

    public string ClaveDeProgramas => string.Join(',', _programas.OrderBy(p => p));

    public static Result<ProgramacionDeReporteDeImpacto> Crear(Guid donanteId, IEnumerable<Guid>? programas, string? nombre,
        string? correo, UsuarioId creadaPor, DateTimeOffset ahora)
    {
        if (donanteId == Guid.Empty) return ImpactoErrors.DonanteRequerido;
        var programacion = new ProgramacionDeReporteDeImpacto
        {
            Id = Guid.NewGuid(),
            DonanteId = donanteId,
            NombreDelDonante = nombre,
            Correo = correo,
            Activa = true,
            CreadaPor = creadaPor,
            CreadaEn = ahora
        };
        programacion._programas.AddRange((programas ?? Array.Empty<Guid>()).Where(p => p != Guid.Empty).Distinct().OrderBy(p => p));
        programacion.Registrar(new ReporteDeImpactoProgramado(programacion.Id, donanteId, programacion.Programas, creadaPor.Valor, ahora));
        return programacion;
    }

    public void ActualizarContacto(string? nombre, string? correo)
    {
        NombreDelDonante = nombre ?? NombreDelDonante;
        Correo = correo;
    }

    public Result Cancelar(UsuarioId quien, DateTimeOffset ahora)
    {
        if (!Activa) return ImpactoErrors.ProgramacionInactiva;
        Activa = false;
        Registrar(new ProgramacionDeReporteDeImpactoCancelada(Id, DonanteId, quien.Valor, ahora));
        return Result.Exito();
    }
}

public static class ImpactoErrors
{
    public static readonly Error SinDatos = new("Impacto.SinDatos",
        "El donante no tiene aportes ni becarios en el periodo elegido: no se generó el reporte.");
    public static readonly Error DonanteRequerido = new("Validacion.DonanteRequerido", "Elija el donante.");
    public static readonly Error PeriodoRequerido = new("Validacion.PeriodoRequerido", "Elija el periodo académico.");
    public static readonly Error ProgramaNoFinanciado = new("Validacion.ProgramaNoFinanciado",
        "El donante no financia alguno de los programas elegidos.");
    public static readonly Error SinCorreo = new("Impacto.SinCorreo",
        "El donante no tiene un correo de contacto válido: descargue el reporte y actualice el contacto del donante.");
    public static readonly Error NoEncontrado = new("Impacto.ReporteNoEncontrado", "El reporte de impacto no existe.");
    public static readonly Error EnlaceVencido = new("Impacto.EnlaceVencido", "El enlace del reporte venció o no existe.");
    public static readonly Error ProgramacionNoEncontrada = new("Impacto.ProgramacionNoEncontrado", "La programación no existe.");
    public static readonly Error ProgramacionInactiva = new("Impacto.ProgramacionInactiva", "La programación ya estaba cancelada.");
    public static readonly Error ProgramacionDuplicada = new("Impacto.ProgramacionDuplicada",
        "Ya hay un envío programado activo para ese donante y esos programas.");
}

/// <summary>CA-68.1: cada reporte generado queda en la bitácora.</summary>
public sealed record ReporteDeImpactoGenerado(
    Guid ReporteDeImpactoId, Guid DonanteId, IReadOnlyList<Guid> Programas, string Periodo, int Becarios, int PerfilesIndividuales,
    Guid? GeneradoPor, Guid? ProgramacionId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>CA-68.5: con usuario, donante, periodo y archivo. Comunicaciones envía el correo con el enlace de descarga.</summary>
public sealed record ReporteDeImpactoEnviado(
    Guid ReporteDeImpactoId, Guid DonanteId, string? NombreDelDonante, string Correo, string Periodo, string Archivo, string Enlace,
    DateTimeOffset VenceEn, Guid? EnviadoPor, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>FA-4: generado sin enviar; Comunicaciones avisa a quien lo pidió (o a la Dirección si fue programado).</summary>
public sealed record ReporteDeImpactoGeneradoSinEnvio(
    Guid ReporteDeImpactoId, Guid DonanteId, string Periodo, string Motivo, Guid? SolicitanteId, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

public sealed record ReporteDeImpactoProgramado(
    Guid ProgramacionDeReporteDeImpactoId, Guid DonanteId, IReadOnlyList<Guid> Programas, Guid CreadaPor, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

public sealed record ProgramacionDeReporteDeImpactoCancelada(
    Guid ProgramacionDeReporteDeImpactoId, Guid DonanteId, Guid CanceladaPor, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
