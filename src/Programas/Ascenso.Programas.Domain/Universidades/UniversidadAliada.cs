using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades.Events;

namespace Ascenso.Programas.Domain.Universidades;

/// <summary>Carrera con su costo de matrícula de referencia para un periodo (HU-30 paso 3, FA-4).</summary>
public sealed record CarreraConCosto(NombreDeCarrera Nombre, Guid PeriodoAcademicoId, Dinero Costo);

/// <summary>Datos de un convenio nuevo (registro o renovación).</summary>
public sealed record NuevoConvenio(ResumenDelConvenio Resumen, ReferenciaDeArchivo Documento, VigenciaDelConvenio Vigencia);

/// <summary>Datos para registrar una universidad aliada (HU-30 pasos 2–3).</summary>
public sealed record NuevaUniversidad(
    NombreDeUniversidad Nombre,
    IdentificacionLegal Identificacion,
    NuevoConvenio Convenio,
    IReadOnlyList<CarreraConCosto> Carreras,
    ContactoDesignado Contacto,
    DatosBancariosDeLaUniversidad DatosBancarios,
    IntegracionAcademica? Integracion);

/// <summary>Convenio con la universidad: resumen, documento en Firebase y vigencia. Estados: Vigente, Vencido.</summary>
public sealed class Convenio
{
    public Guid Id { get; private set; }
    public Guid UniversidadId { get; private set; }
    public ResumenDelConvenio Resumen { get; private set; } = null!;
    public ReferenciaDeArchivo Documento { get; private set; } = null!;
    public VigenciaDelConvenio Vigencia { get; private set; } = null!;
    public EstadoConvenio Estado { get; private set; }
    public DateTimeOffset RegistradoEn { get; private set; }
    public DateTimeOffset? VencidoEn { get; private set; }

    private Convenio() { }

    internal static Convenio Crear(Guid universidadId, NuevoConvenio datos, DateTimeOffset ahora) => new()
    {
        Id = Guid.NewGuid(),
        UniversidadId = universidadId,
        Resumen = datos.Resumen,
        Documento = datos.Documento,
        Vigencia = datos.Vigencia,
        Estado = EstadoConvenio.Vigente,
        RegistradoEn = ahora
    };

    /// <summary>Vigente → Vencido. Un convenio vencido no vuelve a Vigente (INV-UNI-07).</summary>
    internal void Vencer(DateTimeOffset ahora)
    {
        Estado = EstadoConvenio.Vencido;
        VencidoEn = ahora;
    }
}

/// <summary>Carrera que cubre el convenio. Retirarla impide nuevas postulaciones sin afectar becas vigentes (FA-4).</summary>
public sealed class CarreraDelConvenio
{
    public Guid Id { get; private set; }
    public Guid UniversidadId { get; private set; }
    public NombreDeCarrera Nombre { get; private set; } = null!;
    public DateTimeOffset AgregadaEn { get; private set; }
    public DateTimeOffset? RetiradaEn { get; private set; }

    public bool EstaActiva => RetiradaEn is null;

    private CarreraDelConvenio() { }

    internal static CarreraDelConvenio Crear(Guid universidadId, NombreDeCarrera nombre, DateTimeOffset ahora) => new()
    {
        Id = Guid.NewGuid(),
        UniversidadId = universidadId,
        Nombre = nombre,
        AgregadaEn = ahora
    };

    internal void Retirar(DateTimeOffset ahora) => RetiradaEn = ahora;
}

/// <summary>Costo de matrícula de referencia por carrera y periodo académico (HU-30 paso 3; la HU-31 agrega correcciones).</summary>
public sealed class CostoDeMatriculaDeReferencia
{
    public Guid Id { get; private set; }
    public Guid UniversidadId { get; private set; }
    public Guid CarreraId { get; private set; }
    public Guid PeriodoAcademicoId { get; private set; }
    public Dinero Monto { get; private set; } = null!;
    public DateTimeOffset RegistradoEn { get; private set; }

    private CostoDeMatriculaDeReferencia() { }

    internal static CostoDeMatriculaDeReferencia Crear(Guid universidadId, Guid carreraId, Guid periodoId, Dinero monto, DateTimeOffset ahora) => new()
    {
        Id = Guid.NewGuid(),
        UniversidadId = universidadId,
        CarreraId = carreraId,
        PeriodoAcademicoId = periodoId,
        Monto = monto,
        RegistradoEn = ahora
    };
}

