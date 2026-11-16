# ASCENSO · Áreas 6 y 7 · Documentación DDD y specs de OpenSpec

Documentación de Domain-Driven Design y especificaciones OpenSpec de las **Áreas 6 (Comunicaciones, Reportería y Cumplimiento)** y **7 (Administración General)** del PRD de ASCENSO.
Fuentes: `PRD_ASCENSO_UCAB_DesarrolloSoftware.docx` (RF-29 a RF-40), `Proyecto Desarrollo.docx` (HU-62 a HU-80, reglas RN/RD), Clase 08 (DDD) y Clase 09 (Arquitectura).

## Contenido

```text
ddd-areas-6-7/
├── README.md                                   ← este archivo
├── docs/ddd/areas-6-7/
│   ├── 01-alcance-y-subdominios.md             ← qué cubre, core/soporte/genérico, actores
│   ├── 02-lenguaje-ubicuo.md                   ← glosario por contexto + palabras prohibidas
│   ├── 03-bounded-contexts-y-context-map.md    ← 5 contextos, context map (Mermaid), patrones de relación
│   ├── 04-bc-comunicaciones.md                 ← Notificacion, Plazo, Consulta, PoliticaDeComunicacion
│   ├── 05-bc-reporteria-e-indicadores.md       ← Consentimiento, ReporteDeImpacto, proyecciones CQRS
│   ├── 06-bc-auditoria-y-cumplimiento.md       ← RegistroDeBitacora (núcleo compartido), ExportacionParaAuditoria
│   ├── 07-bc-identidad-y-acceso.md             ← Usuario, TipoDeUsuario, permisos, ConflictoDeInteres, autorización
│   ├── 08-bc-calendario-academico.md           ← CalendarioAcademico / PeriodoAcademico
│   ├── 09-eventos-de-dominio-e-integracion.md  ← eventos publicados, consumidos y faltantes en otras áreas
│   ├── 10-reglas-de-negocio-e-invariantes.md   ← RN/RD → agregado → invariante; reglas nuevas RD-26 a RD-35
│   ├── 11-casos-de-uso-y-trazabilidad.md       ← RF → HU → comando → agregado → capability → requisito
│   ├── 12-arquitectura-hexagonal.md            ← monolito modular, puertos y adaptadores, estructura .NET, pruebas
│   └── 13-decisiones-y-pendientes.md           ← decisiones D67-1 a D67-16, inconsistencias, contratos con otras áreas
└── openspec/
    ├── config.yaml                             ← contexto del proyecto para OpenSpec (idioma, reglas, stack)
    ├── specs/                                  ← vacío: se llena al archivar el change
    └── changes/areas-6-7-comunicaciones-y-administracion/
        ├── .openspec.yaml
        ├── proposal.md                         ← por qué, qué cambia, 15 capabilities, impacto
        ├── design.md                           ← decisiones técnicas con alternativas, riesgos, migración
        ├── tasks.md                            ← 14 grupos de tareas, cada una con su verificación
        └── specs/                              ← 15 specs: 133 requisitos, 182 escenarios GIVEN/WHEN/THEN
            ├── notificaciones/  recordatorios/  consultas/
            ├── consentimiento-de-presentacion/  reporte-de-impacto/
            ├── reporte-institucional/  panel-de-indicadores/
            ├── bitacora-de-auditoria/  exportacion-para-auditoria/
            ├── cuentas-y-autenticacion/  usuarios-internos/  tipos-de-usuario/
            ├── control-de-acceso/  conflictos-de-interes/
            └── calendario-academico/
```

## Cómo usarlo con OpenSpec

Validado con OpenSpec CLI 2.0.0 en modo estricto (`openspec validate --all --strict` → 1 passed, 0 failed).

1. Copia las carpetas `docs/` y `openspec/` a la raíz del repositorio.
   - Si el repositorio **ya tiene** `openspec/` (por ejemplo, porque otro integrante ya lo inició), copia solo `openspec/changes/areas-6-7-comunicaciones-y-administracion/` y agrega el bloque `context` de este `config.yaml` al `config.yaml` existente.
2. Comprueba:
   ```bash
   openspec list                     # debe aparecer areas-6-7-comunicaciones-y-administracion
   openspec validate areas-6-7-comunicaciones-y-administracion --strict
   openspec show areas-6-7-comunicaciones-y-administracion
   ```
3. Implementa con tu asistente (`/opsx:apply` o `openspec instructions apply --change areas-6-7-comunicaciones-y-administracion`), que sigue `tasks.md`.
4. Al terminar, `openspec archive areas-6-7-comunicaciones-y-administracion` mueve los 15 specs a `openspec/specs/` como fuente de verdad.

## Resumen del modelo

| Bounded context | Agregados principales | RF |
|---|---|---|
| Comunicaciones | `Notificacion`, `Plazo`, `Consulta`, `PoliticaDeComunicacion` | RF-29 a RF-32 |
| Reportería e Indicadores | `ConsentimientoDePresentacion`, `ReporteDeImpacto` + proyecciones (institucional, indicadores, impacto) | RF-33, RF-34, RF-40 |
| Auditoría y Cumplimiento | `RegistroDeBitacora` (núcleo compartido), `ExportacionParaAuditoria` | RF-35, RF-36 |
| Identidad y Acceso | `Usuario`, `TipoDeUsuario`, `CatalogoDeIncompatibilidades`, `ConflictoDeInteres`, `ResponsableAlterno` + `ServicioDeAutorizacion` | RF-37, RF-39, 2FA |
| Calendario Académico | `CalendarioAcademico` (con `PeriodoAcademico`) | RF-38 |

## Qué revisar antes de entregar

Las decisiones marcadas **⚠️ Validar** en `docs/ddd/areas-6-7/13-decisiones-y-pendientes.md`:

- **D67-5:** un solo registro de conflictos de interés compartido con el Área 2 (HU-17).
- **D67-6:** se quitó "registrar + confirmar desembolsos" de las incompatibilidades porque el Administrador financiero base hace ambas cosas.
- **D67-16:** la lista de permisos de las Áreas 1–5 es una propuesta.
- Tres eventos que las Áreas 1 y 5 aún no publican y los recordatorios necesitan (`PostulacionIniciada`, `PeriodoDeReporteAbierto`, `VentanaDeRenovacionAbierta`).
