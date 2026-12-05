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
| `IConfiguracionDelPrograma` | Condiciones de permanencia y consecuencias, mínimo de renovación, ventana de solicitud, duración máxima de pausa, compromiso exigido, días de reporte y excepción de conclusión. **Nota:** en Área 3 ya existe `GET /api/programas/{id}/configuracion` (`ConfiguracionDelProgramaDto`), pero hoy exige `RequiereCoordinador2FA` y no incluye `DuracionEnPeriodos` (viene en `OfertaAceptada`) ni costo del periodo siguiente; requiere habilitar acceso de servicio (`Integracion` o endpoint interno, ver D5). |
| `IServicioOtp` | `Emitir(actorId, operacion, huella)`; `Validar(actorId, operacion, huella, codigo)` → `ComprobanteOtp` (alineado a `Ascenso.Desembolsos`). |
| `INotificador` | Correos y alertas (asíncrono). |
| `IAlmacenDeArchivos` | Guarda constancias y justificantes en Firebase; devuelve `ReferenciaDeArchivo`. |
| `IBitacoraDeAuditoria` | Registro inmutable, solo inserción. |
| `IConflictoDeInteresPort` | Verifica el conflicto declarado entre coordinador y becario. |
| `IConsultaDePeriodos` | Consulta al Área 7 (`Ascenso.Calendario`): código `"AAAA-N"`, fechas de inicio/fin y mapeo con `periodoAcademicoId` (`Guid`). |
| `IConsultaDeDesembolsosPendientes` | Consulta al Área 4 si la beca tiene desembolsos `Programado`s en el periodo para aplicar el plazo de gracia de HU-58 (con adaptador simulado hasta acordar el endpoint con el Área 4). |
| `IFuenteDeLineaDeTiempo` | Consulta de lectura hacia la bitácora consolidada de Auditoría (Área 6) para HU-61 (con adaptador local/simulado hasta cerrar contrato D8). |
| `IReloj` | Hora del servidor (ventanas y fechas límite). |

## Consultas que este servicio expone

| Consulta | Quién la usa | Contenido |
|---|---|---|
| `GET /api/seguimiento/becas/{becaId}/estado-para-pagos` | Área 4 (HU-43, `ConsultaEstadoBecaSeguimiento`) | `{ becarioId, estado }` con el nombre exacto de `EstadoBeca` (no numérico); lectura sin bloqueo. |
| `GET /api/seguimiento/becas/{becaId}` | Área 4 (HU-42, `BecaOtorgadaPortAdapter`, respaldo provisional) | `{ becarioId, programaId, universidadId, estado, periodo, montoAprobadoDelPeriodo, compromisoExigido, compromisoAprobado, versionDeEstado }`. |