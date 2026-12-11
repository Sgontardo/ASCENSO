# 11 · Agregado `RegistroDeBitacora`

> **Actualizado el 2026-12-10.** Con tres microservicios no hay núcleo compartido en proceso: cada servicio implementa `IBitacora` sobre su propia base (misma transacción que la decisión) y publica cada fila como el evento `RegistroDeBitacora`. Reportería y Cumplimiento la consolida en la cadena sellada. El contrato de §3 se mantiene como la forma de la entrada; el detalle del evento está en el README de `src/Reporteria`.

**BC:** Auditoría y Cumplimiento · **RF:** RF-35 + RNF de trazabilidad ("sin posibilidad de edición retroactiva silenciosa") · **HU:** HU-70, HU-71
**Propósito:** que toda decisión sobre un postulante o becario quede registrada para siempre (quién, cuándo, por qué) y que nadie pueda alterarla sin que se note.

| Tipo | Elemento | HU |
|---|---|---|
| Agregado (Shared Kernel) | `RegistroDeBitacora` | HU-70 |
| Servicio de dominio | `SelladorDeBitacora`, `VerificadorDeIntegridad`, `PoliticaDeEnmascaramiento` | HU-70 |
| Consulta | Búsqueda en la bitácora | HU-71 |
| Agregado | `ExportacionParaAuditoria` | HU-72 → [12](12-agregado-exportacion-para-auditoria.md) |

---

## 1. Estructura

Cada registro es su propio agregado, **inmutable desde que nace**. No tiene métodos de modificación.

| Atributo | Tipo | Notas |
|---|---|---|
| `Id` | `RegistroId` (Guid) | |
| `Secuencia` | long | Monótona, sin huecos; ordena la cadena |
| `OcurridoEn` | `DateTimeOffset` | **Hora del servidor**, nunca la del cliente |
| `Actor` | `Actor` (VO) | `Tipo` (Usuario, Sistema), `UsuarioId?`, `Nombre` o nombre del proceso programado, `Rol` (tipo de usuario o rol fijo en ese momento) |
| `Accion` | `NombreDeAccion` (VO) | Nombre del evento en código, de la lista de la columna "Bitácora" de cada HU |
| `EntidadAfectada` | `EntidadAfectada` (VO) | `Tipo` (Postulación, Beca, Oferta, Desembolso, Usuario, TipoDeUsuario, Periodo, Consulta, Programa…), `Id` |
| `ProgramaId` | `ProgramaId?` | Para el alcance del Coordinador (HU-71 FA-2) |
| `PersonaAfectadaId` | `PersonaId?` | Para buscar por persona (identificación) |
| `EstadoAnterior` / `EstadoNuevo` | texto? | Para cambios de estado |
| `Justificacion` | texto? | Obligatoria cuando la HU de origen la exige |
| `Datos` | JSON | Datos relevantes **ya enmascarados** |
| `HashAnterior` | 64 hex | Sello del registro `Secuencia − 1` |
| `Hash` | 64 hex | `SHA-256(forma canónica del registro + HashAnterior)` |

**Fábrica:** `RegistroDeBitacora.Crear(actor, accion, entidad, cambio, justificacion, datos, reloj)` valida:

- Actor presente; si es Sistema, con nombre del proceso (CA-70.2).
- Acción del catálogo conocido.
- Justificación presente si la acción la exige (lista en [18](18-trazabilidad-reglas.md) §3).
- `Datos` pasados por `PoliticaDeEnmascaramiento` (sin ingreso ni composición familiar; cuentas con últimos 4 dígitos; sin contraseñas, códigos OTP ni secretos de 2FA).

## 2. Invariantes

- **I-B1** Solo se agregan registros. No existe operación de edición ni de borrado para ningún rol, incluida la Dirección. (RN-03, RD-22, CA-70.3)
- **I-B2** Una decisión y su registro se confirman **juntos o ninguno** (misma transacción). (HU-70 FA-1, CA-70.4)
- **I-B3** Cada registro encadena el sello del anterior; cualquier alteración posterior rompe la cadena. (HU-70 paso 3)
- **I-B4** Exactamente un registro por decisión confirmada. (Postcondición HU-70) — si la operación se reintenta con la misma clave de idempotencia, no se duplica.
- **I-B5** Un intento de editar o borrar se rechaza y se registra como `IntentoDeAlteracionDeBitacora` con el actor que lo intentó.

## 3. Contrato de la entrada de bitácora

```csharp
// Ascenso.SharedKernel.Bitacora (paquete pequeño, versionado, cambia solo por acuerdo)
public interface IBitacora
{
    // Se llama dentro de la unidad de trabajo del caso de uso que decide.
    void Registrar(EntradaDeBitacora entrada);
}

public sealed record EntradaDeBitacora(
    Actor Actor,
    string Accion,                 // nombre del evento, ej. "BecaRevocada"
    EntidadAfectada Entidad,
    Guid? ProgramaId,
    Guid? PersonaAfectadaId,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string? Justificacion,
    IReadOnlyDictionary<string, object?> Datos,
    Guid ClaveDeIdempotencia);
```

Cada contexto llama `IBitacora.Registrar` desde su caso de uso (o desde un decorador/aspecto transversal sobre los casos de uso que deciden, como propone la nota de diseño de HU-70). El adaptador escribe en la bitácora local del servicio **en la misma transacción** de base de datos; el outbox la publica como `RegistroDeBitacora` y Auditoría la agrega a `registro_de_bitacora` en Reportería y Cumplimiento.

## 4. Servicios de dominio

| Servicio | Responsabilidad |
|---|---|
| `SelladorDeBitacora` | Asigna `Secuencia`, toma el `Hash` del último registro y calcula el nuevo. La obtención del último sello se serializa (un candado a nivel de base de datos durante la inserción) |
| `VerificadorDeIntegridad` | Proceso diario: recorre la cadena desde el último punto verificado; si un sello no coincide o falta una secuencia → `IntegridadDeBitacoraComprometida` con el registro afectado y alerta a Dirección (CA-70.5) |
| `PoliticaDeEnmascaramiento` | Enmascara y excluye datos sensibles antes de guardar o exportar |

## 5. Consulta de la bitácora (HU-71)

No es un agregado: es una consulta de solo lectura.

- **Filtros:** postulación o beca, persona (identificación → `PersonaAfectadaId`), actor, tipo de acción, programa, rango de fechas.
- **Orden:** cronológico (por `Secuencia`).
- **Columnas:** fecha y hora, actor y rol, acción, entidad, estado anterior y nuevo, justificación; detalle con `Datos`.
- **Alcance:** Dirección ve todo; Coordinador solo registros con `ProgramaId` en su alcance; los demás roles, acceso denegado.
- **Exportar** CSV o PDF → registra `BitacoraExportada` (con filtros).
- **No existe** ninguna acción de edición o borrado en la interfaz ni en la API.

Cualquier intento de modificar o borrar (por pantalla, API o un `UPDATE/DELETE` que la base rechaza mediante permisos y disparador) produce `IntentoDeAlteracionDeBitacora`.
