## Context

Este cambio amplía el módulo `src/Web/src/features/desembolsos/` creado en `web-area4-datos-de-pago-y-mis-desembolsos`, reutilizando `ConfirmacionOtp.tsx`, `InsigniaDeEstado.tsx`, `ClienteHttp` (`baseUrl: "/api"`, `cache: "no-store"`), los tokens oficiales de `src/Web/src/app/globals.css` y los componentes de `src/Web/src/shared/ui/`.

En la base de implementación estaba presente el change de datos de pago, pero sus componentes aún no estaban en el código. Esta rama incluye la base del adaptador, el paso de confirmación reutilizable y la modificación por Finanzas que enlaza el panel.

`Ascenso.Desembolsos.Api` usa `JsonStringEnumConverter`, por lo que `ModalidadDePago` viaja como `"Mensual" | "PorSemestre" | "PagoDirectoALaUniversidad"` y `TipoDeDestinatario` como `"Becario" | "UniversidadAliada"`.

## Goals / Non-Goals

**Goals:**
- Cubrir los flujos principales y alternos de HU-42, HU-43, HU-44, HU-46 y HU-50 con coherencia visual institucional y manejo explícito de reglas de concurrencia y fail-closed (RD-13, RD-14, RN-18, RN-22).
- Diferenciar el acceso en `/desembolsos` para `AdministradorFinanciero` (operación completa) frente a `Direccion` (vista ejecutiva con acceso a reportes financieros) evitando llamadas `403` innecesarias al backend.

**Non-Goals:**
- No implementar pantallas de suspensión, reactivación o revocación de beca del Área 5 (HU-45, HU-47, HU-48 se cubren en Lote 2 — Área 5); el enlace `alerta.enlace` de HU-46 navega hacia la ruta de seguimiento de la beca.
- No modificar backend `.NET`, `docker-compose.yml`, `.env.example` ni introducir `Moq`.

## Decisions

### 1. Contratos HTTP verificados contra `Ascenso.Desembolsos.Api`

- **HU-42 (`CalendarioController`, política `AdministradorFinanciero` + 2FA):**
  - `GET /api/desembolsos/becas-por-programar?periodo={periodo}` → `BecaPorProgramarDto[] { becaId, becarioId, programaId, montoAprobadoDelPeriodo, moneda, periodo, tieneDatosDePago }`.
  - `POST /api/desembolsos/becas/{becaId}/calendario/propuesta` → body `{ modalidad }` → `PropuestaDeCalendarioDto { becaId, periodo, modalidad, montoAprobado, moneda, desembolsos: DesembolsoPropuestoDto[] }`.
  - `POST /api/desembolsos/becas/{becaId}/calendario` → body `{ modalidad, desembolsos: [{ monto, fecha, destinatario }] }` → `201 CalendarioDto`.
  - `POST /api/desembolsos/becas/{becaId}/calendario/desembolsos` → body `{ monto, fecha, destinatario }` → `200 CalendarioDto` (ampliación de calendario existente, FA-6).
- **HU-43 (`DesembolsosController`, política `AdministradorFinanciero` + 2FA):**
  - `GET /api/desembolsos/programados?fecha=&programa=&becaId=&periodo=` → `DesembolsoProgramadoDto[] { desembolsoId, becaId, becarioId, programaId, monto, moneda, fechaProgramada, destinatarioTipo, destinatarioId }`.
  - `POST /api/desembolsos/{desembolsoId}/confirmacion/solicitud` → body `{ fechaDePago, monto, moneda, metodo, referencia, destinatarioTipo, destinatarioId, confirmaPagoParcial }` → `202 { venceEn }`.
  - `POST /api/desembolsos/{desembolsoId}/confirmacion` → mismo cuerpo + `codigo` → `200 ConfirmacionDeDesembolsoDto { pagado: DesembolsoDto, diferencia: DesembolsoDto | null }`.
  - Ante `Desembolso.PagoParcialSinConfirmar`, mostrar aviso y checkbox de confirmación de pago parcial antes de reenviar con `confirmaPagoParcial: true` (FA-3 / CA-43.6). Manejar `Calendario.BecaNoHabilitada` (FA-4), `Calendario.EstadoDeBecaNoVerificable` (HTTP 503 fail-closed, RD-13) y `Desembolso.YaProcesado` (HTTP 409, FA-7).
- **HU-44 (`DesembolsosController`, política `AdministradorFinanciero` + 2FA):**
  - `GET /api/desembolsos/por-resolver?programa=` → `DesembolsoPorResolverDto[] { desembolsoId, becaId, becarioId, programaId, estado, montoPorResolver, moneda, fechaProgramada, fechaDelEvento, motivo, referenciaDevolucion, destinatarioTipo, destinatarioId }`.
  - `POST /api/desembolsos/{desembolsoId}/falla` → body `{ fecha, motivo }` → `200 DesembolsoDto` (sobre `Programado`).
  - `POST /api/desembolsos/{desembolsoId}/devolucion` → body `{ fecha, montoDevuelto, moneda, motivo, referencia }` → `200 DesembolsoDto` (sobre `Pagado`).
  - `POST /api/desembolsos/{desembolsoId}/reprogramacion` → body `{ nuevaFecha?, destinatarioTipo?, destinatarioId? }` → `200 ReprogramacionDeDesembolsoDto { origen, nuevo, cancelado }` (mostrar claramente `nuevo.estado`: `"Programado"`, `"Detenido"` por beca suspendida FA-3, o `cancelado === true` por beca terminada FA-4).
