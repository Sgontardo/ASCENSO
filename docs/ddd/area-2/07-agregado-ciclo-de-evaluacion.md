# 07 · Agregado CicloDeEvaluacion (core)

**HU:** HU-15, HU-16, HU-19 · **RF:** RF-06, RF-07, RF-08

```csharp
public class CicloDeEvaluacion : RaizDeAgregado
{
    public CicloId Id { get; }
    public ProgramaId ProgramaId { get; }
    public DateTimeOffset AperturaDelCiclo { get; }                  // del ciclo de postulación (Área 1); ordena los ciclos (RD-45)
    public Rubrica Rubrica { get; private set; }
    public PeriodoDeRevision Periodo { get; private set; }          // NoIniciado | Abierto(fechaLimite) | Cerrado(fecha)
    private readonly List<ExcepcionDeEvaluadorUnico> _excepciones = new();

    // HU-15 (D-A2-02: errores como Result, decisión 26 de 18)
    public Result GuardarRubrica(DefinicionDeRubrica definicion, DateTimeOffset ahora);
    //   Congelada → Rubrica.Congelada · valida criterios (RD-42, RD-43), suma = 100, umbral y mínimo
    //   Borrador → Vigente: RubricaGuardada · Vigente con cambios: RubricaModificada · sin cambios: nada (RD-44)
    //   si falla, el agregado no cambia (RD-40)

    // HU-16 (la HU-15 implementó la versión mínima, solo con el congelamiento)
    public Result RegistrarAsignacion(FechaLimite? fechaLimiteSiEsPrimera, DateTimeOffset ahora);
    //   Borrador → Ciclo.RubricaNoVigente (RD-41) · Cerrado → Ciclo.PeriodoDeRevisionCerrado (RD-55)
    //   primera: sin fecha → Ciclo.FechaLimiteRequerida; con fecha → abre el periodo y congela → RubricaCongelada (RD-06, RD-47)
    //   siguientes: éxito sin cambios; la fecha no cambia
    public Result AutorizarEvaluadorUnico(PostulacionId postulacionId, Justificacion justificacion,
                                          UsuarioId coordinadorId, DateTimeOffset ahora); // → ExcepcionDeEvaluadorUnicoAutorizada (una por postulación, RD-53)
    public int MinimoDeEvaluacionesPara(PostulacionId postulacionId);           // 2, o 1 con excepción
    public bool EsPrimeraAsignacion => Periodo.Estado == EstadoPeriodo.NoIniciado;

    // HU-19
    public Result CerrarPeriodoDeRevision(AvanceDeRevision avance, UsuarioId coordinadorId, DateTimeOffset ahora);
    //   NoIniciado → Ciclo.RevisionNoIniciada · Cerrado → Ciclo.PeriodoDeRevisionCerrado (RD-74)
    //   pendientes → Ciclo.EvaluacionesPendientes (FA-1, RD-72) · Enviadas < mínimo o sin evaluaciones → Ciclo.PostulacionesBajoMinimo (FA-2, RD-73)
    //   si no: Periodo Cerrado + PeriodoDeRevisionCerrado con los evaluadores a notificar (RD-79)
    public Result RegistrarVencimientoDeLaRevision(int pendientes, DateTimeOffset ahora);
    //   abierto, vencido, con pendientes y sin alerta previa → VencimientoNotificadoEn + FechaLimiteDeRevisionVencida (FA-3, RD-78)

    public bool RevisionAbierta => Periodo.EstaAbierto;
}
```

**`Rubrica`** (entidad interna, no se accede desde fuera del ciclo):

```csharp
public class Rubrica
{
    private readonly List<Criterio> _criterios = new();
    public EstadoRubrica Estado { get; private set; }               // Borrador | Vigente | Congelada
    public UmbralDeDiscrepancia Umbral { get; private set; }
    public PuntajeMinimoDeAprobacion? PuntajeMinimo { get; private set; }

    // La validación la hace CicloDeEvaluacion.GuardarRubrica antes de tocar la rúbrica:
    // suma ≠ 100 → Rubrica.PesosNoSumanCien ("La suma de los pesos debe ser exactamente 100%. Suma actual: {X}%").
    // Cada Peso > 0 y cada RangoDePuntuacion válido ya lo garantizan sus Value Objects (Crear → Result).
    internal void Reemplazar(IReadOnlyList<Criterio> criterios, UmbralDeDiscrepancia umbral,
                             PuntajeMinimoDeAprobacion? minimo);    // Borrador o Vigente → Vigente

    internal void Congelar() => Estado = EstadoRubrica.Congelada;

    // HU-18: criterio ajeno, fuera de rango y, si exigirCompletas, criterios sin puntuación o comentario (RD-64)
    public Result VerificarNotas(IReadOnlyCollection<NotaDeCriterio> notas, bool exigirCompletas);

    // Fórmula de las convenciones del Área 2:  P = Σ (nota_i − min_i) / (max_i − min_i) · w_i  (redondeo solo al final)
    public Puntaje CalcularPuntaje(IReadOnlyCollection<NotaDeCriterio> notas) { ... }
}
```

- **Fábrica:** `CicloDeEvaluacion.Abrir(cicloId, programaId, aperturaDelCiclo)` crea el ciclo con rúbrica en Borrador. La crea el caso de uso `GuardarRubricaDelCiclo` la primera vez, después de comprobar el ciclo de postulación con `ICatalogoDeCiclos` (RD-46).
- **Copia del ciclo anterior (HU-15 paso 2):** es la consulta `ObtenerRubricaDelCicloAnterior` (RD-45), no una fábrica. Devuelve la rúbrica Vigente o Congelada del ciclo más reciente del programa, con el puntaje mínimo, y no crea un Borrador.
- La rúbrica se fija **por ciclo** para no alterar evaluaciones de ciclos pasados (nota de HU-15).

## Estados de la rúbrica

```mermaid
stateDiagram-v2
    [*] --> Borrador : CicloDeEvaluacion.Abrir
    Borrador --> Vigente : GuardarRubrica valida y suma de pesos igual a 100
    Vigente --> Vigente : GuardarRubrica con cambios emite RubricaModificada
    Vigente --> Vigente : GuardarRubrica sin cambios no emite evento
    Vigente --> Congelada : RegistrarAsignacion primera congela la rúbrica
    Congelada --> [*]
    note right of Borrador
      GuardarRubrica valida criterios, umbral y suma exacta de pesos igual a 100.
      Si falla, la rúbrica no cambia.
    end note
    note right of Congelada
      GuardarRubrica devuelve Rubrica.Congelada y no modifica nada.
      La primera asignación exige fecha límite futura y abre el periodo.
    end note
```

## Estados del periodo de revisión

```mermaid
stateDiagram-v2
    [*] --> NoIniciado : Abrir ciclo con rúbrica en Borrador
    NoIniciado --> Abierto : primera asignación con fecha límite futura
    Abierto --> Abierto : asignaciones siguientes sin cambiar la fecha límite
    Abierto --> Abierto : alerta única de vencimiento con evaluaciones pendientes
    Abierto --> Cerrado : cierre sin pendientes y con mínimos enviados
    Cerrado --> [*]
    note right of Abierto
      La fecha límite vencida no cierra el periodo.
      RegistrarVencimientoDeLaRevision marca VencimientoNotificadoEn una sola vez.
    end note
    note right of Cerrado
      Habilita Ranking.Consolidar. El cierre es definitivo y no se reabre.
    end note
```
