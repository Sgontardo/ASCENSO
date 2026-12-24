## Context

El portal frontend usa el stack obligatorio `Next.js 16`, `React 19`, `Tailwind CSS v4`, `Vitest 5` y `@testing-library/react`. El rewrite de `src/Web/next.config.ts` ya redirige `/api/seguimiento/:ruta*` hacia `${GESTION_BECAS_API_URL}/api/seguimiento/:ruta*`, por lo que `fuenteHttp.ts` utiliza `ClienteHttp` (`baseUrl: "/api"`) con `cache: "no-store"` y `X-Correlation-Id`.

`Ascenso.GestionDeBecas.Api` serializa enums como texto mediante `JsonStringEnumConverter` (`EstadoBeca`: `"Otorgada" | "Activa" | "Renovada" | "Suspendida" | "Concluida" | "Revocada"`, `CausaDeRevocacion`: `"RetiroDeLaUniversidad" | "InformacionFalsa" | "IncumplimientoGrave" | "CompromisoNoEntregado" | "Otra"`).

## Goals / Non-Goals

**Goals:**
- Alinear todos los estilos con los tokens de `src/Web/src/app/globals.css` y reutilizar los componentes de `src/Web/src/shared/ui/` (`Alerta`, `Boton`, `Campo`, `EstadoVacio`, `Insignia`, `Modal`, `PasoAPaso`, `Tabla`, `TarjetaKpi`).
- Implementar el adaptador dual `fuenteHttp.ts` + `fuenteSimulada.ts` con `ProveedorDeSeguimiento` y `useFuenteDeSeguimiento()`.
- Reutilizar `ConfirmacionOtp` sin acoplar módulos de distintas áreas y sin persistir códigos OTP en almacenamiento del navegador.

**Non-Goals:**
- No implementar HU-51/54/55, HU-56/57/59/60 ni HU-61 (corresponden a los demás changes del Lote 2).
- No modificar código C#, migraciones EF Core, `docker-compose.yml` ni `.env.example`, ni usar `Moq` ni el rol obsoleto `Auditor`.

## Decisions

### 1. Arquitectura modular y patrones de diseño (`src/Web/src/features/seguimiento/`)

- **Puerto/Adaptador (Hexagonal frontend):** `fuenteDeSeguimiento.ts` define `FuenteDeSeguimiento`; `fuenteHttp.ts` invoca `/api/seguimiento/...` con `cache: "no-store"`; `fuenteSimulada.ts` provee datos realistas para modo demo y pruebas.
- **Inyección por Context:** `useSeguimiento.tsx` expone `ProveedorDeSeguimiento`, `useFuenteDeSeguimiento()` y `useCarga()`, alternando automáticamente a `fuenteSimulada` cuando `modo === "simulado"`.
- **Insignia oficial (`InsigniaDeEstadoBeca.tsx`):** `Otorgada` y `Renovada` → celeste (`marca-celeste`), `Activa` → verde (`marca-verde`), `Suspendida` → amarillo (`marca-amarillo`), `Revocada` → peligro (`estado-peligro`), `Concluida` → neutro.
- **Reutilización de OTP:** Si `ConfirmacionOtp.tsx` existe en `features/desembolsos`, promoverlo a `src/Web/src/shared/ui/ConfirmacionOtp.tsx` dejando un re-export en `features/desembolsos/components/ConfirmacionOtp.tsx` para mantener compatibilidad sin acoplar features.

### 2. Contratos HTTP verificados contra `Ascenso.GestionDeBecas.Api`

- **Consultas de lectura sin cambios en C#:**
  - **Detalle de beca (`/seguimiento/becas/[becaId]`):** NO invocar `GET /api/seguimiento/becas/{becaId}` (`BecasSeguimientoController` exige política M2M `Integracion` y devolvería `403`). En su lugar, hidratar desde `GET /api/seguimiento/becas/{becaId}/linea-de-tiempo` (`LineaDeTiempoController`, política `ConsultarLineaDeTiempoFundacion`: `Coordinador` | `Direccion` | `AdministradorFinanciero` + 2FA), que entrega `becaId`, `estadoBeca`, `periodoActual` y los hitos (incluyendo motivo/acción esperada de suspensión y posposiciones).
  - **Listado de becas (`/seguimiento/becas`):** Componer desde `GET /api/programas/presupuesto` y `GET /api/programas/historial?programaId=...` filtrando `tipo === "Beca"` (`HistorialDeBecasController`, mismos roles + 2FA), ofreciendo además acceso directo por identificador `becaId`.
  - **Becas del becario (`obtenerMisBecas`):** Exponer desde la base `GET /api/seguimiento/mi-beca` (`ResumenBeca[]`, política `Becario`) para que las pantallas de Área 5 (`reportes`, `permanencia`, `renovaciones`, `pausas` y `linea-de-tiempo`) resuelvan `becaId` automáticamente (con respaldo de `?becaId=` en URL).
