using Ascenso.Programas.Domain.Programas.Reservas;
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
    private readonly List<ReservaDePresupuesto> _reservas = new();
    // No readonly: Infraestructura reconstruye la lista al leer (columna JSON). Solo se modifica con Aprobar/Devolver.
    private List<DecisionDeRevision> _historialDeRevisiones = new();
    private List<MovimientoDeDesembolso> _movimientosDeDesembolso = new();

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

    /// <summary>HU-33: reservas Vigentes y Liberadas (historial completo).</summary>
    public IReadOnlyCollection<ReservaDePresupuesto> Reservas => _reservas.AsReadOnly();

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

    /// <summary>HU-33 (CA-32.1): Σ lo no desembolsado de las reservas Vigentes.</summary>
    public Dinero Comprometido => Dinero.Crear(_reservas.Where(r => r.EstaVigente).Sum(r => r.Pendiente)).Valor;

    /// <summary>HU-32 (CA-32.1): desglose del comprometido por origen (ofertas emitidas, becas sin desembolsar, renovaciones pendientes).</summary>
    public Dinero ComprometidoPor(OrigenDeReserva origen)
        => Dinero.Crear(_reservas.Where(r => r.EstaVigente && r.Origen == origen).Sum(r => r.Pendiente)).Valor;

    /// <summary>HU-33 (CA-32.1): Σ lo desembolsado de todas las reservas (Vigentes y Liberadas).</summary>
    public Dinero Desembolsado => Dinero.Crear(_reservas.Sum(r => r.MontoDesembolsado.Valor)).Valor;

    /// <summary>HU-33: total − comprometido − desembolsado. Nunca negativo (INV-PRG-04, CA-33.6).</summary>
    public Dinero Disponible => Dinero.Crear(PresupuestoTotal.Valor - Comprometido.Valor - Desembolsado.Valor).Valor;

    /// <summary>HU-33 (CA-32.2): cupo menos las reservas Vigentes que lo ocupan.</summary>
    public int CupoDisponible => Cupo.Valor - _reservas.Count(r => r.EstaVigente && r.OcupaCupo);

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

        programa.Raise(new ProgramaDeBecaRegistrado(programa.Id, coordinadorId, ahora)
        {
            Nombre = programa.Nombre.Valor,
            PeriodoInicioId = programa.PeriodoInicioId,
            Cobertura = programa.Cobertura.Tipo.ToString(),
            Cupo = programa.Cupo.Valor,
            PresupuestoTotal = programa.PresupuestoTotal.Valor
        });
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
    /// Modifica los datos en configuración o aumenta el cupo en un programa vigente (FA-5, FA-5b).
    /// Registra el cambio con <see cref="ProgramaDeBecaModificado"/>.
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
        var nombreAnterior = Nombre.Valor;
        var cupoAnterior = Cupo.Valor;

        if (Estado == EstadoPrograma.Vigente)
        {
            if (Nombre != nuevoNombre || Descripcion != nuevaDescripcion || Cobertura != nuevaCobertura ||
                Duracion != nuevaDuracion || PermiteAcumulacion != permiteAcumulacion || ExigeCompromiso != exigeCompromiso)
                return Result.Failure(ProgramaErrors.ModificacionNoPermitida);

            var resultado = AumentarCupo(nuevoCupo);
            if (resultado.EsFallo)
                return resultado;
        }
        else
        {
            if (Estado != EstadoPrograma.EnConfiguracion)
                return Result.Failure(ProgramaErrors.ModificacionNoPermitida);

            var validacionCobertura = nuevaCobertura.Validar();
            if (validacionCobertura.EsFallo)
                return Result.Failure(validacionCobertura.Error);

            Nombre = nuevoNombre;
            Descripcion = nuevaDescripcion;
            Cobertura = nuevaCobertura;
            Cupo = nuevoCupo;
            Duracion = nuevaDuracion;
            PermiteAcumulacion = permiteAcumulacion;
            ExigeCompromiso = exigeCompromiso;
            RegistrarCambio();
        }

        Raise(new ProgramaDeBecaModificado(Id, nombreAnterior, Nombre.Valor, ahora)
        {
            CupoAnterior = cupoAnterior,
            CupoNuevo = Cupo.Valor
        });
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
    // ── Presupuesto y cupo (HU-33) ────────────────────────────────────────────

    /// <summary>
    /// HU-33 pasos 3–5, FA-1, FA-2: valida y reserva en una sola operación. El repositorio cargó el programa con
    /// bloqueo (<c>FOR UPDATE</c>), así que el cálculo usa los datos transaccionales. Un rechazo del negocio es un
    /// resultado (con su evento), no un error.
    /// </summary>
    public Result<ResultadoDeReserva> Reservar(SolicitudDeReserva solicitud, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        if (Estado != EstadoPrograma.Vigente) return Result.Failure<ResultadoDeReserva>(ProgramaErrors.NoVigente);   // INV-PRG-06

        var repetida = _reservas.FirstOrDefault(r => r.OperacionId == solicitud.OperacionId);
        if (repetida is not null)
        {
            if ((repetida.BecaDeRenovacionId.HasValue || solicitud.BecaDeRenovacionId.HasValue)
                && (repetida.Origen != solicitud.Origen || repetida.OrigenId != solicitud.OrigenId
                    || repetida.BecaDeRenovacionId != solicitud.BecaDeRenovacionId
                    || repetida.PeriodoAcademicoId != solicitud.PeriodoAcademicoId
                    || repetida.MontoReservado.Valor != solicitud.Monto))
                return Result.Failure<ResultadoDeReserva>(ReservaErrors.OperacionEnConflicto);
            return Result.Success(ResultadoDeReserva.DeAceptada(repetida.Id, repetida.MontoReservado.Valor, Disponible.Valor, CupoDisponible));
        }

        var monto = Dinero.Crear(solicitud.Monto);
        if (solicitud.Monto <= 0 || monto.EsFallo) return Result.Failure<ResultadoDeReserva>(ReservaErrors.MontoInvalido);
        if (solicitud.Origen == OrigenDeReserva.Beca) return Result.Failure<ResultadoDeReserva>(ReservaErrors.OrigenInvalido);
        if (solicitud.OrigenId == Guid.Empty) return Result.Failure<ResultadoDeReserva>(ReservaErrors.OrigenRequerido);
        if (solicitud.PeriodoAcademicoId == Guid.Empty) return Result.Failure<ResultadoDeReserva>(ReservaErrors.PeriodoRequerido);
        if (solicitud.BecaDeRenovacionId is Guid beca &&
            (solicitud.Origen != OrigenDeReserva.Renovacion || beca == Guid.Empty
             || !_reservas.Any(r => r.Origen == OrigenDeReserva.Beca && r.OrigenId == beca && r.EstaVigente)))
            return Result.Failure<ResultadoDeReserva>(ReservaErrors.OrigenInvalido);
        if (solicitud.BecaDeRenovacionId is Guid becaRenovada && _reservas.Any(r =>
                r.CorrespondeABeca(becaRenovada) && r.PeriodoAcademicoId == solicitud.PeriodoAcademicoId
                && (r.EstaVigente || r.MontoDesembolsado.Valor > 0)))
            return Result.Failure<ResultadoDeReserva>(ReservaErrors.OrigenYaReservado);
        if (_reservas.Any(r => r.EstaVigente && r.OrigenId == solicitud.OrigenId))                                    // RI-33.1
            return Result.Failure<ResultadoDeReserva>(ReservaErrors.OrigenYaReservado);

        if (solicitud.Monto > Disponible.Valor)                                                                      // FA-1, CA-33.2
            return Result.Success(Rechazar(solicitud, MotivoDeRechazo.PresupuestoInsuficiente, ahora));
        if (solicitud.Origen == OrigenDeReserva.Oferta && CupoDisponible <= 0)                                       // FA-2, CA-33.3
            return Result.Success(Rechazar(solicitud, MotivoDeRechazo.SinCupoDisponible, ahora));

        var reserva = ReservaDePresupuesto.Crear(Id, solicitud, monto.Valor, ahora);
        _reservas.Add(reserva);
        RegistrarCambio();
        Raise(new PresupuestoReservado(Id, reserva.Id, solicitud.Origen.ToString(), solicitud.OrigenId, solicitud.PeriodoAcademicoId,
            solicitud.Monto, Disponible.Valor, CupoDisponible, ahora));
        return Result.Success(ResultadoDeReserva.DeAceptada(reserva.Id, solicitud.Monto, Disponible.Valor, CupoDisponible));
    }

    private ResultadoDeReserva Rechazar(SolicitudDeReserva s, MotivoDeRechazo motivo, DateTimeOffset ahora)
    {
        // RI-33.2: el rechazo queda en la bitácora aunque el presupuesto no cambie.
        Raise(new ReservaDePresupuestoRechazada(Id, s.Origen.ToString(), s.OrigenId, s.Monto, Disponible.Valor, CupoDisponible,
            motivo.ToString(), ahora));
        return ResultadoDeReserva.DeRechazada(motivo, s.Monto, Disponible.Valor, CupoDisponible);
    }

    /// <summary>HU-35: vincula a la beca la misma reserva vigente de la oferta, con su presupuesto y cupo.</summary>
    public Result VincularReservaABeca(Guid reservaId, Guid ofertaId, Guid becaId)
    {
        if (ofertaId == Guid.Empty || becaId == Guid.Empty)
            return Result.Failure(ReservaErrors.OrigenRequerido);
        var reserva = _reservas.FirstOrDefault(r => r.Id == reservaId);
        if (reserva?.Origen == OrigenDeReserva.Beca && reserva.OrigenId == becaId && reserva.OfertaOriginalId == ofertaId)
            return Result.Success();
        if (reserva is null || reserva.Origen != OrigenDeReserva.Oferta || reserva.OrigenId != ofertaId || !reserva.EstaVigente)
            return Result.Failure(ReservaErrors.NoVigenteParaOferta);
        if (_reservas.Any(r => r.EstaVigente && r.OrigenId == becaId))
            return Result.Failure(ReservaErrors.OrigenYaReservado);

        reserva.VincularABeca(ofertaId, becaId);
        RegistrarCambio();
        return Result.Success();
    }

    /// <summary>
    /// HU-33 FA-4 (CA-33.5): libera lo no desembolsado de la reserva del origen y su cupo. Si ya estaba liberada,
    /// devuelve 0 sin otro evento (CA-36.4). Un reintento de la misma operación conserva cualquier reserva posterior.
    /// </summary>
    public Result<decimal> Liberar(Guid origenId, Guid operacionId, DateTimeOffset ahora, bool repetirMontoConfirmado = false)
    {
        var reservas = _reservas.Where(r => r.OrigenId == origenId).ToList();
        if (reservas.Count == 0) return Result.Failure<decimal>(ReservaErrors.NoEncontrada);
        var liberadaEnEstaOperacion = reservas.Find(r => r.OperacionDeLiberacionId == operacionId);
        if (liberadaEnEstaOperacion is not null)
        {
            if (!repetirMontoConfirmado) return Result.Success(0m);
            return liberadaEnEstaOperacion.MontoLiberadoOriginal is decimal monto
                ? Result.Success(monto)
                : Result.Failure<decimal>(ReservaErrors.ResultadoDeLiberacionNoDisponible);
        }

        var vigente = reservas.FirstOrDefault(r => r.EstaVigente);
        if (vigente is null) return Result.Success(0m);

        var liberado = vigente.Liberar(operacionId, ahora);
        RegistrarCambio();
        Raise(new PresupuestoLiberado(Id, vigente.Id, vigente.Origen.ToString(), origenId, liberado, Disponible.Valor, ahora));
        return Result.Success(liberado);
    }

    public Guid? ReservaDelDesembolso(Guid desembolsoId)
        => _movimientosDeDesembolso.Find(m => m.OperacionId == desembolsoId && !m.EsLiberacionParcial && m.PagoOriginalId is null)?.ReservaId;

    /// <summary>Imputa el pago por su instante de confirmación, incluso si se notificó tras el cierre terminal.</summary>
    public Result ImputarDesembolso(Guid reservaId, decimal monto, Guid operacionId, DateTimeOffset ahora)
    {
        if (operacionId == Guid.Empty) return Result.Failure(ReservaErrors.OperacionRequerida);
        var dinero = Dinero.CrearPositivo(monto);
        if (dinero.EsFallo) return Result.Failure(dinero.Error);

        var movimiento = new MovimientoDeDesembolso(operacionId, reservaId, monto, null);
        var previo = _movimientosDeDesembolso.Find(m => m.OperacionId == operacionId);
        if (previo is not null)
            return previo == movimiento ? Result.Success() : Result.Failure(ReservaErrors.OperacionEnConflicto);

        var reserva = _reservas.Find(r => r.Id == reservaId
            && (r.Origen == OrigenDeReserva.Beca || r.BecaDeRenovacionId.HasValue));
        // El cierre terminal usa la reserva como clave. No reabrir liberaciones ordinarias
        // ni consumir presupuesto ya comprometido en otra beca.
        if (reserva is null || monto > reserva.Pendiente ||
            (!reserva.EstaVigente && (reserva.OperacionDeLiberacionId != reserva.Id ||
                reserva.LiberadaEn is not { } cierre || ahora < reserva.ReservadaEn ||
                ahora > cierre || monto > Disponible.Valor)))
            return Result.Failure(ReservaErrors.DesembolsoSinReserva);

        reserva.AplicarMovimientoDeDesembolso(monto);
        _movimientosDeDesembolso.Add(movimiento);
        RegistrarCambio();
        Raise(new DesembolsoImputado(Id, reservaId, reserva.BecaDeRenovacionId ?? reserva.OrigenId, operacionId, monto, ahora));
        return Result.Success();
    }

    /// <summary>Devuelve todo o parte de un pago. Si su reserva sigue vigente, repone el comprometido.</summary>
    public Result RevertirDesembolso(Guid pagoOriginalId, decimal monto, Guid operacionId, DateTimeOffset ahora,
        Guid? reservaEsperadaId = null)
    {
        if (operacionId == Guid.Empty) return Result.Failure(ReservaErrors.OperacionRequerida);
        var dinero = Dinero.CrearPositivo(monto);
        if (dinero.EsFallo) return Result.Failure(dinero.Error);

        var previo = _movimientosDeDesembolso.Find(m => m.OperacionId == operacionId);
        if (previo is not null)
            return previo.PagoOriginalId == pagoOriginalId && previo.Monto == monto
                && (reservaEsperadaId is null || previo.ReservaId == reservaEsperadaId)
                ? Result.Success() : Result.Failure(ReservaErrors.OperacionEnConflicto);

        var pago = _movimientosDeDesembolso.Find(m => m.OperacionId == pagoOriginalId && !m.EsLiberacionParcial && m.PagoOriginalId is null);
        if (pago is null || (reservaEsperadaId is not null && pago.ReservaId != reservaEsperadaId))
            return Result.Failure(ReservaErrors.DesembolsoNoEncontrado);

        var devuelto = _movimientosDeDesembolso.Where(m => m.PagoOriginalId == pagoOriginalId).Sum(m => m.Monto);
        if (monto > pago.Monto - devuelto) return Result.Failure(ReservaErrors.DevolucionExcedePago);

        var reserva = _reservas.Single(r => r.Id == pago.ReservaId);
        reserva.AplicarMovimientoDeDesembolso(-monto);
        _movimientosDeDesembolso.Add(new MovimientoDeDesembolso(operacionId, reserva.Id, monto, pagoOriginalId));
        RegistrarCambio();
        Raise(new DesembolsoRevertido(Id, reserva.Id, reserva.BecaDeRenovacionId ?? reserva.OrigenId, operacionId, pagoOriginalId, monto, ahora));
        return Result.Success();
    }

    public Result LiberarPorPeriodoCerrado(Guid reservaId, Guid desembolsoId, decimal monto, DateTimeOffset ahora)
    {
        if (desembolsoId == Guid.Empty) return Result.Failure(ReservaErrors.OperacionRequerida);
        var importe = Dinero.CrearPositivo(monto);
        if (importe.EsFallo) return Result.Failure(importe.Error);
        var movimiento = new MovimientoDeDesembolso(desembolsoId, reservaId, monto, null, EsLiberacionParcial: true);
        var previo = _movimientosDeDesembolso.Find(m => m.OperacionId == desembolsoId);
        if (previo != null)
            return previo == movimiento ? Result.Success() : Result.Failure(ReservaErrors.OperacionEnConflicto);
        var reserva = _reservas.Find(r => r.Id == reservaId &&
            (r.Origen == OrigenDeReserva.Beca || r.BecaDeRenovacionId.HasValue));
        if (reserva is null) return Result.Failure(ReservaErrors.DesembolsoSinReserva);
        if (!reserva.EstaVigente) return Result.Success();
        if (monto > reserva.Pendiente) return Result.Failure(ReservaErrors.MontoInvalido);
        reserva.LiberarParcialmente(monto);
        _movimientosDeDesembolso.Add(movimiento);
        RegistrarCambio();
        Raise(new SaldoDePeriodoLiberado(Id, reservaId, reserva.BecaDeRenovacionId ?? reserva.OrigenId,
            desembolsoId, monto, ahora));
        return Result.Success();
    }

    private void RegistrarCambio() => VersionDeRevision++;
}