/// <summary>
/// Agregado UniversidadAliada (HU-30; docs/ddd/area-3/08): universidad con su convenio, carreras, costos de referencia,
/// contacto designado, datos bancarios e integración académica. Un solo convenio Vigente a la vez.
/// </summary>
public sealed class UniversidadAliada : AggregateRoot
{
    /// <summary>Propósito del código de un solo uso que autoriza cambiar los datos bancarios (RN-11).</summary>
    public const string PropositoCambioDeDatosBancarios = "CambiarDatosBancariosDeLaUniversidad";

    private readonly List<Convenio> _convenios = new();
    private readonly List<CarreraDelConvenio> _carreras = new();
    private readonly List<CostoDeMatriculaDeReferencia> _costos = new();

    public Guid Id { get; private set; }
    public NombreDeUniversidad Nombre { get; private set; } = null!;
    public IdentificacionLegal Identificacion { get; private set; } = null!;
    public ContactoDesignado Contacto { get; private set; } = null!;
    public DatosBancariosDeLaUniversidad DatosBancarios { get; private set; } = null!;
    public IntegracionAcademica? Integracion { get; private set; }
    public DateTimeOffset RegistradaEn { get; private set; }

    /// <summary>Token de concurrencia: sube con cada cambio.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<Convenio> Convenios => _convenios.AsReadOnly();
    public IReadOnlyList<CarreraDelConvenio> Carreras => _carreras.AsReadOnly();
    public IReadOnlyList<CostoDeMatriculaDeReferencia> Costos => _costos.AsReadOnly();

    public Convenio? ConvenioVigente => _convenios.SingleOrDefault(c => c.Estado == EstadoConvenio.Vigente);
    public IReadOnlyList<CarreraDelConvenio> CarrerasActivas => _carreras.Where(c => c.EstaActiva).ToList();

    private UniversidadAliada() { }

    /// <summary>
    /// Disponible para perfiles, programas y postulaciones: convenio Vigente cuya vigencia incluye la fecha (CA-30.4,
    /// RI-30.2). Por eso deja de ofrecerse desde el día siguiente al fin aunque el proceso de vencimiento no haya corrido.
    /// </summary>
    public bool EstaDisponibleEn(DateOnly fecha) => ConvenioVigente?.Vigencia.Contiene(fecha) ?? false;

    public static Result<UniversidadAliada> Registrar(NuevaUniversidad datos, DateTimeOffset ahora)
    {
        if (datos.Convenio.Vigencia.VencidaEn(FechaDeCaracas.De(ahora)))
            return Result.Failure<UniversidadAliada>(ConvenioErrors.YaVencido);                              // RI-30.1
        if (datos.Carreras is not { Count: > 0 })
            return Result.Failure<UniversidadAliada>(ConvenioErrors.SinCarreras);                            // CA-30.3

        var universidad = new UniversidadAliada
        {
            Id = Guid.NewGuid(),
            Nombre = datos.Nombre,
            Identificacion = datos.Identificacion,
            Contacto = datos.Contacto,
            DatosBancarios = datos.DatosBancarios,
            Integracion = datos.Integracion,
            RegistradaEn = ahora,
            Version = 1
        };

        foreach (var carrera in datos.Carreras)
        {
            var agregada = universidad.AgregarCarreraYCosto(carrera, ahora);
            if (agregada.EsFallo)
                return Result.Failure<UniversidadAliada>(agregada.Error);
        }

        var convenio = Convenio.Crear(universidad.Id, datos.Convenio, ahora);
        universidad._convenios.Add(convenio);

        universidad.Raise(new UniversidadAliadaRegistrada(
            universidad.Id, universidad.Nombre.Valor, convenio.Id, convenio.Vigencia.Inicio, convenio.Vigencia.Fin,
            universidad._carreras.Select(c => new CarreraRegistrada(c.Id, c.Nombre.Valor)).ToList(), ahora));
        return Result.Success(universidad);
    }

    /// <summary>FA-3: convenio nuevo; si hay uno Vigente pasa a Vencido (RI-30.3) y queda en el historial.</summary>
    public Result RenovarConvenio(NuevoConvenio datos, DateTimeOffset ahora)
    {
        if (datos.Vigencia.VencidaEn(FechaDeCaracas.De(ahora)))
            return Result.Failure(ConvenioErrors.YaVencido);                                               // RI-30.1

        var anterior = ConvenioVigente;
        anterior?.Vencer(ahora);

        var nuevo = Convenio.Crear(Id, datos, ahora);
        _convenios.Add(nuevo);
        Version++;

        Raise(new ConvenioRenovado(Id, nuevo.Id, anterior?.Id, nuevo.Vigencia.Inicio, nuevo.Vigencia.Fin, ahora));
        return Result.Success();
    }

