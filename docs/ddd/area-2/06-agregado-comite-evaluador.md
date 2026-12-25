# 06 · Agregado ComiteEvaluador (soporte)

**HU:** HU-14 · **RF:** RF-06

```csharp
public class ComiteEvaluador : RaizDeAgregado
{
    private readonly List<MiembroDelComite> _miembros = new();
    public ProgramaId ProgramaId { get; }
    public UsuarioId? JefaturaId { get; private set; }
    public IReadOnlyList<MiembroDelComite> Miembros => _miembros;

    public bool CumpleMinimoDeMiembros => _miembros.Count(m => m.EstaActivo) >= 2; // advertencia, no bloqueo (HU-14 FA-1)

    public static ComiteEvaluador Conformar(ProgramaId programaId);                       // fábrica: nace sin miembros
    public Result AgregarMiembro(MiembroCandidato candidato, DateTimeOffset ahora);      // → MiembroAgregadoAlComite
    public Result DesactivarMiembro(UsuarioId usuarioId, DateTimeOffset ahora);          // → MiembroDesactivadoDelComite
    public Result DesignarJefatura(UsuarioId usuarioId, DateTimeOffset ahora);           // → JefaturaDelComiteDesignada
    public bool EsMiembroActivo(UsuarioId usuarioId);
    public bool EsJefatura(UsuarioId usuarioId);
}
```

- `AgregarMiembro` no duplica a un miembro ya activo (no registra evento) y reactiva a uno inactivo conservando su historial (RD-37).
- `DesignarJefatura` devuelve `Result` fallido con `ComiteErrors.MiembroNoActivo` si el usuario no es miembro activo (D-A2-02); si es válido, reemplaza la jefatura anterior (CA-14.3).
- `DesactivarMiembro` deja el comité sin jefatura si el miembro desactivado era la jefatura (RD-38).
- Desactivar a un miembro **no** toca sus evaluaciones aquí: se publica `MiembroDesactivadoDelComite` y un manejador anula sus evaluaciones Asignadas o En borrador **del programa de ese comité** (consistencia eventual, regla 4; RD-39). Las Enviadas se conservan (CA-14.4).
- `TipoDeMiembro`: `Interno`, `Externo`.

## Diagrama del agregado

```mermaid
classDiagram
  class ComiteEvaluador {
    <<aggregateRoot>>
    +ProgramaId ProgramaId
    +UsuarioId? JefaturaId
    +IReadOnlyList~MiembroDelComite~ Miembros
    +Conformar(ProgramaId programaId) ComiteEvaluador
    +AgregarMiembro(MiembroCandidato candidato, DateTimeOffset ahora) Result
    +DesactivarMiembro(UsuarioId usuarioId, DateTimeOffset ahora) Result
    +DesignarJefatura(UsuarioId usuarioId, DateTimeOffset ahora) Result
    +EsMiembroActivo(UsuarioId usuarioId) bool
    +EsJefatura(UsuarioId usuarioId) bool
  }
  class MiembroDelComite {
    +UsuarioId UsuarioId
    +string Nombre
    +TipoDeMiembro Tipo
    +bool EstaActivo
    +DateTimeOffset IncorporadoEn
    +DateTimeOffset? DesactivadoEn
  }
  class MiembroCandidato {
    <<record>>
    +UsuarioId UsuarioId
    +string Nombre
    +TipoDeMiembro Tipo
  }
  class TipoDeMiembro {
    <<enumeration>>
    Interno
    Externo
  }
  class MiembroAgregadoAlComite {
    <<domainEvent>>
    +bool EsReincorporacion
  }
  class MiembroDesactivadoDelComite {
    <<domainEvent>>
    +bool EraJefatura
  }
  class JefaturaDelComiteDesignada {
    <<domainEvent>>
    +UsuarioId? JefaturaAnteriorId
  }
  ComiteEvaluador "1" *-- "0..*" MiembroDelComite : contiene
  ComiteEvaluador ..> MiembroCandidato : incorpora
  MiembroDelComite ..> TipoDeMiembro : clasifica
  ComiteEvaluador ..> MiembroAgregadoAlComite : registra
  ComiteEvaluador ..> MiembroDesactivadoDelComite : registra
  ComiteEvaluador ..> JefaturaDelComiteDesignada : registra
```

## Activación y desactivación de un miembro

```mermaid
stateDiagram-v2
    [*] --> SinIncorporar
    state "Sin incorporar" as SinIncorporar
    state "Activo en el comité" as Activo
    state "Inactivo con historial" as Inactivo
    SinIncorporar --> Activo : AgregarMiembro nuevo
    Activo --> Activo : AgregarMiembro repetido sin cambios
    Activo --> Inactivo : DesactivarMiembro
    Inactivo --> Activo : AgregarMiembro reincorpora y conserva historial
    note right of Activo
      JefaturaId solo puede apuntar a un miembro activo.
      Una nueva jefatura reemplaza la anterior.
      Al desactivar a la jefatura el comité queda sin jefatura.
    end note
    note right of Inactivo
      Conserva IncorporadoEn y registra DesactivadoEn.
      MiembroDesactivadoDelComite dispara la anulación eventual
      de evaluaciones Asignadas o EnBorrador del programa.
    end note
```
