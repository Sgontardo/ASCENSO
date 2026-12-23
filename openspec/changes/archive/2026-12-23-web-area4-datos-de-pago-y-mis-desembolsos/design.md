## Context

El portal frontend usa el stack obligatorio `Next.js 16`, `React 19`, `Tailwind CSS v4`, `Vitest 5` y `@testing-library/react`. El proxy/rewrite de `src/Web/next.config.ts` ya redirige `/api/desembolsos/:ruta*` hacia `${DESEMBOLSOS_API_URL}/api/desembolsos/:ruta*`, por lo que `fuenteHttp.ts` consume los endpoints con `ClienteHttp` (`baseUrl: "/api"`) y `cache: "no-store"`, siguiendo el patrón de `src/Web/src/features/programas/fuenteHttp.ts`.

El microservicio `Ascenso.Desembolsos.Api` serializa enums como texto mediante `JsonStringEnumConverter` (`TipoDeCuenta`: `"Corriente" | "Ahorro"`, `EstadoDesembolso`: `"Programado" | "Pagado" | "Fallido" | "Devuelto" | "Detenido" | "Cancelado"`).

## Goals / Non-Goals

**Goals:**
- Garantizar coherencia visual exacta con los tokens oficiales de `src/Web/src/app/globals.css` (`--color-marca-verde`, `--color-marca-amarillo`, `--color-marca-celeste`, `--color-estado-peligro`, `--color-neutro-*` y tipografía `Plus Jakarta Sans`: `text-titulo-1..3`, `text-cuerpo`, `text-cuerpo-fuerte`, `text-pequeno`, `text-etiqueta`).
- Construir todas las pantallas con los componentes compartidos de `src/Web/src/shared/ui/` (`Alerta`, `Boton`, `Campo`, `EstadoVacio`, `Insignia`, `Modal`, `PasoAPaso`, `Tabla`, `TarjetaKpi`).
- Entregar `ConfirmacionOtp.tsx` reutilizable tanto en este cambio (HU-41) como en el siguiente cambio operativo (HU-43).
- Proteger los datos bancarios y OTP cumpliendo RD-25.

**Non-Goals:**
- No implementar pantallas de HU-42, HU-43, HU-44, HU-46 ni HU-50 (corresponden a `web-area4-calendario-confirmacion-y-reporte`).
- No modificar código C#, migraciones EF Core, `docker-compose.yml` ni `.env.example`.
- No eliminar todavía el rol obsoleto `"Auditor"` del tipo global `RolAscenso`.
- No introducir librerías UI nuevas ni `Moq`.

## Decisions

### 1. Arquitectura modular y patrones de diseño (`src/Web/src/features/desembolsos/`)

- **Puerto/Adaptador (Arquitectura Hexagonal frontend):** `fuenteDeDesembolsos.ts` define el contrato `FuenteDeDesembolsos`; `fuenteHttp.ts` implementa las llamadas sobre `ClienteHttp` (`baseUrl: "/api"`, `cache: "no-store"`); `fuenteSimulada.ts` aporta datos deterministas para modo demo y pruebas.
- **Inyección de dependencias por Context:** `useDesembolsos.tsx` expone `ProveedorDeDesembolsos` y `useFuenteDeDesembolsos()` (patrón de `useReporteria.tsx`), alternando automáticamente a `fuenteSimulada` cuando `modo === "simulado"`.
- **Componente reutilizable `ConfirmacionOtp.tsx`:** Orquesta `Modal`, `PasoAPaso`, `Campo`, `Alerta` y `Boton` para el flujo en dos pasos. Muestra la vigencia (`venceEn`) devuelta en HTTP `202 Accepted`, limpia el código del estado React al confirmar, cancelar o fallar definitivamente, nunca persiste OTPs en `localStorage`/`sessionStorage` ni los registra en consola, y traduce errores `Otp.Incorrecto`, `Otp.Vencido`, `Otp.IntentosAgotados`, `Otp.YaUsado`, `Otp.NoSolicitado`, `Otp.DemasiadasSolicitudes` (HTTP 429) y `Otp.ServicioNoDisponible` (HTTP 503).
- **Insignia oficial de estado (`InsigniaDeEstado.tsx`):** Mapea `EstadoDesembolso` al componente `Insignia`: `Pagado` → verde (`marca-verde`), `Programado` → celeste (`marca-celeste`), `Detenido` → amarillo (`marca-amarillo`), `Fallido` y `Devuelto` → peligro (`estado-peligro`), `Cancelado` → neutro.

### 2. Contratos HTTP verificados contra `Ascenso.Desembolsos.Api`

