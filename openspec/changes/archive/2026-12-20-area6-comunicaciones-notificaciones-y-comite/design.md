## Context

Este change cierra **C6**, **Área 4 §3.1** y la **Tarea 2.3 (HU-64 CA-64.1)** en `Ascenso.Comunicaciones` (Área 6A) tomando como fuente de verdad los contratos y productores reales verificados en el repositorio:

- `src/Reporteria/Ascenso.Reporteria.Application/Bitacora/ComandosDeBitacora.cs` (`IntegridadDeBitacoraComprometida`).
- `src/Administracion/Ascenso.Administracion.Domain/Usuarios/EventosDeUsuario.cs` (`UsuarioDesactivado`, `PermisosDeUsuarioCambiados`).
- `src/Desembolsos/Ascenso.Desembolsos.Domain/DatosDePago/DatosDePagoRegistrados.cs`, `src/Desembolsos/Ascenso.Desembolsos.Infrastructure/ReportesFinancieros/ReportesRepository.cs` (`ReporteFinancieroListo`) y `src/Desembolsos/Ascenso.Desembolsos.Domain/Calendario/EventosDelCalendario.cs` (`DesembolsoReprogramado`).
- `src/Evaluacion/Ascenso.Evaluacion.Domain/Evaluaciones/EvaluadorAsignado.cs` (`Guid? LoteId`).
- `docs/historias-de-usuario-completas-ascenso.md` (HU-64, HU-70, HU-75) y `src/Desembolsos/CONTRATOS-PENDIENTES.md` §3.1.

## Goals / Non-Goals

**Goals:**
- Notificar los 6 eventos reales faltantes sin exponer datos sensibles (RD-25).
- Agrupar avisos de asignaciones al comité por `loteId` sin mezclar lotes distintos y preservando el respaldo por ventana de 1 minuto para eventos sin `loteId`.
- Persistir los lotes pendientes en PostgreSQL con una migración aditiva EF Core y `ValueComparer` explícito.
- Mantener 100 % de compatibilidad con las pruebas existentes (`ComiteTests`, `DesactivacionDeEvaluadorTests`, `CatalogoDeNotificacionesTests`).

**Non-Goals:**
- No agregar eventos ni plazos del Área 5 ni anulación de plazos por `BecaRevocada` (Change `07`).
- No modificar otros microservicios ni introducir `Moq` o secretos.

## Decisions

### D1 — Seis nuevas entradas en `CatalogoDeNotificaciones.cs`

Añadir `public long EnteroLargo(string campo)` en `CatalogoDeNotificaciones.Lector` (usando `TryGetInt64`) y registrar:

1. **`IntegridadDeBitacoraComprometida`** (Reportería, HU-70 CA-70.5):
   - Payload: `{ registroAfectadoId?, secuencia (long), motivo, detectadaEn, registroDeAlertaId, destinatarios }`.
   - Destinatario: `DestinatarioSolicitado.ConRol("Direccion")`.
   - Título: `"Alerta: integridad de bitácora comprometida"`.
   - Texto: incluye `secuencia` (`e.EnteroLargo("secuencia")`), `registroAfectadoId` (si `e.IdOpcional("registroAfectadoId")` tiene valor) y `motivo`.
   - Acción: `"Revise de inmediato la bitácora de auditoría y el registro afectado"`. Enlace: `"/auditoria/bitacora"`.
2. **`UsuarioDesactivado`** (Administración, HU-75):
   - Payload: `{ usuarioId, tipo, clase, motivo, ocurridoEn }`.
   - Destinatario: `DestinatarioSolicitado.Usuario(e.Id("usuarioId"))`.
   - Título: `"Su cuenta fue desactivada"`.
   - Texto: incluye `tipo` y `motivo`. Acción: `null` (`"Ninguna"`). Enlace: `"/"`.
   - Coexiste con `AplicarPlazosAlRecibirEvento` (que anula los plazos del comité del usuario).
3. **`PermisosDeUsuarioCambiados`** (Administración, HU-75):
   - Payload: `{ usuarioId, tipoAnterior, tipoNuevo, alcanceAnterior, programasAnteriores, alcanceNuevo, programasNuevos, ocurridoEn }`.
   - Destinatario: `DestinatarioSolicitado.Usuario(e.Id("usuarioId"))`.
   - Título: `"Cambios en sus permisos de acceso"`.
   - Texto: informa `tipoNuevo`, el nuevo alcance (`"todos los programas"` si `alcanceNuevo` es `"Todos"`, o la cantidad de `programasNuevos` si está presente) y que rige desde la siguiente operación. Acción: `null`. Enlace: `"/"`.
