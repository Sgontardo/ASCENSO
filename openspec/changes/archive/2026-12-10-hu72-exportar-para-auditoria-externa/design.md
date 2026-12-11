# Design: HU-72 Exportar información para auditorías externas

> **Microservicio:** `Ascenso.Reporteria` (`src/Reporteria`, contexto Auditoría). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/exportacion-para-auditoria/spec.md` (requisitos). Usa el microservicio `Ascenso.Reporteria` de la HU-70 (PR #27).

Modelo de referencia:
- `docs/ddd/area-6/12-agregado-exportacion-para-auditoria.md` (agregado `ExportacionParaAuditoria`, estados y eventos).
- `14-servicios-fabricas-y-repositorios.md` (`IConsultaFinanciera`, `IConsultaDeDocumentos`, `IAlmacenDeArchivos`), `15-eventos-de-dominio.md` y `19-arquitectura-hexagonal-y-antipatrones.md`.

Restricciones:
- Los datos financieros y los documentos son de las Áreas 2, 3 y 4: se leen por puertos de consulta, no desde sus tablas.

## Goals / Non-Goals

**Goals:**
- Agregado `ExportacionParaAuditoria` (Solicitada → Generando → Generada / SinDatos / Vencida).
- Generación en segundo plano del ZIP con datos protegidos y lista de faltantes.
- Enlace de descarga temporal y regeneración.

**Non-Goals:**
- Exportar la bitácora (HU-71) o el consolidado institucional (HU-69).

## Decisions

### 1. Agregado
- `Solicitar(usuario, filtros, ahora)` → Solicitada; `ExportacionParaAuditoriaSolicitada`.
- `MarcarGenerada(archivo, faltantes, venceEn)` → Generada; `ExportacionParaAuditoriaGenerada` (filtros, faltantes, vencimiento).
- `MarcarSinDatos()` → SinDatos; `ExportacionParaAuditoriaSinDatos`.
- `EnlaceVigente(ahora)`: falso después de `VenceEn` (7 días por defecto, configurable). `Regenerar` crea una exportación nueva con los mismos filtros (FA-4).

### 2. Vista previa
`EstimarPaqueteDeAuditoria(filtros)` pide a los puertos los conteos (desembolsos, aportes, documentos) sin descargar archivos (paso 2). Si los conteos de desembolsos y aportes son cero, responde de inmediato `SinDatos` (FA-1).

### 3. Generación (Hangfire)
- Trabajo `GenerarPaqueteDeAuditoria` que arma el ZIP por secciones: resumen (CSV y PDF), desembolsos, aportes y documentos descargados de Firebase en streaming.
- Un documento que falla al descargarse se agrega a `faltantes.csv` y se registra `DocumentoFaltanteEnExportacion`; la generación sigue (FA-2).
- El ZIP se sube a Firebase y se genera una URL firmada con vencimiento.

### 4. Datos protegidos
Los puertos financieros devuelven ya enmascarados destinatarios y cuentas (últimos 4 dígitos); el generador no tiene acceso a datos socioeconómicos. Prueba automática que busca patrones de cuentas completas en el paquete (CA-72.4).

### 5. Acceso y bitácora
Permiso `ExportarParaAuditoria` (Administrador financiero y Dirección) con segundo factor. `ExportacionParaAuditoriaGenerada` en la bitácora con usuario, fecha y filtros (CA-72.5).

## Risks / Trade-offs

- [Paquetes muy grandes] → Mitigación: streaming a Firebase y límite de tamaño con aviso.
- [Puertos de otras áreas sin contrato] → Mitigación: adaptadores provisionales y contrato a acordar.

## Open Questions

- Formato exacto de las actas del comité que entrega el Área 2.