    /// <summary>FA-4: agregar una carrera exige su costo de referencia.</summary>
    public Result AgregarCarrera(CarreraConCosto carrera, DateTimeOffset ahora)
    {
        var agregada = AgregarCarreraYCosto(carrera, ahora);
        if (agregada.EsFallo)
            return Result.Failure(agregada.Error);

        Version++;
        Raise(new CarreraDelConvenioAgregada(Id, agregada.Valor.Id, agregada.Valor.Nombre.Valor, ahora));
        return Result.Success();
    }

    /// <summary>FA-4: retirar impide nuevas postulaciones a la carrera; no se retira la última activa (RI-30.6).</summary>
    public Result RetirarCarrera(Guid carreraId, DateTimeOffset ahora)
    {
        var carrera = _carreras.SingleOrDefault(c => c.Id == carreraId && c.EstaActiva);
        if (carrera is null)
            return Result.Failure(CarreraErrors.NoEncontrada);
        if (_carreras.Count(c => c.EstaActiva) == 1)
            return Result.Failure(ConvenioErrors.SinCarreras);

        carrera.Retirar(ahora);
        Version++;
        Raise(new CarreraDelConvenioRetirada(Id, carrera.Id, carrera.Nombre.Valor, ahora));
        return Result.Success();
    }

    /// <summary>
    /// Paso 8 / CA-30.4: si el convenio Vigente ya pasó su fecha de fin, queda Vencido. Idempotente. Las becas vigentes
    /// no cambian (FA-5): el evento solo informa, con los programas que usan la universidad.
    /// </summary>
    public Result VencerSiCorresponde(IReadOnlyList<Guid> programasQueLaUsan, DateTimeOffset ahora)
    {
        var vigente = ConvenioVigente;
        if (vigente is null || !vigente.Vigencia.VencidaEn(FechaDeCaracas.De(ahora)))
            return Result.Success();

        vigente.Vencer(ahora);
        Version++;
        Raise(new ConvenioVencido(Id, vigente.Id, vigente.Vigencia.Fin, programasQueLaUsan.ToList(), ahora));
        return Result.Success();
    }

    /// <summary>Nota de la HU-30 (RN-11): los datos bancarios solo cambian con un código de un solo uso verificado.</summary>
    public Result CambiarDatosBancarios(DatosBancariosDeLaUniversidad nuevos, ComprobanteOtp? comprobante, DateTimeOffset ahora)
    {
        if (comprobante is null || comprobante.Proposito != PropositoCambioDeDatosBancarios)
            return Result.Failure(UniversidadErrors.OtpRequerido);

        DatosBancarios = nuevos;
        Version++;
        Raise(new DatosBancariosDeLaUniversidadCambiados(Id, nuevos.Banco, nuevos.CuentaEnmascarada, ahora));
        return Result.Success();
    }

    private Result<CarreraDelConvenio> AgregarCarreraYCosto(CarreraConCosto datos, DateTimeOffset ahora)
    {
        if (_carreras.Any(c => c.EstaActiva && c.Nombre.Normalizado == datos.Nombre.Normalizado))
            return Result.Failure<CarreraDelConvenio>(CarreraErrors.Repetida);                              // RI-30.4
        if (datos.PeriodoAcademicoId == Guid.Empty)
            return Result.Failure<CarreraDelConvenio>(CostoErrors.PeriodoRequerido);
        if (datos.Costo.Valor <= 0)
            return Result.Failure<CarreraDelConvenio>(CostoErrors.MontoInvalido);                           // FA-2

        var carrera = CarreraDelConvenio.Crear(Id, datos.Nombre, ahora);
        if (_costos.Any(c => c.CarreraId == carrera.Id && c.PeriodoAcademicoId == datos.PeriodoAcademicoId))
            return Result.Failure<CarreraDelConvenio>(CostoErrors.YaRegistrado);                            // RI-30.5

        _carreras.Add(carrera);
        _costos.Add(CostoDeMatriculaDeReferencia.Crear(Id, carrera.Id, datos.PeriodoAcademicoId, datos.Costo, ahora));
        return Result.Success(carrera);
    }
}
