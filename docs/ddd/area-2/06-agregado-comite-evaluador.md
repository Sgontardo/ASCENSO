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
