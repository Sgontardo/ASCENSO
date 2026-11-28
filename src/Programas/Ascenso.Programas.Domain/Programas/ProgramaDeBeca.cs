using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Agregado raíz que representa un programa de becas (HU-26).
/// Único punto de entrada para modificar nombre, cobertura, cupo, duración,
/// coordinador responsable y la colección de aportes.
///
/// Invariantes protegidas:
/// 1. Al menos un aporte con monto > 0 (proposal.md §2).
/// 2. PresupuestoTotal es derivado (suma de aportes), sin setter (RD-09).
/// 3. Cupo y duración mayores que cero.
/// 4. Un programa Vigente solo admite agregar aportes y aumentar cupo (proposal.md §2, FA-5b).
/// 5. Nace en estado EnConfiguracion.
/// </summary>
public sealed class ProgramaDeBeca : AggregateRoot
{
    // ── Estado interno ────────────────────────────────────────────────────────
    private readonly List<Aporte> _aportes = new();
    private readonly List<AjusteDeAporte> _ajustes = new();
    // No readonly: Infraestructura reconstruye la lista al leer (columna JSON). Solo se modifica con Aprobar/Devolver.
    private List<DecisionDeRevision> _historialDeRevisiones = new();

    // ── Propiedades públicas de solo lectura ──────────────────────────────────
    public Guid Id { get; private set; }
    public NombrePrograma Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public Guid PeriodoInicioId { get; private set; }
    public Cobertura Cobertura { get; private set; } = null!;
    public Cupo Cupo { get; private set; } = null!;
    public DuracionEnPeriodos Duracion { get; private set; } = null!;
    public Guid CoordinadorId { get; private set; }
    public EstadoPrograma Estado { get; private set; }
    public bool PermiteAcumulacion { get; private set; }
    public bool ExigeCompromiso { get; private set; }

    public IReadOnlyCollection<Aporte> Aportes => _aportes.AsReadOnly();

    /// <summary>HU-29 FA-4: correcciones de aportes, inmutables (RD-10).</summary>
    public IReadOnlyCollection<AjusteDeAporte> Ajustes => _ajustes.AsReadOnly();

    /// <summary>
    /// HU-27: elegibilidad, permanencia, renovación y plazos. Null hasta el primer guardado.
    /// Solo cambia por <see cref="GuardarConfiguracion"/>.
    /// </summary>
    public ConfiguracionDelPrograma? Configuracion { get; private set; }

    // ── HU-28: revisión de la Dirección ───────────────────────────────────────

    /// <summary>
    /// Versión de lo que la Dirección ve en el resumen. Nace en 1 y sube con cada cambio del agregado;
    /// la decisión debe indicar la versión revisada (design HU-28, decisión 3).
    /// </summary>
    public int VersionDeRevision { get; private set; }

    /// <summary>Fecha del último envío a aprobación: ordena la bandeja de pendientes.</summary>
    public DateTimeOffset? EnviadoAAprobacionEn { get; private set; }

    /// <summary>Observaciones de la devolución más reciente; las ve el Coordinador al corregir (HU-28 FA-1).</summary>
    public Observaciones? UltimasObservaciones { get; private set; }

    /// <summary>Todas las decisiones de la Dirección, en orden (spec HU-28 §7).</summary>
    public IReadOnlyList<DecisionDeRevision> HistorialDeRevisiones => _historialDeRevisiones.AsReadOnly();

    /// <summary>CA-28.4: solo un programa Vigente admite ciclos de postulación (lo consulta la HU-03).</summary>
    public bool PuedePublicarCiclos => EstadoActual.PuedePublicarCiclos;

    private EstadoDelPrograma EstadoActual => EstadoDelPrograma.Desde(Estado);

    /// <summary>
    /// RD-09: presupuesto derivado de la suma de aportes. Sin setter.
    /// Si no hay aportes devuelve cero (Dinero vacío).
    /// </summary>
    public Dinero PresupuestoTotal =>
        Dinero.Sumar(_aportes.Select(a => a.Monto)
            .Concat(_ajustes.Select(a => Dinero.Crear(a.Monto.Valor).Valor)));   // RD-09: aportes + ajustes