- **HU-40 y HU-41 (Becario — `DatosDePagoController`, política `Becario` con claim `becarioId` válido):**
  - `GET /api/desembolsos/mi-beca/datos-de-pago` → `200 DatosDePagoDto { banco, tipoDeCuenta, numeroEnmascarado, titularNombre, titularIdentificacion, titularTerceroConfirmado, registradoEn }` o `404 DatosDePago.NoEncontrado`.
  - `POST /api/desembolsos/mi-beca/datos-de-pago` → body `{ becaId, banco, tipoDeCuenta, numeroDeCuenta, titular: { nombre, identificacion }, confirmaTitularTercero }` → `201 DatosDePagoDto` (`409 DatosDePago.YaRegistrados`, `422 DatosDePago.TitularTerceroSinConfirmar` o `DatosDePago.FormatoDeCuentaInvalido`). En modo HTTP real, `becaId` se resuelve consultando `GET /api/seguimiento/mi-beca` (política `Becario`, devuelve `ResumenBeca[] { becaId, programaId, estado, periodoActual }`) o desde `?becaId=` si viene en la URL, eligiendo una beca `Otorgada` o `Activa` sin exigir al becario escribir un GUID manualmente.
  - `POST /api/desembolsos/mi-beca/datos-de-pago/modificacion/solicitud` → body `{ banco, tipoDeCuenta, numeroDeCuenta, titular: { nombre, identificacion }, confirmaTitularTercero }` → `202 { venceEn }`.
  - `POST /api/desembolsos/mi-beca/datos-de-pago/modificacion/confirmacion` → mismo cuerpo + `codigo` → `200 DatosDePagoDto`.
  - `GET /api/desembolsos/mi-beca/datos-de-pago/historial` → `200 HistorialDatosDePagoDto { vigente, actualizadoEn, historial: RegistroHistoricoDePagoDto[] }`.
- **HU-41 FA-4 (Finanzas — `DatosDePagoFinanzasController`, política `AdministradorFinanciero` + 2FA):**
  - `POST /api/desembolsos/becarios/{becarioId}/datos-de-pago/modificacion/solicitud` → `202 { venceEn }`.
  - `POST /api/desembolsos/becarios/{becarioId}/datos-de-pago/modificacion/confirmacion` → `200 DatosDePagoDto`.
  - `GET /api/desembolsos/becarios/{becarioId}/datos-de-pago/historial` → `200 HistorialDatosDePagoDto`.
- **HU-49 (Becario — `MiBecaDesembolsosController`, política `Becario`):**
  - `GET /api/desembolsos/mi-beca/desembolsos?periodo={periodo}` → `200 MisDesembolsosDto { periodo, moneda, montoAprobado, totalPagado, pendiente, estadoDeLaBeca, tieneCalendario, mensajeSinCalendario, desembolsos: MiDesembolsoDto[], suspension: SuspensionDeMiBecaDto | null, accionesPendientes: AccionPendienteDto[], periodosDisponibles: string[] }`.

### 3. Autorización por ruta, navegación y protección de datos (RD-25)

- `/desembolsos/mi-beca` y `/desembolsos/mi-beca/datos-de-pago`: `<GuardiaDeRuta rolesPermitidos={["Becario"]}>`.
- `/desembolsos/becarios/[becarioId]/datos-de-pago`: `<GuardiaDeRuta rolesPermitidos={["AdministradorFinanciero"]} requiereSegundoFactor mensajeSinSegundoFactor="...">`.
- En `navegacionPorRol.ts`, agregar `clave: "mis-desembolsos"`, `etiqueta: "Mis desembolsos"`, `ruta: "/desembolsos/mi-beca"`, `area: "desembolsos"`, `roles: ["Becario"]`.
- Nunca mostrar más que `numeroEnmascarado` (`•••• 1234`) en consultas o historial; limpiar `numeroDeCuenta` y `codigo` del estado React al completar o cancelar.
- Ante `DatosDePago.TitularTerceroSinConfirmar`, mostrar checkbox explícito para confirmar titular tercero y permitir reenviar con `confirmaTitularTercero: true` conservando los datos ingresados.

### 4. Bitácora y trazabilidad

- `Ascenso.Desembolsos.Api` registra en bitácora `DatosDePagoRegistrados`, `CodigoDeVerificacionEnviado`, `VerificacionFallida` y `DatosDePagoModificados`.
- `ClienteHttp` adjunta `X-Correlation-Id` en todas las solicitudes para correlación extremo a extremo.

## Risks / Trade-offs

- **Colisión con pruebas de navegación:** `navegacionPorRol.test.ts` valida que `Postulante` y `Coordinador` no vean `/desembolsos`. Mitigación: usar la ruta `/desembolsos/mi-beca` exclusiva para `Becario`.
- **Mensaje 2FA de `GuardiaDeRuta`:** El texto por defecto `MENSAJE_SIN_SEGUNDO_FACTOR` menciona Evaluación. Mitigación: añadir prop opcional `mensajeSinSegundoFactor` conservando el default existente.
- **Obtención de `becaId` en HU-40:** Si el becario no tiene una beca en estado `Otorgada` o `Activa` disponible desde el contexto, mostrar un `EstadoVacio` o `Alerta` clara explicando el motivo sin permitir un envío inválido.