- **Suspensión y posposición (`SuspensionDeBecasController`, política `SuspenderBeca`: `Coordinador` + 2FA):**
  - `POST /api/seguimiento/becas/{becaId}/suspender` → body `{ motivo, accionEsperada, fechaDeRevision: "YYYY-MM-DD" | null, revisionIndefinida: boolean }`.
  - `POST /api/seguimiento/becas/{becaId}/suspension/posponer-revision` → body `{ nuevaFecha: "YYYY-MM-DD", justificacion }`.
- **Reactivación (`SuspensionDeBecasController`, política `SuspenderBeca`: `Coordinador` + 2FA):**
  - `POST /api/seguimiento/becas/{becaId}/reactivar` → body `{ justificacion, origenVerificacion: "Proveedor" | "Constancia", referenciaConstancia?: string }`. Cuando `origenVerificacion === "Constancia"`, `referenciaConstancia` es obligatoria.
- **Revocación (`RevocacionDeBecasController`, política `RevocarBeca`: `Coordinador` + 2FA):**
  - `POST /api/seguimiento/becas/{becaId}/revocar/otp` → body `{ causa, motivo }` → `EmisionDeOtp { venceEn }` (con rate limiting HTTP `429`).
  - `POST /api/seguimiento/becas/{becaId}/revocar` → body `{ causa, motivo, codigoOtp }` (**nota:** el campo JSON en este controlador es `codigoOtp`, distinto a `codigo` en Desembolsos).

### 3. Máquina de estados en UI y autorización por ruta

- **Transiciones permitidas (`EstadoBeca`):**
  - `Otorgada` → solo `Revocar` (RD-15, p. ej. `CompromisoNoEntregado`).
  - `Activa` / `Renovada` → `Suspender` y `Revocar`.
  - `Suspendida` → `Posponer revisión`, `Reactivar` y `Revocar`.
  - `Concluida` / `Revocada` → estados terminales; ocultar botones de transición (RN-19).
- **Guardias de ruta:** `/seguimiento/becas` y `/seguimiento/becas/[becaId]` usan `<GuardiaDeRuta rolesPermitidos={["Coordinador", "Direccion", "AdministradorFinanciero"]} requiereSegundoFactor mensajeSinSegundoFactor="...">`. Las acciones de escritura (`Suspender`, `Posponer`, `Reactivar`, `Revocar`) solo se habilitan si `usuario.roles.includes("Coordinador")`.
- **Errores críticos:** HTTP `403` por conflicto de interés (RN-02) se presenta sin filtrar datos internos; HTTP `409` (`La beca cambió. Solicite un nuevo código.`) obliga a recargar y reiniciar el flujo OTP; HTTP `429` y `503` informan reintento seguro.

### 4. Bitácora y trazabilidad

- `Ascenso.GestionDeBecas.Api` registra `BecaSuspendida`, `FechaDeRevisionModificada`, `BecaReactivada`, `CodigoDeVerificacionEnviado`, `VerificacionFallida` y `BecaRevocada`, correlacionados mediante `X-Correlation-Id`.

## Risks / Trade-offs

- **Diferencia de nombre del campo OTP:** `RevocacionDeBecasController` espera `codigoOtp`, no `codigo`. Mitigación: probar explícitamente el payload exacto en `fuentes.test.ts`.
- **Visibilidad de `Direccion` y `AdministradorFinanciero`:** No pueden ejecutar transiciones de `Coordinador`. Mitigación: ocultar botones mutables cuando falta el rol `Coordinador` y evitar llamadas `403`.
