# 03 · Bounded contexts y context map

> "Bounded Context no es microservicio. Primero se dibujan los contextos. Después se decide si cada uno vive en el mismo proceso o no." (Clase 08)

Las Áreas 6 y 7 se dividen en **cinco bounded contexts**. Los contextos de las Áreas 1–5 se nombran para mostrar cómo nos relacionamos, pero su modelo no es parte de este paquete.

## 1. Los cinco contextos de las Áreas 6 y 7

| # | Bounded context | Responsabilidad (una frase) | RF | HU | Subdominio |
|---|---|---|---|---|---|
| BC-6.1 | **Comunicaciones** | Avisar a cada persona lo que ocurrió y lo que debe hacer, recordarle sus plazos y atender sus consultas | RF-29, 30, 31, 32 | HU-62 a HU-66 | Genérico (envío) + Soporte (catálogo, plazos, consultas) |
| BC-6.2 | **Reportería e Indicadores** | Mostrar el uso de los fondos y la gestión sin exponer datos sensibles y sin frenar la operación | RF-33, 34, 40 | HU-67, 68, 69, 80 | Soporte estratégico |
| BC-6.3 | **Auditoría y Cumplimiento** | Guardar para siempre quién decidió qué, cuándo y por qué, y entregarlo a quien audita | RF-35, 36 | HU-70, 71, 72 | Soporte |
| BC-7.1 | **Identidad y Acceso** | Saber quién es cada persona y entregarle solo lo que su permiso, su alcance y sus conflictos le permiten | RF-37, 39 + restricción 2FA | HU-73 a HU-77, HU-79 | Genérico (autenticación) + Soporte (autorización) |
| BC-7.2 | **Calendario Académico** | Definir la secuencia de periodos y cuál es el actual | RF-38 | HU-78 | Soporte |

Nota: RF-40 (panel de indicadores) es del Área 7 en el PRD, pero su modelo es un modelo de lectura igual al del consolidado institucional (RF-34). Por eso vive en **Reportería e Indicadores**. El dueño sigue siendo el Área 7.

### Contextos vecinos (Áreas 1–5)

| Contexto vecino | Área | Lo que nos da | Lo que le damos |
|---|---|---|---|
| Postulación | 1 | Eventos de postulación y documentos; plazos de subsanación y cierre | Autorización, periodos, notificaciones, bitácora |
| Evaluación | 2 | Eventos de asignación, evaluación, ranking; conflicto del evaluador (HU-17) | Avisos al comité (HU-64), registro único de conflictos, autorización |
| Programas y Otorgamiento | 3 | Programas, donantes, aportes, responsable del programa, ofertas | Autorización, periodos, bitácora, correo del donante |
| Desembolsos | 4 | Eventos de desembolsos, suspensión, revocación | Autorización, bitácora, notificaciones |
| Seguimiento Académico | 5 | Reportes académicos, permanencia, renovación | Periodos, recordatorios, notificaciones |

## 2. Context map

```mermaid
flowchart LR
    subgraph EXT[Sistemas externos]
        KC[(Proveedor de identidad<br/>Keycloak)]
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

    CAL -- "U · OHS/PL (periodos)" --> POS & EVA & PRO & DES & SEG & REP
    IAM -- "U · OHS (autorizar operación)" --> POS & EVA & PRO & DES & SEG & COM & REP & AUD
    KC -- "U · ACL" --> IAM

    POS & EVA & PRO & DES & SEG -- "U · PL (catálogo de eventos)" --> COM
    POS & EVA & PRO & DES & SEG -- "U · PL (eventos) → proyecciones" --> REP
    IAM -- "U · PL (eventos de acceso)" --> COM

    POS & EVA & PRO & DES & SEG & COM & REP & IAM & CAL -- "Shared Kernel (contrato de bitácora)" --- AUD

    PRO -- "U · Cliente/Proveedor (donantes, aportes, responsables)" --> REP
    PRO -- "U · Cliente/Proveedor (responsable del programa)" --> COM
    EVA -- "Partnership (conflictos de interés)" --- IAM

    COM -- "D · ACL" --> MAIL
    COM & REP & AUD -- "D · ACL" --> FB
```

U = upstream (influye) · D = downstream (se adapta) · OHS = servicio abierto · PL = lenguaje publicado · ACL = capa anticorrupción.

## 3. Relaciones una por una

