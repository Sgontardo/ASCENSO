# 08 · Agregado Evaluacion (core)

**HU:** HU-16, HU-17, HU-18, HU-22 · **RF:** RF-06, RF-08, RF-09

```csharp
public class Evaluacion : RaizDeAgregado
{
    public EvaluacionId Id { get; }
    public CicloId CicloId { get; }
    public PostulacionId PostulacionId { get; }
    public PostulanteId PostulanteId { get; }        // para excluir al evaluador de otras postulaciones del mismo postulante (CA-17.5)
    public UsuarioId EvaluadorId { get; }
    public bool EsAdicional { get; }
    public FechaLimite? FechaLimiteAdicional { get; } // obligatoria y futura en adicionales (HU-22, RD-91)
    public DateTimeOffset? VencimientoNotificadoEn { get; } // marca técnica idempotente de aviso (sin estado Vencida, RD-94)
    public EstadoEvaluacion Estado { get; private set; }   // Asignada | EnBorrador | Enviada | Anulada
    public DeclaracionDeConflicto? Declaracion { get; private set; }
    public IReadOnlyList<NotaDeCriterio> Notas => _notas;
    public Puntaje? Puntaje { get; private set; }

    public bool PuedeVerExpediente => Declaracion is { TieneConflicto: false } && Estado != EstadoEvaluacion.Anulada;
    public bool EsValida => Estado != EstadoEvaluacion.Anulada;   // RD-07

    // HU-17 (Result + ahora, D-A2-02): Anulada → Evaluacion.Anulada (RD-58) · periodo cerrado → Evaluacion.RevisionCerrada (FA-5)
    public Result DeclararSinConflicto(PeriodoDeRevision periodo, DateTimeOffset ahora);
    //   ya declarada → éxito sin evento (RD-57); si no → DeclaracionSinConflictoRegistrada
    public Result DeclararConflicto(CausaDeConflicto causa, Justificacion explicacion,
                                    PeriodoDeRevision periodo, DateTimeOffset ahora);
    //   desde Asignada, EnBorrador o Enviada (FA-2) → Anulada (motivo Conflicto) + ConflictoDeInteresDeclarado + EvaluacionAnulada
    // HU-18 (Result + ahora, D-A2-02; ambos reciben la rúbrica porque el borrador también valida el rango, RD-64)
    public Result GuardarBorrador(IReadOnlyCollection<NotaDeCriterio> notas, Rubrica rubrica, PeriodoDeRevision periodo, DateTimeOffset ahora);
    //   reemplaza las notas, → EnBorrador, BorradorGuardadoEn = ahora; sin evento (RD-65)
    public Result Enviar(IReadOnlyCollection<NotaDeCriterio> notas, Rubrica rubrica, PeriodoDeRevision periodo, DateTimeOffset ahora);
    //   notas completas → Puntaje, Enviada, EnviadaEn = ahora + EvaluacionEnviada (sin notas); si falla no cambia nada (RD-66)
    public void AnularPorDesactivacionDelMiembro(IReloj reloj);            // solo si Asignada o EnBorrador → EvaluacionAnulada
    // HU-22 (RD-91, RD-94): si es adicional, declara/guarda/envía con revisión Cerrada mientras FechaLimiteAdicional > ahora;
    //   Enviada no declara conflicto; vencida sin enviar registra una sola vez EvaluacionAdicionalVencida
    public Result RegistrarVencimientoAdicional(DateTimeOffset ahora);
}
```

La regla vive en la raíz. *Boceto original; la versión implementada (HU-18) devuelve `Result` (`Evaluacion.Anulada`, `Evaluacion.YaEnviada`, `Evaluacion.DeclaracionPendiente`, `Evaluacion.RevisionCerrada`, y los de `Rubrica.VerificarNotas`), recibe `ahora` y no tiene todavía `PuedeRecibirEnvio`, que llega con la evaluación adicional (HU-22):*

