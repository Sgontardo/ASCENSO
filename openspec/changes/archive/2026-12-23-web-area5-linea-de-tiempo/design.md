## Context

Este cambio cierra la implementación frontend de las Áreas 4 y 5 reemplazando el último placeholder (`src/Web/src/app/(portal)/seguimiento/page.tsx`). Reutiliza `features/seguimiento/`, `InsigniaDeEstadoBeca`, el helper de descarga autenticada vía `Blob`, tokens de `src/Web/src/app/globals.css` y componentes de `src/Web/src/shared/ui/`.

## Goals / Non-Goals

**Goals:**
- Reutilizar un único componente `LineaDeTiempoDeBeca.tsx` para la vista del becario y la vista institucional respetando el nivel de detalle proyectado por el backend (`Becario`, `Coordinador`, `Fundacion`).
- Evitar errores `403` cuando un `Postulante` entra a `/seguimiento` (entrada compartida con `Becario` en `navegacionPorRol.ts`).

**Non-Goals:**
- No aplicar filtrado de permisos en cliente como única barrera: `Ascenso.GestionDeBecas.Api` ya oculta `actor`, `justificacion` y `documentos` según `NivelDeDetalle` y sanea textos sensibles.
- No modificar backend `.NET`, `docker-compose.yml`, `.env.example` ni usar `Moq` o `Auditor`.

## Decisions

### 1. Contratos HTTP verificados contra `Ascenso.GestionDeBecas.Api`

- **Becario (`LineaDeTiempoController`, política `Becario`):**
  - `GET /api/seguimiento/mi-beca` → `ResumenBeca[] { becaId, programaId, estado, periodoActual }`.
  - `GET /api/seguimiento/mi-beca/linea-de-tiempo?becaId=&tipo=&periodo=` → `Cronologia { becaId, estadoBeca, periodoActual, vistaParcial, aviso, proximoPaso, hitos: Hito[] }`.
  - `GET /api/seguimiento/mi-beca/linea-de-tiempo/{eventoId}/documentos/{documentoId}?becaId=` → archivo binario descargado con `Authorization`, `cache: "no-store"` y `Blob`.
- **Fundación (`LineaDeTiempoController`, política `ConsultarLineaDeTiempoFundacion`: `Coordinador` | `Direccion` | `AdministradorFinanciero` + 2FA):**
  - `GET /api/seguimiento/becas/{becaId}/linea-de-tiempo?tipo=&periodo=` → `Cronologia`.
  - `GET /api/seguimiento/becas/{becaId}/linea-de-tiempo/{eventoId}/documentos/{documentoId}` → archivo binario (el backend habilita descarga solo a `Coordinador`; `Direccion` y `AdministradorFinanciero` reciben `documentos: []`).
- **Estructura de `Hito`:** `{ eventoId, tipo, fechaHora, titulo, periodo, motivo, accionEsperada, documentos: Documento[], actor?: { id, rol }, justificacion?: string }`.

### 2. Autorización por ruta y comportamiento por rol

- `/seguimiento`: `<GuardiaDeRuta rolesPermitidos={["Postulante", "Becario"]}>`. Solo consulta `/api/seguimiento/mi-beca` cuando `usuario.roles.includes("Becario")`. Para `Postulante` sin rol `Becario`, renderiza `EstadoVacio` con enlaces a `/postulacion` y `/programas/mi-oferta`.
- `/seguimiento/becas/[becaId]/linea-de-tiempo`: `<GuardiaDeRuta rolesPermitidos={["Coordinador", "Direccion", "AdministradorFinanciero"]} requiereSegundoFactor mensajeSinSegundoFactor="...">`.
- Accesos directos del hub del `Becario`: `/seguimiento/mi-beca/reportes`, `/seguimiento/mi-beca/permanencia`, `/seguimiento/mi-beca/renovaciones`, `/seguimiento/mi-beca/pausas` y `/desembolsos/mi-beca`.
- `vistaParcial: true`: mostrar `Alerta` amarilla con `aviso` manteniendo visibles los hitos locales.
- Bitácora: operación de solo lectura; `ClienteHttp` propaga `X-Correlation-Id`.

## Risks / Trade-offs

- **Múltiples becas para un mismo becario:** El backend exige `becaId` si el usuario tiene más de una beca. Mitigación: consultar primero `GET /api/seguimiento/mi-beca`, seleccionar automáticamente la primera si hay una o mostrar selector si hay varias, y pasar siempre `becaId` a la línea de tiempo y descargas.
- **Descarga de documentos sin Bearer en `<a href>`:** Mitigación: usar botón que invoca `fetch` autenticado a `Blob` y revoca la Object URL tras la descarga.
