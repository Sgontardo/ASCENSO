# 03 · Bounded Context y Context Map

## Bounded Context `Evaluacion`

*Un límite dentro del cual cada palabra tiene un solo significado.*

Dentro de este contexto, **Postulación** significa solo esto: *algo que se evalúa*. No tiene ingreso familiar, ni documentos editables, ni estado propio que gestionar. Se representa con una **proyección local** alimentada por eventos del Área 1:

| La "Postulación" en cada contexto | Qué guarda |
|---|---|
| **Postulación** (Área 1) | Datos del perfil, documentos, estados Recibida → … → Rechazada, retiro |
| **Evaluación** (Área 2, este) | `PostulacionId`, `PostulanteId`, `CicloId`, `ProgramaId`, universidad, carrera, fecha de recepción. Nada más. |
| **Otorgamiento** (Área 3) | Oferta, monto, condiciones, aceptación |

> "No existe *el modelo* de la postulación. Existe una Postulación en cada contexto, y se conectan por el identificador." (Clase 08, slide 14)

**Bounded Context ≠ microservicio** (slide 15), pero en ASCENSO los microservicios son obligatorios, así que este contexto se despliega como el servicio `Ascenso.Evaluacion`, con su propio esquema de base de datos (`evaluacion`).

## Context Map

```
                          ┌──────────────────────────┐
                          │  Identidad y Acceso (A7) │  genérico
                          │  JWT, roles, 2FA,        │
                          │  conflictos del coord.   │
                          └────────────┬─────────────┘
                                       │ U
                                       │  Conformista (claims JWT)
                                       │  + ACL (conflictos RF-39)
                                       ▼ D
┌──────────────────────┐   eventos   ┌──────────────────────────┐   eventos    ┌──────────────────────────┐
│  Postulación (A1)    │◄───────────►│      EVALUACIÓN (A2)     │─────────────►│  Otorgamiento (A3)       │
│                      │  Sociedad   │          core            │ U   Cliente/ │                          │
│                      │ (Partnership│                          │   Proveedor  │                          │
└──────────────────────┘             └──────┬────────────▲──────┘◄─────────────└──────────────────────────┘
                                            │            │         cupo liberado (oferta rechazada/
                     Servicio abierto +     │            │         expirada, beca revocada)
                     lenguaje publicado     │            │ D  ACL (TraductorDeProgramas)
                       (eventos)          U │            │ U  Cliente/Proveedor
                                            ▼            │
                    ┌──────────────────────────┐  ┌──────┴───────────────────┐
                    │ Comunicaciones y         │  │ Programas y Fondos (A3)  │
                    │ Auditoría (A6)           │  │ cupo, presupuesto,       │
                    │ notificaciones, bitácora │  │ cobertura, monto estimado│
                    └──────────────────────────┘  └──────────────────────────┘

        Núcleo compartido (Shared Kernel) con A3 y A4: el Value Object `Dinero`.
```

| Relación | Patrón | Qué fluye | Notas de implementación |
|---|---|---|---|
| Postulación ↔ Evaluación | **Sociedad** (Partnership) | A1 → A2: `PostulacionEnEvaluacion` (también tras la anulación de No elegible, HU-11). A2 → A1: `RankingEmitido` (rechazadas por puntaje mínimo), `ListaDeEsperaCerrada`. | El mismo equipo coordina la máquina de estados de la postulación. **Solo A1 cambia el estado** de la postulación: al recibir los eventos de A2, su agregado `Postulacion` pasa a Rechazada y registra `PostulacionRechazada`. |
| Postulación (convocatorias) → Evaluación | **Cliente / Proveedor** + **ACL** | Ciclo de postulación (HU-03): existencia, programa y fecha de apertura. | Puerto `ICatalogoDeCiclos` con adaptador HTTP (`AREA1_CICLOS_URL`) y simulado solo en desarrollo (HU-15, decisión 25 de 18). Acordar `GET /ciclos/{id}` con el Área 1. |
| Programas y Fondos → Evaluación | **Cliente / Proveedor** + **ACL** | Cupo del ciclo, presupuesto disponible del programa, monto estimado de cada postulación según cobertura. | `TraductorDeProgramas` (infraestructura) convierte la respuesta HTTP en `CondicionesDeOtorgamiento` y `Dinero`. Si A3 cambia su API, solo cambia el traductor. |
| Evaluación → Otorgamiento | **Cliente / Proveedor** (A2 upstream) | `RankingEmitido` (postulaciones seleccionadas), `PostulanteDeListaDeEsperaPropuesto`. | A3 emite la oferta y **vuelve a validar** presupuesto (la línea de corte solo consulta, no reserva). |
| Otorgamiento → Evaluación | **Cliente / Proveedor** (A3 upstream) | `OfertaEmitida` (sale de la lista de espera), `OfertaRechazada`, `OfertaExpirada`, `BecaRevocada` (cupo y monto liberados). | Manejadores en A2 que llaman a `ListaDeEspera`. |
| Identidad y Acceso → Evaluación | **Conformista** (+ ACL para conflictos) | Claims del JWT: `UsuarioId`, roles (`Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`…), programas a cargo. Conflictos declarados por el Coordinador (RF-39). | El dominio nunca ve el JWT: la aplicación lo traduce a `Decisor` / `UsuarioId`. |
| Evaluación → Comunicaciones y Auditoría | **Servicio abierto + lenguaje publicado** | Todos los eventos de [13-eventos-de-dominio.md](13-eventos-de-dominio.md), con esquema estable y versionado. | Comunicaciones decide el canal (correo, WebSocket). Auditoría consolida en sus reportes la bitácora que este servicio ya escribió en su transacción (RN-03, D-A2-03). |
| Evaluación ↔ Desembolsos (A4) | **Caminos separados** | Nada. | No hay integración directa. |

