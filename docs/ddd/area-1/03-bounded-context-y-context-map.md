# 03 – Bounded Context y Context Map

## Contexto: Postulación y Documentación
Gestiona perfiles, ciclos de postulación, postulaciones y documentos hasta su entrada a evaluación. El Área 2 consume las postulaciones En evaluación.

```mermaid
flowchart LR
  ID[Cuentas y Accesos - Área 7] -->|Usuario, rol, 2FA| POS
  PER[Periodos académicos - Área 7] -->|Periodo actual| POS
  PRG[Programas y Convenios - Área 3] -->|Programa vigente, cupo disponible, cobertura, acumulación, universidades y carreras| POS
  BEC[Becas e historial - Área 3] -->|Becas vigentes| POS
  CDI[Conflictos de interés] -->|Conflicto declarado| POS
  POS[Postulación y Documentación - Área 1]
  POS -->|PostulacionEnEvaluacion| EVA[Evaluación - Área 2]
  EVA -->|RankingEmitido| POS
  POS -->|Eventos| NOT[Notificaciones - Área 6]
  POS -->|Eventos| BIT[Bitácora - Área 6]
  POS -->|ACL| FB[(Firebase Storage)]
```

| Contexto | Relación | Patrón | Notas |
|---|---|---|---|
| Programas y Convenios (Área 3) | Upstream | Customer/Supplier | El ciclo hereda universidades, carreras y cobertura del programa aprobado. |
| Becas (Área 3) | Upstream | Open Host Service + ACL | Consulta de becas vigentes por identificación. |
| Cuentas (Área 7) | Upstream | Conformist | Cuenta verificada, rol Coordinador responsable. |
| Conflictos de interés | Upstream | Conformist | Impide que el coordinador verifique o anule. |
| Evaluación (Área 2) | Downstream y upstream puntual | Published Language | Recibe En evaluación; avisa `RankingEmitido` para cerrar anulaciones. |
| Notificaciones y bitácora (Área 6) | Downstream | Published Language | Reciben todos los eventos. |
| Firebase | Externo | Anti-Corruption Layer | Puerto `AlmacenArchivos`. |

Los demás contextos referencian por ID (`PostulacionId`, `PostulanteId`, `CicloId`). Este contexto no modifica programas, becas ni presupuestos.

### Consulta de expedientes desde Evaluación

- `GET /ciclos/{cicloId}/postulaciones?estado=EnEvaluacion` devuelve las postulaciones En evaluación del ciclo.
- `GET /postulaciones/{id}/expediente` devuelve la copia del perfil tomada al enviar y los enlaces firmados de cinco minutos de los documentos vigentes. Responde 404 si la postulación está en otro estado.
- Ambas rutas requieren un token interno de la cuenta de servicio de Evaluación. Su identificador de cliente debe coincidir con `POSTULACIONES_EVALUACION_CLIENT_ID`. Evaluación usa `EVALUACION_POSTULACIONES_CLIENT_ID` y `EVALUACION_POSTULACIONES_CLIENT_SECRET` para obtener el token.

### Resultados de postulación de Evaluación y Programas

Ambos servicios entregan los resultados desde sus outboxes a `POST /integracion/eventos/resultados-postulacion` en Postulaciones. Evaluación entrega `PostulacionRechazada`. Programas entrega `OfertaEmitida` y `PostulacionRechazadaPorDobleBeneficio`. Cada resultado se contrasta con el expediente, se deduplica por identificador de evento y solo modifica expedientes En evaluación. La consulta del postulante usa el historial de estados y el identificador de oferta.
