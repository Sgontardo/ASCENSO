# Proposal — Contratos y acuerdos interáreas de las Áreas 6 y 7

## Why

El change paraguas `areas6-7-cierre-integraciones-y-contratos` fue archivado tras entregar la anulación de plazos por `UsuarioDesactivado` (Tarea 1.1, PR #224), y Gestión de Becas ya integró HU-56 (`RenovacionSolicitada` y `VentanaDeRenovacionAbierta`, PR #223). Antes de ejecutar los changes de código `02` al `16`, es necesario congelar en un contrato único y verificable todos los acuerdos entre las Áreas 6 y 7 y las Áreas 1 a 5 para eliminar discrepancias sobre nombres reales de eventos, payloads, endpoints internos, clientes M2M de Keycloak, lista definitiva de permisos (D-A7-08) y frontera de pruebas.

### Trazabilidad RF / RNF

- **RF-29 a RF-32 (HU-62 a HU-66):** contratos de eventos del Área 5, contactos reales de destinatarios (Áreas 1, 3 y 7) y notificaciones interáreas.
- **RF-33 a RF-36 (HU-67 a HU-72):** proyección de promedio académico con escala, `nombre` del becario en `BecarioHabilitado`, bitácora consolidada `RegistroDeBitacora` y documentos de soporte de auditoría externa (Áreas 2, 3 y 4).
- **RF-37 a RF-40 (HU-73 a HU-80):** propagación de `identificacion` a Keycloak, política M2M en rutas internas (incluido OTP compartido por Áreas 4 y 5), lista definitiva de permisos D-A7-08, consulta de uso de periodo académico (CA-78.6), búsqueda de postulante para conflicto de interés (HU-79) y verificación de reconexión SignalR del panel (CA-80.6).
- **RNF:** interoperabilidad entre microservicios, confidencialidad (RD-25), trazabilidad (RN-03), seguridad (RN-12) y procesamiento en segundo plano / tiempo real.
- **Contratos externos adicionales:** `src/Desembolsos/CONTRATOS-PENDIENTES.md` (propagación de `identificacion`, clientes M2M y alcance de `gestion-becas-desembolsos`).

## What Changes

- Crear el documento canónico de acuerdos `docs/acuerdos/contratos-interareas-areas6-7.md` cubriendo los frentes contractuales entre Áreas 6–7 y Áreas 1–5 (eventos, payloads JSON, endpoints HTTP internos, clientes M2M, permisos D-A7-08 y frontera de pruebas).
- Actualizar `docs/ddd/area-6/20-decisiones-y-supuestos.md`, `docs/ddd/area-7/19-decisiones-y-supuestos.md` y `docs/ddd/area-7/07-agregado-tipo-de-usuario.md` para cerrar los ítems "⚠️ Validar" y corregir supuestos desactualizados (bitácora local en `Comunicaciones` y `Administracion`, eventos reales del Área 5 tras HU-51..56, OTP compartido entre Área 4 y Área 5).
- Registrar la capacidad `contratos-interareas-areas6-7` como contrato de referencia para los changes `02` al `17`.
- **Alcance estrictamente documental:** este change no modifica código C#, migraciones, `docker-compose.yml` ni `deploy/keycloak/realm-ascenso.json`.

## Capabilities

### New Capabilities
- `contratos-interareas-areas6-7`: catálogo congelado de contratos HTTP, eventos de integración, clientes M2M de Keycloak, lista definitiva de permisos D-A7-08 y criterios de verificación interáreas entre las Áreas 6–7 y las Áreas 1–5.

### Modified Capabilities
- *(Ninguna.)*

## Impact

- **Microservicios afectados a nivel de contrato documental (sin cambios de código en este change):** `Ascenso.Comunicaciones`, `Ascenso.Reporteria`, `Ascenso.Administracion`, `Ascenso.Postulaciones`, `Ascenso.Evaluacion`, `Ascenso.Programas`, `Ascenso.Desembolsos`, `Ascenso.GestionDeBecas` y `deploy/keycloak`.
- **Archivos a crear/actualizar al aplicar el change:**
  - `docs/acuerdos/contratos-interareas-areas6-7.md` (nuevo)
  - `docs/ddd/area-6/20-decisiones-y-supuestos.md`
  - `docs/ddd/area-7/19-decisiones-y-supuestos.md`
  - `docs/ddd/area-7/07-agregado-tipo-de-usuario.md`
