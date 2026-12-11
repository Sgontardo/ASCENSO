# 03 · Bounded contexts y context map

> "Bounded Context no es microservicio. Primero se dibujan los contextos. Después se decide si cada uno vive en el mismo proceso o no." (Clase 08)

El Área 6 se divide en **tres bounded contexts**. Los contextos de las Áreas 1–5 y 7 se nombran para mostrar cómo nos relacionamos, pero su modelo no es parte de esta carpeta.

## 1. Los tres contextos del Área 6

| # | Bounded context | Responsabilidad (una frase) | RF | HU | Subdominio |
|---|---|---|---|---|---|
| BC-6.1 | **Comunicaciones** | Avisar a cada persona lo que ocurrió y lo que debe hacer, recordarle sus plazos y atender sus consultas | RF-29, 30, 31, 32 | HU-62 a HU-66 | Genérico (envío) + Soporte (catálogo, plazos, consultas) |
| BC-6.2 | **Reportería e Indicadores** | Mostrar el uso de los fondos y la gestión sin exponer datos sensibles y sin frenar la operación | RF-33, 34 (+ RF-40 del Área 7) | HU-67, 68, 69 (+ HU-80) | Soporte estratégico |
| BC-6.3 | **Auditoría y Cumplimiento** | Guardar para siempre quién decidió qué, cuándo y por qué, y entregarlo a quien audita | RF-35, 36 | HU-70, 71, 72 | Soporte |

Nota: RF-40 (panel de indicadores, HU-80) es del **Área 7** y se documenta en [`area-7/11-modelo-de-lectura-panel-de-indicadores.md`](../area-7/11-modelo-de-lectura-panel-de-indicadores.md). Su modelo de lectura es igual al del consolidado institucional (RF-34), por eso se implementa con las proyecciones de **Reportería e Indicadores** (decisión D-A6-01 en [20](20-decisiones-y-supuestos.md)).

### Contextos vecinos

| Contexto vecino | Área | Lo que nos da | Lo que le damos |
|---|---|---|---|
| Postulación | 1 | Eventos de postulación y documentos; plazos de subsanación y cierre | Notificaciones, recordatorios, bitácora |
| Evaluación | 2 | Eventos de asignación, evaluación, ranking | Avisos y recordatorios al comité (HU-64), bitácora |
| Programas y Otorgamiento | 3 | Programas, donantes, aportes, responsable del programa, ofertas | Bitácora, reporte de impacto al donante |
| Desembolsos | 4 | Eventos de desembolsos, suspensión, revocación | Bitácora, notificaciones, exportación para auditoría |
| Seguimiento Académico | 5 | Reportes académicos, permanencia, renovación | Recordatorios, notificaciones |
| Identidad y Acceso | 7 | Autorización de cada operación, eventos de acceso, responsable alterno | Notificaciones (avisos de cuenta), bitácora |
| Calendario Académico | 7 | Periodos y el evento `PeriodoActualCambiado` | Bitácora |

## 2. Context map

```mermaid
flowchart LR
    subgraph EXT[Sistemas externos]
        MAIL[(Proveedor de correo)]
        FB[(Firebase Storage<br/>restricción del cliente)]
    end

    subgraph A15[Áreas 1 a 5 - Core]
        POS[Postulación]
        EVA[Evaluación]
        PRO[Programas y Otorgamiento]
        DES[Desembolsos]
        SEG[Seguimiento Académico]
    end

    subgraph A6[Área 6]
        COM[Comunicaciones]
        REP[Reportería e Indicadores]
        AUD[Auditoría y Cumplimiento]
    end

    subgraph A7[Área 7]
        IAM[Identidad y Acceso]
        CAL[Calendario Académico]
    end

    IAM -- "U · OHS (autorizar operación)" --> COM & REP & AUD
    CAL -- "U · OHS/PL (periodos)" --> REP

    POS & EVA & PRO & DES & SEG -- "U · PL (catálogo de eventos)" --> COM
    POS & EVA & PRO & DES & SEG -- "U · PL (eventos) → proyecciones" --> REP
    IAM -- "U · PL (eventos de acceso)" --> COM

    POS & EVA & PRO & DES & SEG & COM & REP & IAM & CAL -- "Shared Kernel (contrato de bitácora)" --- AUD

    PRO -- "U · Cliente/Proveedor (donantes, aportes, responsables)" --> REP
    PRO -- "U · Cliente/Proveedor (responsable del programa)" --> COM

    COM -- "D · ACL" --> MAIL
    COM & REP & AUD -- "D · ACL" --> FB
```

U = upstream (influye) · D = downstream (se adapta) · OHS = servicio abierto · PL = lenguaje publicado · ACL = capa anticorrupción.

## 3. Relaciones una por una

