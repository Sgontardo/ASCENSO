# Design: HU-38 Revisar el compromiso firmado

Modelo: `docs/ddd/area-3/10-agregado-compromiso-del-becario.md` (INV-COM-02, 03, 05, 06) y D-A3-03.

## Decisiones

### 1. `Aprobar(coordinadorId, ahora)` y `Rechazar(coordinadorId, motivo, ahora)`
- Solo En revisión (`Compromiso.NoEstaEnRevision`, INV-COM-02, CA-38.5). Aprobado es definitivo (INV-COM-06).
- Rechazar exige motivo no vacío de hasta 1.000 caracteres (`Compromiso.MotivoObligatorio`, `Compromiso.MotivoDemasiadoLargo`; INV-COM-03, CA-38.4).
- La decisión queda en la última versión (`Resultado`, motivo, quién y cuándo); `Version` sube.
- Eventos: `CompromisoAprobado` (el Área 5 activa la beca; el Área 6 avisa al becario y al Administrador financiero) y `CompromisoRechazado` (con el motivo y la fecha límite de entrega para la nueva carga).

### 2. La beca la activa el Área 5 (D-A3-03)
- "En la misma operación" (paso 5) se cumple con el outbox: `CompromisoAprobado` sale en la misma transacción que la aprobación y el Área 5 ejecuta `Beca.Activar`. `HabilitaDesembolsos` del compromiso pasa a verdadero en esa misma transacción (CA-38.2).
- FA-3: antes de aprobar se consulta `IConsultaEstadoBeca` (réplica de la HU-37); si la beca no está Otorgada, no se aprueba (`Compromiso.BecaNoOtorgada`).

### 3. Alcance y conflicto (RN-02)
- Coordinador responsable del programa del compromiso (`Programa.AccesoDenegado` si no), con 2FA.
- `IConflictosDeInteres.TieneConflictoAsync(usuarioId, postulanteId)` sobre la réplica `conflictos_de_interes`, alimentada por `ConflictoDeInteresDeclarado` (Área 7, HU-79: declarante y persona). Con conflicto: `Compromiso.ConflictoDeInteres` (403) y el compromiso no aparece en su bandeja.

### 4. Bandeja
- Compromisos En revisión de los programas del Coordinador (los toma del modelo de lectura del presupuesto, que tiene el coordinador de cada programa), ordenados por fecha de carga, sin los becarios con conflicto.

### 5. API
| Ruta | Respuestas |
|---|---|
| `GET /api/programas/compromisos/por-revisar` | 200 |
| `POST /api/programas/compromisos/{id}/aprobacion` | 204 · 403 ajeno o conflicto · 404 · 409 no está en revisión · 422 beca no Otorgada |
| `POST /api/programas/compromisos/{id}/rechazo` (`motivo`) | 204 · 400 sin motivo · 403 · 404 · 409 |
