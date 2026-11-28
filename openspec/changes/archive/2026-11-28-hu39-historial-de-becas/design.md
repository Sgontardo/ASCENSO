# Design: HU-39 Consultar el historial de becas

Modelo: `docs/ddd/area-3/13` (`PoliticaDeVisibilidadDelHistorial`) y `15` (modelo de lectura `historial_de_becas`).

## Decisiones

### 1. Modelo de lectura propio, alimentado por eventos
- Tablas `historial_postulaciones` (una fila por postulación), `historial_becas` (una por beca), `historial_desembolsos` (una por desembolso, para el total desembolsado con devoluciones) y `historial_reportes` (cumplimiento académico por periodo).
- Los eventos propios se proyectan en la misma transacción (proyector de aplicación). Los de otras áreas llegan por `POST /internos/eventos` y se proyectan con su manejador; la idempotencia la da `eventos_procesados`.
- La identificación de la persona se toma de la bandeja de seleccionadas (eventos propios) o del contenido del evento del Área 1 (`identificacion`). **Coordinación:** el Área 1 debe incluir `postulacionId`, `postulanteId`, `identificacion`, `programaId`, `cicloId` y `periodoAcademicoId` en `PostulacionRecibida`; los demás eventos de postulación, `postulacionId` y `motivo`.

### 2. Estados con el nombre del PRD
- Postulación: Recibida, En verificación, En evaluación, No elegible, Retirada, Otorgada, Rechazada (motivo en No elegible, Rechazada y Retirada).
- Beca: Otorgada, Activa, Suspendida, Renovada, Concluida, Revocada. Vigente = Otorgada, Activa, Suspendida o Renovada (RD-05).

### 3. `PoliticaDeVisibilidadDelHistorial` (dominio)
- Dirección y Administrador financiero: detalle completo. Coordinador: completo en sus programas; en otros, **limitado** (programa, periodo, estado y cobertura; sin montos, total desembolsado, cumplimiento ni motivos). Cualquier otro rol: denegado.
- Los programas del Coordinador se toman del modelo de lectura del presupuesto (HU-32), que lleva el coordinador de cada programa.

### 4. Consulta
- `HistorialDeBecasQuery(identificacion?, programaId?, periodoAcademicoId?)`: al menos un criterio (validador); se combinan con Y. Resultado: elementos en orden cronológico (postulaciones por fecha de recepción, becas por fecha de otorgamiento) y, si hay identificación, el resumen de beca vigente (tiene o no, y si alguna es de cobertura completa).
- No hay datos socioeconómicos en el modelo (FA-3).

### 5. Receptor de eventos con varios manejadores por tipo
- `ReceptorDeEventos` agrupa los manejadores por tipo y ejecuta todos en la misma transacción (antes: uno por tipo). Así `BecaRevocada` actualiza la réplica de estados de la HU-37 y el historial.

### 6. Becas vigentes para el no doble beneficio
- `BecasVigentesReader` suma a las ofertas Emitidas y Aceptadas las becas vigentes del historial (por postulante), con su cobertura.

### 7. API
| Ruta | Respuestas |
|---|---|
| `GET /api/programas/historial?identificacion=&programaId=&periodoAcademicoId=` | 200 (puede venir vacío) · 400 sin criterio · 403 otro rol o sin 2FA |