- **HU-46 (`AlertasDeRevisionController`, política `AlertasDeRevisionDeSuspension`: `Coordinador` + 2FA):**
  - `GET /api/desembolsos/alertas/revision-de-suspension` → `AlertaDeRevisionDto[] { suspensionId, becaId, programaId, coordinadorId, nombreDelBecario, nombreDelPrograma, motivo, diasSuspendida, numeroDeAviso, fechaDeRevision, enlace, accionEsperada, generadaEn }`.
- **HU-50 (`ReportesFinancierosController`, política `ReportesFinancieros`: `AdministradorFinanciero` | `Direccion` | `Coordinador` + 2FA):**
  - `POST /api/desembolsos/reportes/financiero` → body `Criterios { programas: string[] | null, periodos: string[], donante: string | null, exportar: boolean, formato: "CSV" | "PDF" | null }` → `200 RespuestaReporte` (síncrono) o `202 RespuestaReporte { estado: "Generando reporte" }` (segundo plano FA-2).
  - `GET /api/desembolsos/reportes/financiero/{id}` → `200 RespuestaReporte { id, estado, criterios, fechaDeCorte, filas: ReporteFinancieroDto[] | null, url: string | null }`.
  - `GET /api/desembolsos/reportes/financiero/{id}/archivo` → `200 RespuestaReporte` con `url` firmada privada (vigencia máx. 15 min) para descarga sin datos personales (RN-22).
  - Polling acotado cada 3 segundos mientras `estado === "Generando reporte"`, con limpieza al desmontar y botón manual `Actualizar estado`.

### 2. Autorización por ruta y navegación

- `/desembolsos`: `<GuardiaDeRuta rolesPermitidos={["AdministradorFinanciero", "Direccion"]} requiereSegundoFactor mensajeSinSegundoFactor="...">`. Si el usuario tiene rol `AdministradorFinanciero`, carga y muestra las pestañas operativas (`Becas por programar`, `Programados`, `Por resolver`); si solo tiene rol `Direccion`, muestra un resumen de acceso directo hacia `/desembolsos/reportes` sin invocar endpoints exclusivos de `AdministradorFinanciero`.
- `/desembolsos/reportes`: `<GuardiaDeRuta rolesPermitidos={["AdministradorFinanciero", "Direccion", "Coordinador"]} requiereSegundoFactor mensajeSinSegundoFactor="...">`.
- `/desembolsos/alertas-suspension`: `<GuardiaDeRuta rolesPermitidos={["Coordinador"]} requiereSegundoFactor mensajeSinSegundoFactor="...">`.
- En `navegacionPorRol.ts`, agregar `reportes-financieros` (`/desembolsos/reportes`, roles `["AdministradorFinanciero", "Direccion", "Coordinador"]`) y `alertas-suspension` (`/desembolsos/alertas-suspension`, rol `["Coordinador"]`), preservando `desembolsos` (`/desembolsos`, roles `["AdministradorFinanciero", "Direccion"]`).

### 3. Patrones de diseño y bitácora

- **Máquina de estados en UI (RD-14):** Las acciones visibles dependen estrictamente de `EstadoDesembolso`: `Programado` permite confirmar con OTP o registrar falla; `Pagado` permite registrar devolución; `Fallido`/`Devuelto` solo permiten reprogramar o cancelar vía `/reprogramacion` (nunca volver atrás).
- **Bitácora:** `CalendarioDeDesembolsosProgramado`, `DesembolsoProgramado`, `DesembolsoPagado`, `DesembolsoFallido`, `DesembolsoDevuelto`, `DesembolsoReprogramado`, `DesembolsoCancelado` y `ReporteFinancieroExportado` se registran en `Ascenso.Desembolsos.Api`, correlacionados con `X-Correlation-Id`.
- **Consulta de pagos para Finanzas:** La API expone las bandejas `programados` y `por-resolver`. La acción de devolución se habilita sobre pagos confirmados en el panel o devueltos como `Pagado` en la respuesta de una ampliación. Un listado histórico de pagos para ese rol requiere un contrato de lectura adicional.
- **Fecha de reprogramación:** El formulario propone la fecha actual. El backend exige una fecha cuando crea un nuevo desembolso y admite resolver una beca terminada mediante cancelación aunque no se envíe la fecha.
- **Destino de alertas:** La UI conserva la ruta relativa o la URL HTTP(S) devuelta por la API. La pantalla de detalle de la beca pertenece a Seguimiento.

## Risks / Trade-offs

- **Llamadas 403 para `Direccion` en `/desembolsos`:** `CalendarioController` y `DesembolsosController` exigen `AdministradorFinanciero`. Mitigación: condicionar las consultas operativas a `usuario.roles.includes("AdministradorFinanciero")`.
- **Polling infinito en HU-50 FA-2:** Mitigación: detener el temporizador al desmontar o cuando `estado !== "Generando reporte"`, y ofrecer botón manual de recarga.
- **Colisión con `navegacionPorRol.test.ts`:** El test verifica que `Coordinador` no vea la ruta exacta `/desembolsos`. Mitigación: usar rutas diferenciadas `/desembolsos/reportes` y `/desembolsos/alertas-suspension`.
