# 03 · Bounded contexts y context map

> "Bounded Context no es microservicio. Primero se dibujan los contextos. Después se decide si cada uno vive en el mismo proceso o no." (Clase 08)

El Área 7 se divide en **dos bounded contexts** más un **modelo de lectura** (el panel de indicadores). Los contextos de las Áreas 1–6 se nombran para mostrar cómo nos relacionamos, pero su modelo no es parte de esta carpeta.

## 1. Los contextos del Área 7

| # | Bounded context | Responsabilidad (una frase) | RF | HU | Subdominio |
|---|---|---|---|---|---|
| BC-7.1 | **Identidad y Acceso** | Saber quién es cada persona y entregarle solo lo que su permiso, su alcance y sus conflictos le permiten | RF-37, 39 + restricción 2FA | HU-73 a HU-77, HU-79 | Genérico (autenticación) + Soporte (autorización) |
| BC-7.2 | **Calendario Académico** | Definir la secuencia de periodos y cuál es el actual | RF-38 | HU-78 | Soporte |
| — | **Panel de indicadores** (modelo de lectura) | Mostrar a la Dirección cuatro indicadores al instante sin frenar la operación | RF-40 | HU-80 | Soporte estratégico |

Nota: el panel (RF-40) es del Área 7 en el PRD, pero su modelo es un modelo de lectura igual al del consolidado institucional (RF-34, Área 6). Por eso se **implementa** con las proyecciones del contexto **Reportería e Indicadores** del Área 6; el dueño de su definición sigue siendo el Área 7 (decisión D-A7-02 en [19](19-decisiones-y-supuestos.md)).

### Contextos vecinos

| Contexto vecino | Área | Lo que nos da | Lo que le damos |
|---|---|---|---|
| Postulación | 1 | `PersonaId` del perfil; uso de periodos | Autorización, periodos |
| Evaluación | 2 | Declaraciones de conflicto del evaluador (HU-17) | Registro único de conflictos, autorización, `UsuarioDesactivado` |
| Programas y Otorgamiento | 3 | Programas, responsable del programa, `OfertaDeBecaAceptada` | Autorización, periodos |
| Desembolsos | 4 | — | Autorización, periodos |
| Seguimiento Académico | 5 | Uso de periodos | Periodos (sin interrumpir renovaciones en curso), autorización |
| Comunicaciones | 6 | Envío de avisos | Eventos de acceso, responsable alterno, autorización |
| Reportería e Indicadores | 6 | Almacén de proyecciones donde vive el panel | Periodos, autorización |
| Auditoría y Cumplimiento | 6 | Bitácora (núcleo compartido) | Actor y rol de cada registro |

## 2. Context map

```mermaid
flowchart LR
    subgraph EXT[Sistemas externos]
        KC[(Proveedor de identidad<br/>Keycloak)]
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

    IAM -- "U · PL (eventos de acceso)" --> COM
    IAM & CAL -- "Shared Kernel (contrato de bitácora)" --- AUD

    PRO -- "U · Cliente/Proveedor (programa y responsable)" --> IAM
    EVA -- "Partnership (conflictos de interés)" --- IAM
```

U = upstream (influye) · D = downstream (se adapta) · OHS = servicio abierto · PL = lenguaje publicado · ACL = capa anticorrupción.

## 3. Relaciones una por una

| # | Upstream | Downstream | Patrón | Contrato | Por qué este patrón |
|---|---|---|---|---|---|
| R1 | Calendario Académico | Todos | **Servicio abierto + Lenguaje publicado** | Consulta `periodo actual`, `periodo por código`; evento `PeriodoActualCambiado`; el código `AAAA-N` es el identificador publicado | Muchos consumidores, contrato estable y pequeño |
| R2 | Identidad y Acceso | Todos | **Servicio abierto** | `Autorizar(sesión, permiso, recurso)` → Permitido / Denegado + campos visibles; token con identidad y clase | Una sola política de acceso; ningún contexto reimplementa reglas de alcance o conflicto |
| R3 | Keycloak | Identidad y Acceso | **Capa anticorrupción** | Puerto `IProveedorDeIdentidad`; el traductor convierte usuarios, grupos y eventos de Keycloak en `Usuario`, `CuentaBloqueada`, `SesionIniciadaConDosPasos` | Genérico comprado; su modelo (realms, clients, required actions) no debe entrar al nuestro |
| R4 | Identidad y Acceso | Comunicaciones (Área 6) | **Lenguaje publicado** | Eventos de acceso (`CuentaBloqueada`, `UsuarioDesactivado`, `ConflictoDeInteresDeclarado`…) que generan avisos | Comunicaciones avisa sin conocer el modelo de identidad |
| R5 | Auditoría (Área 6) | Identidad y Acceso, Calendario | **Núcleo compartido (Shared Kernel)** | `IBitacora.Registrar(...)` en la misma transacción que cada decisión | Mismo contrato que todas las áreas |
| R6 | Programas y Otorgamiento (Área 3) | Identidad y Acceso | **Cliente / Proveedor** | `IConsultaDeProgramas`: programa de un recurso, responsable | La autorización necesita saber de qué programa es cada recurso |
| R7 | Evaluación (Área 2) ↔ Identidad y Acceso | — | **Sociedad (Partnership)** | Un único registro de conflictos de interés (agregado `ConflictoDeInteres` en Identidad y Acceso). La HU-17 lo usa para el evaluador; la HU-79 para Coordinador/Dirección. Evaluación reacciona a `ConflictoDeInteresDeclarado` anulando la evaluación | La regla es la misma (conflicto entre personas, permanente) y la autorización necesita verlo |

## 4. Cómo se identifican las mismas cosas entre contextos

| Concepto | Quién es dueño | Cómo lo ven los demás |
|---|---|---|
| Usuario | Identidad y Acceso | `UsuarioId` + rol en Auditoría (`Actor`), Comunicaciones (autor, destinatario interno) |
| Persona (postulante/becario) | Postulación (Área 1) | `Usuario.PersonaId`; `ConflictoDeInteres.Postulante` |
| Programa | Programas (Área 3) | `ProgramaId` en `Alcance` y en `ResponsableAlterno` |
| Periodo académico | Calendario Académico | `CodigoDePeriodo` (`2026-1`) en todos los contextos |

## 5. Decisión de despliegue (resumen)

El 2026-12-06 el equipo decidió desplegar los contextos de las Áreas 6 y 7 en **tres microservicios**, cada uno hexagonal y con su propia base. Los contextos y sus relaciones de este documento no cambian; solo cambia que se comunican por eventos de integración (outbox) y APIs internas en lugar de eventos en proceso.

| Microservicio | Bounded contexts | HU | Puerto local | Base |
|---|---|---|---|---|
| Comunicaciones (`src/Comunicaciones`) | Comunicaciones | HU-62 a HU-66 | 5006 | `ascenso_comunicaciones` |
| Reportería y Cumplimiento (`src/Reporteria`) | Reportería e Indicadores, Auditoría y Cumplimiento, panel de indicadores (Área 7) | HU-67 a HU-72, HU-80 | 5008 | `ascenso_reporteria` |
| Administración (`src/Administracion`) | Identidad y Acceso, Calendario Académico (Área 7) | HU-73 a HU-79 | 5007 | `ascenso_identidad` |

Detalle en [18](18-arquitectura-hexagonal-y-antipatrones.md).