    /// <summary>
    /// HU-29: presupuesto que queda para comprometer. Hoy no hay reservas ni desembolsos, así que es el total;
    /// la HU-33 le restará el comprometido y el desembolsado (INV-PRG-04: nunca negativo).
    /// </summary>
    public Dinero Disponible => PresupuestoTotal;

    /// <summary>Monto del aporte más sus ajustes.</summary>
    public Dinero NetoDelAporte(Guid aporteId)
    {
        var aporte = _aportes.Single(a => a.Id == aporteId);
        return Dinero.Sumar(_ajustes.Where(a => a.AporteOriginalId == aporteId)
            .Select(a => Dinero.Crear(a.Monto.Valor).Valor)
            .Prepend(aporte.Monto));
    }

    // ── Constructor privado (solo la fábrica puede crear instancias) ──────────
    private ProgramaDeBeca() { }

    // ── Método fábrica ────────────────────────────────────────────────────────

    /// <summary>
    /// Registra un nuevo programa de becas validando todas las invariantes.
    /// Levanta <see cref="ProgramaDeBecaRegistrado"/> en caso de éxito (CA-26.1).
    /// </summary>
    public static Result<ProgramaDeBeca> Registrar(
        NombrePrograma nombre,
        string? descripcion,
        Guid periodoInicioId,
        Cobertura cobertura,
        Cupo cupo,
        DuracionEnPeriodos duracion,
        bool permiteAcumulacion,
        bool exigeCompromiso,
        Guid coordinadorId,
        IEnumerable<NuevoAporte> aportes,
        DateTimeOffset ahora)
    {
        // Validar cobertura antes de crear el programa
        var validacionCobertura = cobertura.Validar();
        if (validacionCobertura.EsFallo)
            return Result.Failure<ProgramaDeBeca>(validacionCobertura.Error);

        // Validar lista de aportes (CA-26.2 / FA-2)
        var listaAportes = aportes.ToList();
        if (listaAportes.Count == 0)
            return Result.Failure<ProgramaDeBeca>(ProgramaErrors.SinAportes);

        // Crear el agregado
        var programa = new ProgramaDeBeca
        {
            Id = Guid.NewGuid(),
            Nombre = nombre,
            Descripcion = descripcion,
            PeriodoInicioId = periodoInicioId,
            Cobertura = cobertura,
            Cupo = cupo,
            Duracion = duracion,
            PermiteAcumulacion = permiteAcumulacion,
            ExigeCompromiso = exigeCompromiso,
            CoordinadorId = coordinadorId,
            Estado = EstadoPrograma.EnConfiguracion,
            VersionDeRevision = 1
        };

        // Agregar aportes validando cada uno (monto > 0, CA-26.2 / FA-2). Los datos que el registro no trae
        // (periodo, fecha, referencia) se completan con los del programa (HU-29, design decisión 2).
        foreach (var nuevoAporte in listaAportes)
        {
            if (nuevoAporte.Monto.Valor <= 0)
                return Result.Failure<ProgramaDeBeca>(ProgramaErrors.SinAportes);

            var resultAporte = Aporte.Crear(programa.Id, programa.CompletarDatos(nuevoAporte, ahora), Guid.Empty, ahora);
            if (resultAporte.EsFallo)
                return Result.Failure<ProgramaDeBeca>(resultAporte.Error);

            programa._aportes.Add(resultAporte.Valor);
        }

        // Verificar que el presupuesto total > 0 (al menos un aporte útil)
        if (programa.PresupuestoTotal.Valor <= 0)
            return Result.Failure<ProgramaDeBeca>(ProgramaErrors.SinAportes);

        programa.Raise(new ProgramaDeBecaRegistrado(programa.Id, coordinadorId, ahora));
        return Result.Success(programa);
    }

    // ── Métodos de negocio ────────────────────────────────────────────────────