| # | Upstream | Downstream | Patrón | Contrato | Por qué este patrón |
|---|---|---|---|---|---|
| R1 | Identidad y Acceso (Área 7) | Comunicaciones, Reportería, Auditoría | **Servicio abierto** | `Autorizar(sesión, permiso, recurso)` → Permitido / Denegado + campos visibles | Una sola política de acceso; ningún contexto reimplementa reglas de alcance o conflicto |
| R2 | Calendario Académico (Área 7) | Reportería | **Servicio abierto + Lenguaje publicado** | Periodo actual, periodo por código; evento `PeriodoActualCambiado` (dispara los reportes programados) | Contrato estable y pequeño |
| R3 | Áreas 1–5 | Comunicaciones | **Lenguaje publicado** + **ACL** del lado de Comunicaciones | Eventos de integración del catálogo (ver [15](15-eventos-de-dominio.md)). Un traductor convierte cada evento en una o más `Notificacion` y abre o cumple `Plazo` | Las áreas publican hechos sin saber quién avisa; Comunicaciones se protege de cambios de forma |
| R4 | Áreas 1–5 | Reportería | **Lenguaje publicado** (eventos → proyecciones) | Mismos eventos, consumidos por proyecciones CQRS | Las consultas pesadas no tocan los datos transaccionales (RN-23) |
| R5 | Todos | Auditoría | **Lenguaje publicado (Published Language)** | Cada servicio escribe su bitácora local **en la misma transacción** que la decisión y la publica con el contrato `RegistroDeBitacora`; Auditoría la consolida | La regla "no se confirma una decisión sin su registro" (HU-70 FA-1) se cumple con la bitácora local; con microservicios no hay un núcleo compartido en proceso (D-A6-02 actualizada) |
| R6 | Programas y Otorgamiento (Área 3) | Reportería, Comunicaciones | **Cliente / Proveedor** | Consultas: responsable(s) de un programa, donantes y aportes por periodo, correo del contacto del donante | Necesitamos datos que solo el Área 3 conoce; el Área 3 los provee |
| R7 | Proveedor de correo | Comunicaciones | **ACL** | Puerto `ICanalDeCorreo` | Se puede cambiar de proveedor sin tocar el dominio |
| R8 | Firebase Storage | Comunicaciones, Reportería, Auditoría | **ACL** | Puerto `IAlmacenDeArchivos` (guardar, obtener, enlace temporal) | Restricción del cliente: misma cuenta Firebase; el dominio solo conoce `ReferenciaDeArchivo` |

## 4. Cómo se identifican las mismas cosas entre contextos

"No existe *el* modelo del cliente. Existe un Cliente en cada contexto, y se conectan por el identificador" (Clase 08). Lo mismo aquí:

| Concepto | Quién es dueño | Cómo lo ve el Área 6 |
|---|---|---|
| Persona (postulante/becario) | Postulación (Área 1) | `PersonaId` en Comunicaciones (`Destinatario`), Reportería (perfil), Auditoría (`PersonaAfectadaId`) |
| Usuario | Identidad y Acceso (Área 7) | `UsuarioId` + rol en Auditoría (`Actor`), Comunicaciones (autor del mensaje, destinatario interno) |
| Programa | Programas (Área 3) | `ProgramaId` en Consulta, PoliticaDeComunicacion, proyecciones, registros de bitácora |
| Beca / Postulación | Áreas 1 y 3 | `ReferenciaDeExpediente` (tipo + id) en Consulta y Plazo; `EntidadAfectada` en la bitácora |
| Periodo académico | Calendario (Área 7) | `CodigoDePeriodo` (`2026-1`) |
| Donante | Programas (Área 3) | `DonanteId` en ReporteDeImpacto |

## 5. Decisión de despliegue (resumen)

El 2026-12-06 el equipo decidió desplegar los contextos de las Áreas 6 y 7 en **tres microservicios**, cada uno hexagonal y con su propia base. Los contextos y sus relaciones de este documento no cambian; solo cambia que se comunican por eventos de integración (outbox) y APIs internas en lugar de eventos en proceso.

| Microservicio | Bounded contexts | HU | Puerto local | Base |
|---|---|---|---|---|
| Comunicaciones (`src/Comunicaciones`) | Comunicaciones | HU-62 a HU-66 | 5006 | `ascenso_comunicaciones` |
| Reportería y Cumplimiento (`src/Reporteria`) | Reportería e Indicadores, Auditoría y Cumplimiento, panel de indicadores (Área 7) | HU-67 a HU-72, HU-80 | 5008 | `ascenso_reporteria` |
| Administración (`src/Administracion`) | Identidad y Acceso, Calendario Académico (Área 7) | HU-73 a HU-79 | 5007 | `ascenso_identidad` |

Detalle en [19](19-arquitectura-hexagonal-y-antipatrones.md).