4. **`DatosDePagoRegistrados`** (Desembolsos, HU-40):
   - Payload: `{ becarioId, ultimosCuatro, titularTerceroConfirmado, ocurridoEn }`.
   - Destinatario principal: `DestinatarioSolicitado.Becario(e.Id("becarioId"))`, título `"Datos de pago registrados"`, texto con solo los últimos 4 dígitos (`ultimosCuatro`, RD-25), aclarando cuenta de tercero si `titularTerceroConfirmado` es `true`, acción `"Si usted no registró estos datos, comuníquese con la Fundación"`, enlace `"/becas/datos-de-pago"`.
   - Si `titularTerceroConfirmado == true`: emite además una segunda notificación a `DestinatarioSolicitado.ConRol("AdministradorFinanciero")` indicando cuenta de tercero terminada en `ultimosCuatro`, acción `null`, enlace `"/desembolsos"`.
5. **`ReporteFinancieroListo`** (Desembolsos, HU-50):
   - Payload: `{ reporteId, usuarioId, formato, fechaDeCorte, estado, archivoDisponible }`.
   - Destinatario: `DestinatarioSolicitado.Usuario(e.Id("usuarioId"))`.
   - Título: `"Reporte financiero listo"`.
   - Texto: indica `formato` en mayúsculas, `fechaDeCorte` (`e.FechaTexto("fechaDeCorte")`) y si el archivo está disponible (nunca incluir URL firmada).
   - Acción: `"Descargue el reporte financiero"` si `archivoDisponible == true`, si no `null`. Enlace: `$"/desembolsos/reportes/{e.Id("reporteId")}"`.
6. **`DesembolsoReprogramado`** (Desembolsos, HU-44):
   - Payload: `{ becaId, becarioId, desembolsoId, desembolsoOrigenId, monto, moneda, fechaProgramada, estado, destinatarioTipo, destinatarioId, ocurridoEn }`.
   - Destinatario: `DestinatarioSolicitado.Becario(e.Id("becarioId"))`.
   - Título: `"Desembolso reprogramado"`.
   - Texto: indica `monto`, `moneda` y la nueva `fechaProgramada` (`e.FechaTexto("fechaProgramada")`). Acción: `null`. Enlace: `"/becas/desembolsos"`.

### D2 — Agrupación de avisos al comité por `loteId` con respaldo de 1 minuto (Tarea 2.3)

- **`ValoresDeRecordatorios.cs`:**
  - `public sealed record LoteDeAvisoPendiente(Guid? LoteId, List<Guid> Evaluaciones, DateTimeOffset UltimaAsignacionEn);`
  - `public sealed record AvisoDeLoteListo(Guid? LoteId, int Cantidad);`
- **`EventosDeRecordatorios.cs`:**
  - Ampliar `AsignacionesAvisadasAlComite` con `Guid? LoteId = null` al final para mantener compatibilidad con constructores/pruebas existentes.