    /// <summary>
    /// Agrega un aporte al programa. Permitido en cualquier estado (CA-29.2 / FA-5b).
    /// El monto debe ser > 0. PresupuestoTotal se recalcula automáticamente (CA-26.4).
    /// </summary>
    public Result AgregarAporte(NuevoAporte nuevoAporte, DateTimeOffset ahora)
        => RegistrarAporte(CompletarDatos(nuevoAporte, ahora), Guid.Empty, ahora);

    /// <summary>
    /// HU-29 (CA-29.2): registra un aporte completo de un donante para un periodo; el presupuesto se recalcula.
    /// Que el donante esté Activo y el periodo exista lo verifica Aplicación (INV-DON-03).
    /// Permitido en cualquier estado (HU-26 FA-5b). Levanta <see cref="AporteRegistrado"/>.
    /// </summary>
    public Result RegistrarAporte(NuevoAporte nuevoAporte, Guid registradoPor, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(nuevoAporte);

        var resultAporte = Aporte.Crear(Id, nuevoAporte, registradoPor, ahora);
        if (resultAporte.EsFallo)
            return Result.Failure(resultAporte.Error);

        var aporte = resultAporte.Valor;
        _aportes.Add(aporte);
        RegistrarCambio();
        Raise(new AporteRegistrado(Id, aporte.Id, aporte.DonanteId, aporte.PeriodoAcademicoId,
            aporte.Monto.Valor, PresupuestoTotal.Valor, ahora));
        return Result.Success();
    }

    /// <summary>
    /// HU-29 FA-4: corrige un aporte con un ajuste nuevo (el aporte no cambia, RD-10). Verifica, en orden,
    /// que el aporte sea del programa, que el disponible no quede negativo (CA-29.5) y que el neto del aporte
    /// no quede negativo (regla implícita, design decisión 3). Levanta <see cref="AporteAjustado"/>.
    /// </summary>
    public Result RegistrarAjuste(Guid aporteOriginalId, MontoDeAjuste monto, Justificacion justificacion,
        Guid registradoPor, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(monto);
        ArgumentNullException.ThrowIfNull(justificacion);

        if (_aportes.All(a => a.Id != aporteOriginalId))
            return Result.Failure(AporteErrors.Inexistente);

        if (Disponible.Valor + monto.Valor < 0)
            return Result.Failure(ProgramaErrors.DisponibleInsuficiente);

        if (NetoDelAporte(aporteOriginalId).Valor + monto.Valor < 0)
            return Result.Failure(AporteErrors.NetoNegativo);

        var ajuste = AjusteDeAporte.Crear(Id, aporteOriginalId, monto, justificacion, registradoPor, ahora);
        _ajustes.Add(ajuste);
        RegistrarCambio();
        Raise(new AporteAjustado(Id, ajuste.Id, aporteOriginalId, monto.Valor, justificacion.Valor,
            PresupuestoTotal.Valor, ahora));
        return Result.Success();
    }

    /// <summary>Completa los datos que no trae un aporte de la HU-26: periodo de inicio, fecha de hoy y referencia estándar.</summary>
    private NuevoAporte CompletarDatos(NuevoAporte aporte, DateTimeOffset ahora) => aporte with
    {
        PeriodoAcademicoId = aporte.PeriodoAcademicoId ?? PeriodoInicioId,
        FechaDelAporte = aporte.FechaDelAporte ?? ahora,
        ReferenciaDelAcuerdo = aporte.ReferenciaDelAcuerdo ?? Aporte.ReferenciaDelRegistroInicial
    };

    /// <summary>
    /// Aumenta el cupo del programa. El nuevo cupo debe ser mayor al actual (FA-5b).
    /// Válido en cualquier estado.
    /// </summary>
    public Result AumentarCupo(Cupo nuevoCupo)
    {
        if (nuevoCupo.Valor <= Cupo.Valor)
            return Result.Failure(ProgramaErrors.CupoNoAumenta);

        Cupo = nuevoCupo;
        RegistrarCambio();
        return Result.Success();
    }

