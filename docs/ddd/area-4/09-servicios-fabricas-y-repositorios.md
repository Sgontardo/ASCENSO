# 09 · Servicios, fábricas y repositorios

## Servicios de dominio

| Servicio | Responsabilidad |
|---|---|
| `PlanificadorDeCalendario` | Propone el calendario según la modalidad: cuotas iguales por mes del periodo (Mensual), un pago al inicio (Por semestre) o un pago a la universidad al inicio (Pago directo). El redondeo se absorbe en la última cuota para que la suma sea exacta (CA-42.1, CA-42.2). |

No hay servicio de verificación de presupuesto en este dominio: HU-42 controla solo el tope por becario (RN-18); el presupuesto del programa se actualiza en el Área 3 mediante eventos (`DesembolsoPagado`, `DesembolsoDevuelto`, `DesembolsoCancelado`).

## Fábricas

| Fábrica | Qué garantiza |
|---|---|
| `CalendarioDeDesembolsos.Programar(...)` | Nace con INV-CAL-01 a 03 cumplidas; no existe un calendario inválido. |
| `DatosDePagoDelBecario.Registrar(...)` | Nace con INV-PAG-02 y 03 cumplidas. |
| `RevisionDeSuspension.Registrar(...)` | Nace `Vigente` a partir de `BecaSuspendida` (HU-46). |
| `Desembolso.Reprogramar(...)` (interna del agregado) | Crea el desembolso nuevo referenciando al original (RD-14). |

## Repositorios

| Interfaz | Métodos |
|---|---|
| `ICalendarioDesembolsosRepository` | `ObtenerPorBecaYPeriodo(becaId, periodo)`, `ObtenerPorDesembolso(desembolsoId)`, `Guardar(calendario)` |
| `IDatosDePagoRepository` | `ObtenerPorBecario(becarioId)`, `Guardar(datos)` |
| `IRevisionDeSuspensionRepository` | `ObtenerPorId(suspensionId)`, `ObtenerVigentePorBeca(becaId)`, `Guardar(revision)` |
| `IBecasParaPagosRepository` | Réplica de la beca alimentada por los eventos del Área 5. |

Las consultas de HU-46 (bandeja de alertas), HU-49 y HU-50 no usan estos repositorios: van por puertos de consulta en `Application` (CQRS ligero).

## Puertos de salida

| Puerto | Propósito |
|---|---|
| `IConsultaEstadoBeca` | `EstadoParaPagos(becaId)`: consulta de lectura a Seguimiento, sin bloqueo y con tiempo de espera corto; falla cerrado. |
| `IPresupuestoProgramaPort` | Solo lectura: `ObtenerResumen(programaId, periodo)` para HU-50. Los movimientos de presupuesto ya no son llamadas: salen como eventos `DesembolsoPagado`, `DesembolsoDevuelto` y `DesembolsoCancelado`. |
| `IBecaOtorgadaPort` | Respaldo HTTP cuando la réplica aún no tiene la beca (`GET /api/seguimiento/becas/{becaId}`, contrato provisional de HU-42 que implementa `hu51`). |
| `IContextoDeBecaPort` | Consulta al Área 3 del Coordinador responsable, nombre del becario y nombre del programa para alertas (HU-46). |
| `IConvenioUniversidadPort` | Datos de pago de la universidad aliada (HU-30). |
| `IServicioOtp` | `Emitir(actorId, operacion)`; `Validar(actorId, operacion, codigo)` → `ComprobanteOtp`; aplica vigencia e intentos. |
| `INotificador` | Correos y alertas (asíncrono). |
| `IBitacoraDeAuditoria` | Registro inmutable, solo inserción. |
| `IReloj` | Hora del servidor. |