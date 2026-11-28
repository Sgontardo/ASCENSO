# Proposal: HU-38 Revisar el compromiso firmado

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-17 · **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa · **Secundarios:** Becario/a y Administrador financiero (notificados por el Área 6)
- **Reglas:** RN-17, RN-02, RN-26, RN-03
- **Depende de:** HU-37 (compromiso En revisión), HU-79 del Área 7 (conflictos declarados)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

El compromiso cargado necesita la decisión del Coordinador: aprobado, activa la beca y habilita los desembolsos; rechazado con motivo, el becario debe volver a cargarlo y los desembolsos siguen bloqueados.

## What Changes

- **Bandeja "Compromisos por revisar"** (pasos 1–2): compromisos En revisión de los programas del Coordinador, con el becario, el programa, el archivo y la fecha de carga; sin los becarios con los que declaró conflicto.
- **Aprobar** (pasos 3–5, CA-38.1, CA-38.2): Coordinador responsable con 2FA y sin conflicto declarado con el becario (RN-02), compromiso En revisión y beca Otorgada. El compromiso pasa a **Aprobado**, se registra la revisión en su última versión y se publica `CompromisoAprobado`: el **Área 5** activa la beca (Otorgada → Activa, `BecaActivada`; D-A3-03) y la consulta `habilita-desembolsos` responde que sí.
- **Rechazar** (FA-1, FA-2, CA-38.3, CA-38.4): exige motivo; el compromiso pasa a **Rechazado**, la beca sigue Otorgada, los desembolsos siguen bloqueados y se publica `CompromisoRechazado` con el motivo y la fecha límite para volver a cargarlo.
- **Sin atajos** (CA-38.5): un compromiso Pendiente (o ya decidido) no se aprueba ni se rechaza (`Compromiso.NoEstaEnRevision`).
- **Beca ya no Otorgada** (FA-3): no se aprueba y se informa su estado.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: revisión del compromiso del becario.

## Impact

- Dominio: `CompromisoDelBecario.Aprobar` y `Rechazar`, revisión de la versión, eventos `CompromisoAprobado` y `CompromisoRechazado`.
- Aplicación: `AprobarCompromisoCommand`, `RechazarCompromisoCommand`, `CompromisosPorRevisarQuery`; puerto `IConflictosDeInteres`.
- Infraestructura: réplica `conflictos_de_interes` alimentada por `ConflictoDeInteresDeclarado` (Área 7), migración `Hu38RevisionDelCompromiso`, traducción de integración.
- API: `GET /api/programas/compromisos/por-revisar`, `POST /api/programas/compromisos/{id}/aprobacion`, `POST /api/programas/compromisos/{id}/rechazo`.