    /// <summary>
    /// Modifica los datos del programa. Solo permitido en estado <see cref="EstadoPrograma.EnConfiguracion"/> (FA-5).
    /// Levanta <see cref="ProgramaDeBecaModificado"/>.
    /// </summary>
    public Result Modificar(
        NombrePrograma nuevoNombre,
        string? nuevaDescripcion,
        Cobertura nuevaCobertura,
        Cupo nuevoCupo,
        DuracionEnPeriodos nuevaDuracion,
        bool permiteAcumulacion,
        bool exigeCompromiso,
        DateTimeOffset ahora)
    {
        if (Estado != EstadoPrograma.EnConfiguracion)
            return Result.Failure(ProgramaErrors.ModificacionNoPermitida);

        var validacionCobertura = nuevaCobertura.Validar();
        if (validacionCobertura.EsFallo)
            return Result.Failure(validacionCobertura.Error);

        var nombreAnterior = Nombre.Valor;

        Nombre = nuevoNombre;
        Descripcion = nuevaDescripcion;
        Cobertura = nuevaCobertura;
        Cupo = nuevoCupo;
        Duracion = nuevaDuracion;
        PermiteAcumulacion = permiteAcumulacion;
        ExigeCompromiso = exigeCompromiso;

        RegistrarCambio();
        Raise(new ProgramaDeBecaModificado(Id, nombreAnterior, nuevoNombre.Valor, ahora));
        return Result.Success();
    }

    /// <summary>
    /// Asigna un nuevo Coordinador responsable (FA-6).
    /// Si el coordinador es el mismo, no genera evento.
    /// Levanta <see cref="CoordinadorDeProgramaAsignado"/> cuando hay cambio real.
    /// </summary>
    public Result AsignarCoordinador(Guid nuevoCoordinadorId, DateTimeOffset ahora)
    {
        if (nuevoCoordinadorId == CoordinadorId)
            return Result.Success(); // sin cambio → sin evento

        var anterior = CoordinadorId;
        CoordinadorId = nuevoCoordinadorId;
        RegistrarCambio();
        Raise(new CoordinadorDeProgramaAsignado(Id, anterior, nuevoCoordinadorId, ahora));
        return Result.Success();
    }

    // ── HU-27: configuración del programa ─────────────────────────────────────

    private static readonly VerificadorDeCompletitud Verificador = VerificadorDeCompletitud.PorDefecto();

    /// <summary>
    /// Insumo de CA-27.6: solo el Coordinador responsable configura el programa.
    /// La verificación del usuario actual la hace Aplicación (AlcanceDelProgramaBehavior).
    /// </summary>
    public bool EsResponsable(Guid usuarioId) => CoordinadorId == usuarioId;

    /// <summary>
    /// FA-1: guarda la configuración sin exigir completitud; el programa sigue En configuración.
    /// Solo con el programa En configuración (FA-6). Levanta <see cref="ConfiguracionDeProgramaGuardada"/>.
    /// </summary>
    public Result GuardarConfiguracion(ConfiguracionDelPrograma configuracion, Guid actorId, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(configuracion);

        var editable = VerificarQueLaConfiguracionEsEditable();
        if (editable.EsFallo)
            return editable;

        var apartados = configuracion.ApartadosDistintosDe(Configuracion);
        Configuracion = configuracion;
        RegistrarCambio();
        Raise(new ConfiguracionDeProgramaGuardada(Id, actorId, apartados, ahora));
        return Result.Success();
    }

    /// <summary>
    /// Todos los faltantes de la configuración actual, evaluados con el valor actual de
    /// <see cref="ExigeCompromiso"/>. Aplicación los usa para responder la lista completa (422).
    /// </summary>
    public ResultadoDeCompletitud VerificarCompletitud() => Verificador.Verificar(Configuracion, ExigeCompromiso);