```csharp
public void Enviar(IEnumerable<NotaDeCriterio> notas, Rubrica rubrica, PeriodoDeRevision periodo, IReloj reloj)
{
    if (Estado == EstadoEvaluacion.Anulada)  throw new EvaluacionAnuladaException();          // HU-18 FA-6
    if (Estado == EstadoEvaluacion.Enviada)  throw new EvaluacionYaEnviadaException();        // HU-18 FA-5, CA-18.5
    if (!PuedeVerExpediente)                 throw new DeclaracionDeConflictoPendienteException(); // CA-17.1
    if (!PuedeRecibirEnvio(periodo, reloj))  throw new PeriodoDeRevisionCerradoException();   // HU-18 FA-4

    var lista = notas.ToList();
    rubrica.VerificarCompletitud(lista);     // todos los criterios, en rango, con comentario → NotasIncompletasException
    _notas.Clear(); _notas.AddRange(lista);
    Puntaje = rubrica.CalcularPuntaje(lista);
    Estado  = EstadoEvaluacion.Enviada;
    Registrar(new EvaluacionEnviada(Id, PostulacionId, EvaluadorId, Puntaje, reloj.Ahora));
}

// Una evaluación adicional (HU-22, RD-91) admite declarar, guardar y enviar con periodo Cerrado hasta su propia fecha límite;
// tras Enviada no admite nuevas declaraciones. Vigencia comparada por reloj (FechaLimiteAdicional.Valor > ahora).
private bool PuedeRecibirEnvio(PeriodoDeRevision periodo, IReloj reloj) =>
    EsAdicional ? FechaLimiteAdicional!.NoVencida(reloj) : periodo.EstaAbierto;
```

Transiciones permitidas:

```
Asignada ──GuardarBorrador──► EnBorrador ──Enviar──► Enviada
   │                              │                     │
   └──── DeclararConflicto / AnularPorDesactivacion ────┴─► Anulada   (Enviada→Anulada solo por conflicto y con periodo abierto)
```

- **Fábrica:** `Evaluacion.Asignar(cicloId, programaId, postulacionId, postulanteId, evaluadorId, fechaLimite, ahora)` (HU-16: nace Asignada → `EvaluadorAsignado` con la fecha límite) y `Evaluacion.AsignarAdicional(cicloId, programaId, postulacionId, postulanteId, evaluadorId, fechaLimite, ahora)` (HU-22 → `EvaluacionAdicionalSolicitada` con `ProgramaId` y `CicloId`, sin abrir ni alterar el periodo de revisión).
- La regla de qué evaluadores pueden asignarse (activos, sin conflicto en el ciclo, sin una evaluación previa de la postulación, mínimo o excepción) vive en `ServicioDeAsignacion` (12), no en este agregado.
- Por D-A2-02, los `…Exception` de este archivo se implementan como `Error` dentro de un `Result`, y los métodos reciben `ahora`, no `IReloj` (17).

## Máquina de estados de Evaluacion

```mermaid
stateDiagram-v2
    [*] --> Asignada : Evaluacion.Asignar o AsignarAdicional
    Asignada --> Asignada : DeclararSinConflicto
    Asignada --> EnBorrador : GuardarBorrador
    Asignada --> Enviada : Enviar con notas completas
    Asignada --> Anulada : DeclararConflicto o AnularPorDesactivacionDelMiembro
    EnBorrador --> EnBorrador : GuardarBorrador reemplaza notas
    EnBorrador --> Enviada : Enviar con notas completas y en rango
    EnBorrador --> Anulada : DeclararConflicto o AnularPorDesactivacionDelMiembro
    Enviada --> Anulada : DeclararConflicto con revisión abierta o adicional vigente
    Anulada --> [*]
    note right of Enviada
      Inmodificable: GuardarBorrador y Enviar devuelven YaEnviada.
      La discrepancia no es estado de Evaluacion: la detecta Ranking al consolidar
      con DiscrepanciaDetectada y se resuelve en Ranking por decisión o evaluación adicional.
    end note
    note right of Anulada
      MotivoDeAnulacion: Conflicto o MiembroDesactivado.
      No cuenta para el mínimo ni para el consolidado.
      Una evaluación adicional vencida conserva su estado y registra
      EvaluacionAdicionalVencida una sola vez.
    end note
```
