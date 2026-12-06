using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Calendario;

/// <summary>
/// Raíz del calendario académico (HU-78, RF-38). Hay una sola instancia: las reglas cruzan periodos, así que el
/// calendario completo es el límite de consistencia. Concurrencia optimista por versión: dos cambios simultáneos
/// no pueden dejar dos periodos Actuales (CA-78.3).
/// <para>Invariantes: I-CA1 un único Actual · I-CA2 sin solapamiento y códigos únicos · I-CA3 Anterior no se edita
/// · I-CA4 no se elimina un periodo en uso (docs/ddd/area-7/10-agregado-calendario-academico.md).</para>
/// </summary>
public sealed class CalendarioAcademico : RaizDeAgregado
{
    /// <summary>Identificador fijo de la única instancia del calendario.</summary>
    public static readonly Guid IdUnico = Guid.Parse("00000000-0000-0000-0000-0000000ca1e0");

    /// <summary>Días antes del fin del periodo actual en que se avisa que falta el siguiente (HU-78 FA-6).</summary>
    public const int DiasDeAvisoDePeriodoFaltante = 30;

    private readonly List<PeriodoAcademico> _periodos = new();

    private CalendarioAcademico() { } // EF Core

    public Guid Id { get; private set; }

    public IReadOnlyList<PeriodoAcademico> Periodos => _periodos.OrderBy(p => p.Rango.Inicio).ToList();

    /// <summary>Periodo actual para el que ya se avisó que falta el siguiente (se avisa una sola vez).</summary>
    public string? AvisoDePeriodoFaltanteEnviadoPara { get; private set; }

    public PeriodoAcademico? Actual => _periodos.SingleOrDefault(p => p.Estado == EstadoDePeriodo.Actual);

    public static CalendarioAcademico Nuevo() => new() { Id = IdUnico };

    public PeriodoAcademico? Buscar(CodigoDePeriodo codigo) => _periodos.SingleOrDefault(p => p.Codigo == codigo);

    /// <summary>
    /// Crea un periodo Futuro (CA-78.1). Arranque del sistema (D-A7-05): si todavía no hay periodo Actual y el
    /// nuevo ya empezó, queda Actual directamente. Un periodo que ya terminó se registra como Anterior (carga
    /// histórica para los filtros, CA-78.5) y nunca pasa a Actual.
    /// </summary>
    public Result<PeriodoAcademico> CrearPeriodo(CodigoDePeriodo codigo, RangoDeFechas rango, DateOnly hoy, DateTimeOffset ahora)
    {
        if (Buscar(codigo) is not null)
            return CalendarioErrors.CodigoRepetido(codigo);
        if (BuscarSolapado(rango, excepto: null) is { } solapado)
            return CalendarioErrors.Solapamiento(solapado.Codigo);

        var estado = rango.Fin < hoy ? EstadoDePeriodo.Anterior
            : Actual is null && rango.Inicio <= hoy ? EstadoDePeriodo.Actual
            : EstadoDePeriodo.Futuro;
        var periodo = new PeriodoAcademico(PeriodoId.Nuevo(), codigo, rango, estado);
        _periodos.Add(periodo);

        Registrar(new PeriodoAcademicoCreado(periodo.Id, codigo.Valor, rango.Inicio, rango.Fin, estado, ahora));
        if (estado == EstadoDePeriodo.Actual)
            Registrar(new PeriodoActualCambiado(null, codigo.Valor, periodo.Id, rango.Inicio, rango.Fin,
                Anticipado: false, Justificacion: null, ahora));

        return periodo;
    }

    /// <summary>
    /// Edita un periodo (HU-78 FA-3): un Futuro cambia cualquier fecha; del Actual solo la fecha de fin; un
    /// Anterior no se edita. Nunca puede quedar solapado con otro.
    /// </summary>
    public Result EditarFechas(CodigoDePeriodo codigo, RangoDeFechas rango, DateTimeOffset ahora)
    {
        if (Buscar(codigo) is not { } periodo)
            return CalendarioErrors.PeriodoNoEncontrado(codigo.Valor);

        switch (periodo.Estado)
        {
            case EstadoDePeriodo.Anterior:
                return CalendarioErrors.AnteriorNoEditable(codigo);
            case EstadoDePeriodo.Actual when rango.Inicio != periodo.Rango.Inicio:
                return CalendarioErrors.InicioDelActualNoEditable(codigo);
        }

        if (BuscarSolapado(rango, excepto: periodo) is { } solapado)
            return CalendarioErrors.Solapamiento(solapado.Codigo);

        if (periodo.Rango == rango)
            return Result.Exito();

        periodo.CambiarFechas(rango);
        if (periodo.Estado == EstadoDePeriodo.Actual)
            AvisoDePeriodoFaltanteEnviadoPara = null; // con otra fecha de fin, el aviso de FA-6 vuelve a evaluarse

        Registrar(new PeriodoAcademicoModificado(periodo.Id, codigo.Valor, rango.Inicio, rango.Fin, ahora));
        return Result.Exito();
    }