    /// <summary>
    /// CA-27.1 / INV-PRG-08: pasa a Pendiente de aprobación solo con la configuración completa.
    /// Si falta algo, no cambia el estado. Levanta <see cref="ConfiguracionDeProgramaEnviada"/>.
    /// </summary>
    public Result EnviarAAprobacion(Guid actorId, DateTimeOffset ahora)
    {
        var transicion = EstadoActual.EnviarAAprobacion();
        if (transicion.EsFallo)
            return Result.Failure(transicion.Error);

        var completitud = VerificarCompletitud();
        if (!completitud.EstaCompleta)
            return Result.Failure(ConfiguracionErrors.Incompleta(completitud));

        Estado = transicion.Valor;
        EnviadoAAprobacionEn = ahora;
        RegistrarCambio();
        Raise(new ConfiguracionDeProgramaEnviada(Id, actorId, ahora));
        return Result.Success();
    }

    private Result VerificarQueLaConfiguracionEsEditable()
        => EstadoActual.ErrorAlEditarConfiguracion is { } error ? Result.Failure(error) : Result.Success();

    // ── HU-28: decisión de la Dirección ───────────────────────────────────────

    /// <summary>
    /// CA-28.1: la Dirección aprueba un programa Pendiente de aprobación → Vigente.
    /// Verifica la versión revisada, luego la transición y luego el comentario opcional.
    /// Que el decisor sea de la Dirección lo verifica Aplicación (CA-28.5).
    /// Levanta <see cref="ProgramaDeBecaAprobado"/>.
    /// </summary>
    public Result Aprobar(Guid decisorId, int versionRevisada, string? comentario, DateTimeOffset ahora)
    {
        var version = VerificarVersionRevisada(versionRevisada);
        if (version.EsFallo)
            return version;

        var transicion = EstadoActual.Aprobar();
        if (transicion.EsFallo)
            return Result.Failure(transicion.Error);

        var texto = string.IsNullOrWhiteSpace(comentario) ? null : comentario.Trim();
        if (texto is { Length: > Observaciones.LargoMaximo })
            return Result.Failure(RevisionErrors.ComentarioDemasiadoLargo);

        Estado = transicion.Valor;
        _historialDeRevisiones.Add(new DecisionDeRevision(TipoDeDecision.Aprobado, decisorId, ahora, versionRevisada, texto));
        RegistrarCambio();
        Raise(new ProgramaDeBecaAprobado(Id, decisorId, CoordinadorId, versionRevisada, texto, ahora));
        return Result.Success();
    }

    /// <summary>
    /// CA-28.2: la Dirección devuelve un programa Pendiente de aprobación con observaciones → En configuración.
    /// Las observaciones ya vienen validadas (<see cref="Observaciones"/>, CA-28.3).
    /// Levanta <see cref="ProgramaDeBecaDevuelto"/>.
    /// </summary>
    public Result Devolver(Guid decisorId, int versionRevisada, Observaciones observaciones, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(observaciones);

        var version = VerificarVersionRevisada(versionRevisada);
        if (version.EsFallo)
            return version;

        var transicion = EstadoActual.Devolver();
        if (transicion.EsFallo)
            return Result.Failure(transicion.Error);

        Estado = transicion.Valor;
        UltimasObservaciones = observaciones;
        _historialDeRevisiones.Add(new DecisionDeRevision(TipoDeDecision.Devuelto, decisorId, ahora, versionRevisada, observaciones.Valor));
        RegistrarCambio();
        Raise(new ProgramaDeBecaDevuelto(Id, decisorId, CoordinadorId, versionRevisada, observaciones.Valor, ahora));
        return Result.Success();
    }

    private Result VerificarVersionRevisada(int versionRevisada)
        => versionRevisada == VersionDeRevision
            ? Result.Success()
            : Result.Failure(RevisionErrors.VersionDesactualizada(versionRevisada, VersionDeRevision));

    /// <summary>Cada cambio del agregado cambia lo que la Dirección revisa: sube la versión.</summary>
    private void RegistrarCambio() => VersionDeRevision++;
}
