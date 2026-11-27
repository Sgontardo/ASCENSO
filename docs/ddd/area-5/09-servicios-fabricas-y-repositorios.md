# 09 · Servicios, fábricas y repositorios

## Servicios de dominio

| Servicio | Responsabilidad |
|---|---|
| `EvaluadorDePermanencia` | Recibe el reporte vigente y las `CondicionDePermanencia` y devuelve la `EvaluacionPermanencia` con las condiciones incumplidas (esperado y obtenido) y la consecuencia más severa. Puro, sin infraestructura. |
| `PoliticaDeRenovacion` | Dictamina si una renovación es aprobable: permanencia `Cumple`, promedio ≥ mínimo, reserva efectiva y sin consecuencia pendiente. Devuelve un `DictamenDeRenovacion` con el motivo si no lo es. |
| `ResolutorDeReporteVigente` | Aplica RD-17: decide cuál reporte es vigente y si hay discrepancia. |

La traducción del formato de cada universidad **no** es un servicio de dominio: es un adaptador de infraestructura (ACL). La conversión de escala es del VO `Promedio`.

## Fábricas

| Fábrica | Qué garantiza |
|---|---|
| `SeguimientoAcademico.Abrir(becaId, periodo, fechaLimite)` | Nace con un único seguimiento por beca y periodo. |
| `FabricaDeProveedoresAcademicos` (en `Infrastructure`) | Elige el adaptador de `IProveedorEstatusAcademico` según la universidad de la beca. |

## Repositorios

| Interfaz | Métodos |
|---|---|
| `IBecaRepository` | `ObtenerPorId(becaId)`, `ObtenerPorIdConBloqueo(becaId)`, `Guardar(beca)` |
| `ISeguimientoAcademicoRepository` | `ObtenerPorBecaYPeriodo(becaId, periodo)`, `Guardar(seguimiento)` |
| `IVentanasDeRenovacionRepository` [#20] | Ventanas recibidas por `VentanaDeRenovacionAbierta` |
| `IPeriodosDeReporteRepository` [#20] | Periodos de reporte recibidos por `PeriodoDeReporteAbierto` |

Las consultas masivas de los procesos programados (HU-52, 53, 58 y el inicio de pausas de HU-60) y la línea de tiempo (HU-61) van por puertos de consulta en `Application` (CQRS ligero).

## Puertos de salida

| Puerto | Propósito |
|---|---|
| `IProveedorEstatusAcademico` | `ObtenerReporte(universidadId, identificacion, periodo)` y `ObtenerMatriculaVigente(...)` → `EstatusAcademicoNormalizado`. Un adaptador por universidad. |
| `IConfiguracionDelPrograma` | Condiciones de permanencia y consecuencias, mínimo de renovación, duración, pausa máxima, compromiso exigido, excepción de conclusión ([#20]: ventana y fecha límite llegan por evento). |
| `IServicioOtp` | `Emitir(actorId, operacion)`; `Validar(...)` → `ComprobanteOtp`. |
| `INotificador` | Correos y alertas (asíncrono). |
| `IAlmacenDeArchivos` | Guarda constancias y justificantes en Firebase; devuelve `ReferenciaDeArchivo`. |
| `IBitacoraDeAuditoria` | Registro inmutable, solo inserción. |
| `IConflictoDeInteresPort` | Verifica el conflicto declarado entre coordinador y becario. |
| `IReloj` | Hora del servidor (ventanas y fechas límite). |

## Consultas que este servicio expone

| Consulta | Quién la usa | Contenido |
|---|---|---|
| `GET /api/seguimiento/becas/{becaId}/estado-para-pagos` | Área 4 (HU-43) | Estado de la beca; lectura sin bloqueo. |