- **`Plazo.cs`:**
  - Mantener `private readonly List<LoteDeAvisoPendiente> _lotesPendientes = new();` y sincronizar `AsignacionesSinAvisar` con la suma de evaluaciones sin avisar en `_lotesPendientes` (conservando intacto el índice filtrado `ix_plazo_asignaciones_sin_avisar` y `ILecturaDePlazos.ConAvisoPendienteAsync()`).
  - `AgregarEvaluacion(Guid evaluacionId, DateTimeOffset fechaLimite, bool avisar, DateTimeOffset ahora, Guid? loteId = null)`: si `avisar == true`, busca el lote con `l.LoteId == loteId` (o lo crea). Agrega `evaluacionId` si no está en el lote y actualiza el `UltimaAsignacionEn` de **ese** lote (no reinicia el temporizador de otros lotes). Cuando `loteId == null`, actualiza también `Plazo.UltimaAsignacionEn` para preservar compatibilidad con el fallback y `ComiteTests`.
  - `QuitarEvaluacion(Guid evaluacionId, DateTimeOffset ahora)`: además de quitar de `_evaluaciones`, remueve `evaluacionId` del lote pendiente que lo contenga, elimina el lote si quedó vacío y recalcula `AsignacionesSinAvisar`.
  - `LotesListosParaAvisar(DateTimeOffset ahora, TimeSpan ventana)`:
    - Si `Estado != EstadoDePlazo.Pendiente || AsignacionesSinAvisar <= 0`, devuelve lista vacía.
    - Para lotes con `LoteId != null`: listo si `lote.UltimaAsignacionEn <= ahora - ventana`.
    - Para el lote con `LoteId == null`: listo si `(UltimaAsignacionEn ?? lote.UltimaAsignacionEn) <= ahora - ventana` (compatible con `ComiteTests.cs`, que actualiza `Plazo.UltimaAsignacionEn` con `ExecuteUpdateAsync`).
    - Compatibilidad con filas legadas pre-migración: si `_lotesPendientes.Count == 0 && AsignacionesSinAvisar > 0 && UltimaAsignacionEn <= ahora - ventana`, devuelve `[new AvisoDeLoteListo(null, AsignacionesSinAvisar)]`.
  - `AvisoPendiente(DateTimeOffset ahora, TimeSpan ventana)`: conserva su firma devolviendo `LotesListosParaAvisar(ahora, ventana).FirstOrDefault()?.Cantidad`.
  - `RegistrarAvisoDeLote(Guid? loteId, DateTimeOffset ahora)`: localiza el lote (o toma `AsignacionesSinAvisar` si es fila legada), registra `AsignacionesAvisadasAlComite(Id, ResponsableId, cantidad, FechaLimite, ahora, loteId)`, remueve el lote de `_lotesPendientes`, incrementa `AvisosEnviados` y recalcula `AsignacionesSinAvisar`. `RegistrarAviso(DateTimeOffset ahora)` delega al primer lote de `_lotesPendientes` (o `null`).
- **`CatalogoDePlazos.cs`:**
  - Añadir `Guid? LoteId = null` a `AccionSobrePlazo`.
  - En `"EvaluadorAsignado"`, leer `e.IdOpcional("loteId")` y pasarlo en `AccionSobrePlazo`.
- **`ComandosDeRecordatorios.cs`:**
  - En `AplicarEventoDePlazos`, pasar `accion.LoteId` a `delComite.AgregarEvaluacion(...)`.
  - En `AvisarAsignacionesAlComite`, recorrer todos los lotes devueltos por `plazo.LotesListosParaAvisar(ahora, VentanaDelLote)`. Por cada lote, construir la referencia determinística:
    - Si `lote.LoteId is { } id`: `IdFijo($"{plazo.Id.Valor:N}|lote|{id:N}|{plazo.AvisosEnviados + 1}")`
    - Si `lote.LoteId is null`: `IdFijo($"{plazo.Id.Valor:N}|aviso|{plazo.AvisosEnviados + 1}")`
    Crear la notificación y llamar a `plazo.RegistrarAvisoDeLote(lote.LoteId, ahora)`.

### D3 — Persistencia EF Core y migración aditiva `Hu64LotesDeAvisoAlComite`

- En `ComunicacionesDbContext.MapearPlazo`, mapear `_lotesPendientes` a la columna `lotes_sin_avisar` (`jsonb`) con:
  - `ValueConverter<List<LoteDeAvisoPendiente>, string>` (serialización JSON camelCase estable).
  - **`ValueComparer<List<LoteDeAvisoPendiente>>`** explícito (comparación por JSON serializado, hash y copia profunda) para que EF Core detecte mutaciones in-place de la lista.
- Crear migración aditiva `Hu64LotesDeAvisoAlComite` en `Ascenso.Comunicaciones.Infrastructure/Persistencia/Migraciones/` agregando la columna `lotes_sin_avisar` (`jsonb`, `nullable: false`, `defaultValueSql: "'[]'::jsonb"`) a `comunicaciones.plazo` y actualizando `ComunicacionesDbContextModelSnapshot.cs`.

## Risks / Trade-offs

- **Detección de cambios en `jsonb`:** sin `ValueComparer`, EF Core no detecta modificaciones en `_lotesPendientes`; se mitiga con comparador por serialización y copia profunda, cubierto por pruebas de integración contra PostgreSQL real.
- **`UsuarioDesactivado` en dos manejadores:** ahora lo atienden `AplicarPlazosAlRecibirEvento` (anula plazos del comité) y `NotificarHitoAlRecibirEvento` (notifica al usuario). Se verifica que `DesactivacionDeEvaluadorTests.cs` no sufra regresiones.
- **Compatibilidad con `ComiteTests.cs`:** al actualizar únicamente `Plazo.UltimaAsignacionEn` en el lote de respaldo (`loteId == null`), las pruebas existentes continúan pasando sin alterarse.