    /// <summary>Elimina un periodo Futuro sin programas, ciclos ni becas ligados (HU-78 FA-4, CA-78.6).</summary>
    public Result EliminarPeriodo(CodigoDePeriodo codigo, bool estaLigado, DateTimeOffset ahora)
    {
        if (Buscar(codigo) is not { } periodo)
            return CalendarioErrors.PeriodoNoEncontrado(codigo.Valor);
        if (periodo.Estado != EstadoDePeriodo.Futuro)
            return CalendarioErrors.SoloFuturoEliminable(codigo);
        if (estaLigado)
            return CalendarioErrors.PeriodoEnUso(codigo);

        _periodos.Remove(periodo);
        Registrar(new PeriodoAcademicoEliminado(periodo.Id, codigo.Valor, ahora));
        return Result.Exito();
    }

    /// <summary>
    /// La Dirección adelanta el periodo siguiente con una justificación (HU-78 FA-2). Solo el Futuro más próximo:
    /// adelantar uno posterior dejaría periodos salteados.
    /// </summary>
    public Result ActivarAnticipadamente(CodigoDePeriodo codigo, string? justificacion, DateTimeOffset ahora)
    {
        if (Buscar(codigo) is not { } periodo)
            return CalendarioErrors.PeriodoNoEncontrado(codigo.Valor);
        if (periodo.Estado != EstadoDePeriodo.Futuro)
            return CalendarioErrors.SoloFuturoActivable(codigo);
        if (string.IsNullOrWhiteSpace(justificacion))
            return CalendarioErrors.JustificacionRequerida;

        var siguiente = _periodos.Where(p => p.Estado == EstadoDePeriodo.Futuro).MinBy(p => p.Rango.Inicio)!;
        if (siguiente != periodo)
            return CalendarioErrors.NoEsElSiguiente(codigo, siguiente.Codigo);

        Activar(periodo, anticipado: true, justificacion.Trim(), ahora);
        return Result.Exito();
    }

    /// <summary>
    /// Cambio automático (CA-78.3): si un periodo Futuro ya empezó, pasa a Actual y el anterior a Anterior.
    /// Si el proceso estuvo detenido y empezaron varios, queda Actual el más reciente. Devuelve si hubo cambio.
    /// </summary>
    public bool ActivarPeriodosQueInician(DateOnly hoy, DateTimeOffset ahora)
    {
        var iniciados = _periodos
            .Where(p => p.Estado == EstadoDePeriodo.Futuro && p.Rango.Inicio <= hoy)
            .OrderBy(p => p.Rango.Inicio)
            .ToList();
        if (iniciados.Count == 0)
            return false;

        foreach (var salteado in iniciados.SkipLast(1))
            salteado.PasarAAnterior();

        Activar(iniciados[^1], anticipado: false, justificacion: null, ahora);
        return true;
    }

    /// <summary>
    /// Avisa una sola vez por periodo actual si faltan 30 días o menos para su fin y no hay periodo Futuro
    /// (HU-78 FA-6). Devuelve si se registró el aviso.
    /// </summary>
    public bool VerificarPeriodoSiguiente(DateOnly hoy, DateTimeOffset ahora)
    {
        if (Actual is not { } actual)
            return false;
        if (_periodos.Any(p => p.Estado == EstadoDePeriodo.Futuro))
            return false;
        if (actual.Rango.Fin.DayNumber - hoy.DayNumber > DiasDeAvisoDePeriodoFaltante)
            return false;
        if (AvisoDePeriodoFaltanteEnviadoPara == actual.Codigo.Valor)
            return false;

        AvisoDePeriodoFaltanteEnviadoPara = actual.Codigo.Valor;
        Registrar(new PeriodoSiguienteFaltante(actual.Codigo.Valor, actual.Rango.Fin, ahora));
        return true;
    }

    private void Activar(PeriodoAcademico nuevo, bool anticipado, string? justificacion, DateTimeOffset ahora)
    {
        var anterior = Actual;
        anterior?.PasarAAnterior();
        nuevo.PasarAActual();
        AvisoDePeriodoFaltanteEnviadoPara = null;

        Registrar(new PeriodoActualCambiado(anterior?.Codigo.Valor, nuevo.Codigo.Valor, nuevo.Id,
            nuevo.Rango.Inicio, nuevo.Rango.Fin, anticipado, justificacion, ahora));
    }

    private PeriodoAcademico? BuscarSolapado(RangoDeFechas rango, PeriodoAcademico? excepto) =>
        _periodos.FirstOrDefault(p => p != excepto && p.Rango.SeSolapaCon(rango));
}
