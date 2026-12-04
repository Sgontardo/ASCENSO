# Proposal: HU-39 Consultar el historial de becas

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-18 · **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa · **Secundarios:** Dirección y Administrador financiero
- **Reglas:** RN-01, RN-12; confidencialidad (RNF)
- **Depende de:** HU-34/HU-35 (ofertas y becas), eventos de postulación (Área 1), de beca y seguimiento (Área 5) y de desembolsos (Área 4)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

Verificar trayectorias y el no doble beneficio exige ver, en un solo lugar, todas las postulaciones y becas de una persona, de un programa o de un periodo, con su estado y sus montos, sin exponer datos de programas ajenos ni datos socioeconómicos.

## What Changes

- **Modelo de lectura `historial_de_becas`** (CQRS): postulaciones (programa, ciclo, periodo, estado con el nombre del PRD y motivo si fue No elegible, Rechazada o Retirada) y becas (programa, periodo, estado, cobertura, monto aprobado por periodo, total desembolsado, cumplimiento académico por periodo y motivo de conclusión, suspensión o revocación). Se alimenta de:
  - eventos propios: `OfertaEmitida` (postulación Otorgada), `PostulacionRechazadaPorDobleBeneficio`, `OfertaAceptada` (beca Otorgada);
  - Área 1: `PostulacionRecibida`, `PostulacionEnVerificacion`, `PostulacionEnEvaluacion`, `PostulacionNoElegible`, `PostulacionRetirada`;
  - Área 5: `BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada`, `BecaConcluida`, `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `ReporteAcademicoNoEntregado`;
  - Área 4: `DesembolsoPagado`, `DesembolsoDevuelto`.
- **Consulta** (pasos 1–4, CA-39.1, CA-39.2): por identificación, por programa, por periodo o combinados; en orden cronológico; vacía si no hay resultados (FA-1).
- **Beca vigente** (paso 4, CA-39.3): en la consulta por persona se indica si tiene hoy una beca vigente (Otorgada, Activa, Suspendida o Renovada) y de qué cobertura.
- **Alcance** (FA-2, CA-39.4): el Coordinador ve el detalle completo de sus programas; de otros, solo programa, periodo, estado y cobertura (sin montos, cumplimiento ni motivos). Dirección y Administrador financiero ven todo.
- **Confidencialidad** (FA-3): el historial no guarda ni muestra datos socioeconómicos.
- **Acceso denegado** (FA-4, CA-39.5): cualquier otro rol (p. ej. miembro del comité).
- **No doble beneficio**: las becas vigentes del historial se suman a la lectura de becas vigentes de la HU-34/HU-35.
- **Receptor de eventos**: un mismo tipo de evento puede tener varios manejadores (réplica de estados de beca y historial).

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: historial de postulaciones y becas.

## Impact

- Dominio: `PoliticaDeVisibilidadDelHistorial`, `EstadosDeBeca` (vigentes).
- Aplicación: `HistorialDeBecasQuery`, puerto `IHistorialDeBecas`, proyector de los eventos propios.
- Infraestructura: tablas del historial, manejadores de integración, receptor con varios manejadores por tipo, `BecasVigentesReader` con el historial, migración `Hu39HistorialDeBecas`.
- API: `GET /api/programas/historial`.