| # | Upstream | Downstream | Patrón | Contrato | Por qué este patrón |
|---|---|---|---|---|---|
| R1 | Calendario Académico | Todos | **Servicio abierto + Lenguaje publicado** | Consulta `periodo actual`, `periodo por código`; evento `PeriodoActualCambiado`; el código `AAAA-N` es el identificador publicado | Muchos consumidores, contrato estable y pequeño |
| R2 | Identidad y Acceso | Todos | **Servicio abierto** | `Autorizar(sesión, permiso, recurso)` → Permitido / Denegado + campos visibles; token con identidad y clase | Una sola política de acceso; ningún contexto reimplementa reglas de alcance o conflicto |
| R3 | Keycloak | Identidad y Acceso | **Capa anticorrupción** | Puerto `ProveedorDeIdentidad`; el traductor convierte usuarios, grupos y eventos de Keycloak en `Usuario`, `CuentaBloqueada`, `SesionIniciadaConDosPasos` | Genérico comprado; su modelo (realms, clients, required actions) no debe entrar al nuestro |
| R4 | Áreas 1–5 | Comunicaciones | **Lenguaje publicado** + **ACL** del lado de Comunicaciones | Eventos de integración del catálogo (ver `09`). Un traductor convierte cada evento en una o más `Notificacion` y abre o cumple `Plazo` | Las áreas publican hechos sin saber quién avisa; Comunicaciones se protege de cambios de forma |
| R5 | Áreas 1–5 | Reportería | **Lenguaje publicado** (eventos → proyecciones) | Mismos eventos, consumidos por proyecciones CQRS | Las consultas pesadas no tocan los datos transaccionales (RN-23) |
| R6 | Todos | Auditoría | **Núcleo compartido (Shared Kernel)** | Contrato `RegistroDeBitacora` + puerto `IBitacora.Registrar(...)`, ejecutado **en la misma transacción** que la decisión | La regla "no se confirma una decisión sin su registro" (HU-70 FA-1) exige atomicidad; un evento asíncrono no la garantiza. El núcleo es pequeño y se cambia solo por acuerdo |
| R7 | Programas y Otorgamiento | Reportería, Comunicaciones | **Cliente / Proveedor** | Consultas: responsable(s) de un programa, donantes y aportes por periodo, correo del contacto del donante | Necesitamos datos que solo el Área 3 conoce; el Área 3 los provee |
| R8 | Evaluación ↔ Identidad y Acceso | — | **Sociedad (Partnership)** | Un único registro de conflictos de interés (agregado `ConflictoDeInteres` en Identidad y Acceso). La HU-17 lo usa para el evaluador; la HU-79 para Coordinador/Dirección. Evaluación reacciona a `ConflictoDeInteresDeclarado` anulando la evaluación | La regla es la misma (conflicto entre personas, permanente) y la autorización necesita verlo |
| R9 | Proveedor de correo | Comunicaciones | **ACL** | Puerto `CanalDeCorreo` | Se puede cambiar de proveedor sin tocar el dominio |
| R10 | Firebase Storage | Comunicaciones, Reportería, Auditoría | **ACL** | Puerto `AlmacenDeArchivos` (guardar, obtener, enlace temporal) | Restricción del cliente: misma cuenta Firebase; el dominio solo conoce `ReferenciaDeArchivo` |

## 4. Cómo se identifican las mismas cosas entre contextos

"No existe *el* modelo del cliente. Existe un Cliente en cada contexto, y se conectan por el identificador" (Clase 08). Lo mismo aquí:

| Concepto | Quién es dueño | Cómo lo ven los demás |
|---|---|---|
| Persona (postulante/becario) | Postulación (Área 1) | `PersonaId` en Comunicaciones (Destinatario), Reportería (perfil), Identidad (`Usuario.PersonaId`), Conflictos (postulante) |
| Usuario | Identidad y Acceso | `UsuarioId` + rol en Auditoría (Actor), Comunicaciones (autor del mensaje, destinatario interno) |
| Programa | Programas (Área 3) | `ProgramaId` en Alcance, Consulta, PoliticaDeComunicacion, proyecciones, registros de bitácora |
| Beca / Postulación | Áreas 1 y 3 | `ExpedienteAsociado` (tipo + id) en Consulta; `EntidadAfectada` en la bitácora |
| Periodo académico | Calendario | `CodigoDePeriodo` (`2026-1`) en todos |
| Donante | Programas (Área 3) | `DonanteId` en ReporteDeImpacto |

## 5. Decisión de despliegue (resumen)

Los cinco contextos se implementan como **módulos de un monolito modular** (un proceso, una base de datos con un esquema por contexto), cada uno con arquitectura hexagonal. Se comunican por eventos en proceso con *outbox* y por puertos de consulta. Detalle y alternativas en `12-arquitectura-hexagonal.md` y en el `design.md` del change de OpenSpec.
