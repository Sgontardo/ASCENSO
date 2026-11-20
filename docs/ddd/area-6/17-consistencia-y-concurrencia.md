# 17 · Consistencia y concurrencia

## Escenarios

| Escenario | Estrategia |
|---|---|
| Una decisión de cualquier área y su registro de bitácora (HU-70 FA-1, CA-70.4) | `IBitacora.Registrar` se ejecuta **dentro de la misma transacción** que la decisión. Si el registro falla, la decisión no se confirma (I-B2, RD-31). |
| Dos decisiones simultáneas quieren el siguiente eslabón de la cadena | `SelladorDeBitacora` toma el último sello con un **candado a nivel de base de datos** durante la inserción: la cadena es global y sin huecos (D-A6-03). |
| El mismo evento de integración llega dos veces | Los consumidores deduplican por `eventoId`; además `Notificacion` tiene clave única `(evento, destinatario, tipo)` (I-N2). |
| El correo falla después de confirmar la decisión | La notificación se envía **fuera** de la transacción de origen (vía outbox) y se reintenta en segundo plano; la decisión no se revierte (I-N3, RD-20). |
| El solicitante reenvía un mensaje al reconectar | `Mensaje.IdCliente` (Guid del navegador) impide duplicarlo (I-C5). |
| El proceso diario de recordatorios se ejecuta dos veces | `Plazo.RecordatoriosEnviados` impide un segundo recordatorio para la misma antelación (I-P2). |
| Se reintenta una operación que ya quedó registrada | La `ClaveDeIdempotencia` de `EntradaDeBitacora` evita un registro duplicado (I-B4). |
| Consultas pesadas en horario pico (consolidado, exportaciones) | Se leen de proyecciones separadas y las exportaciones van en segundo plano; no compiten con las operaciones transaccionales (RN-23, I-E1). |

## Concurrencia optimista (EF Core)

`Consulta`, `Plazo`, `PoliticaDeComunicacion`, `ConsentimientoDePresentacion` y `ExportacionParaAuditoria` tienen una propiedad `Version` configurada como token de concurrencia. Un `DbUpdateConcurrencyException` se traduce a un reintento acotado o a un resultado de negocio ("la consulta cambió, recargue"). `RegistroDeBitacora` no lo necesita porque nunca se modifica.

## Publicación de eventos y outbox

1. Los agregados acumulan sus eventos de dominio; no los publican.
2. El caso de uso guarda el agregado, llama `IBitacora.Registrar` y escribe los eventos de integración en la tabla *outbox* **en la misma transacción**.
3. Un trabajo en segundo plano los envía **después del commit** y los marca como enviados.
4. La bitácora **no** depende de esta entrega.

## Proyecciones

Las proyecciones (institucional, impacto por donante, indicadores del Área 7) se actualizan por eventos con segundos de retraso. Por eso muestran su `FechaDeActualizacion` y **nunca** se usan para decidir una operación transaccional.
