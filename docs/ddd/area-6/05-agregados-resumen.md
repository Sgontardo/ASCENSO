# 05 · Agregados: resumen

| Agregado | BC | Raíz | Entidades internas | Clave / unicidad | Invariantes | HU |
|---|---|---|---|---|---|---|
| Notificación | Comunicaciones | `Notificacion` | `Entrega` | Única por `(EventoOrigenId, DestinatarioId, TipoDeNotificacion)` | I-N1 a I-N5 | HU-62, HU-64 |
| Plantilla de notificación | Comunicaciones | `PlantillaDeNotificacion` | — | Por `TipoDeNotificacion` y `Canal` | Cada tipo tiene plantilla de Correo y Plataforma | HU-62 |
| Política de comunicación | Comunicaciones | `PoliticaDeComunicacion` | — | `ProgramaId` | Antelaciones válidas, Correo no desactivable | HU-63, HU-66 |
| Plazo | Comunicaciones | `Plazo` | — | Uno abierto por `(referencia, tipo)` | I-P1 a I-P5 | HU-63, HU-64 |
| Consulta | Comunicaciones | `Consulta` | `Mensaje` | `ConsultaId` | I-C1 a I-C6 | HU-65, HU-66 |
| Consentimiento de presentación | Reportería | `ConsentimientoDePresentacion` | — (historial como VO) | Único por `BecaId` | I-CO1 a I-CO6 | HU-67 |
| Reporte de impacto | Reportería | `ReporteDeImpacto` | — | `ReporteDeImpactoId` | I-RI1 a I-RI6 | HU-68 |
| Programación de reporte de impacto | Reportería | `ProgramacionDeReporteDeImpacto` | — | Una activa por donante y conjunto de programas | — | HU-68 FA-5 |
| Exportación de reporte | Reportería | `ExportacionDeReporte` | — | `ExportacionId` | — | HU-69 FA-1 |
| Registro de bitácora | Auditoría (núcleo compartido) | `RegistroDeBitacora` | — | `Secuencia` monótona sin huecos | I-B1 a I-B5 | HU-70 |
| Exportación para auditoría | Auditoría | `ExportacionParaAuditoria` | — | `ExportacionId` | I-E1 a I-E5 | HU-72 |

Además hay **proyecciones** (modelos de lectura, no agregados): `ProyeccionInstitucional` (HU-69), `ProyeccionDeImpactoPorDonante` (HU-68) y la `ProyeccionDeIndicadores` del Área 7 (HU-80), que se alimenta con la misma técnica.

## Por qué estos límites

**`Notificacion` es por destinatario y por hito, no por evento.** Un mismo evento (por ejemplo, `BecaRevocada`) avisa a varias personas con textos distintos; cada aviso tiene su propio estado de envío y lectura. Agruparlos obligaría a bloquear a todos para registrar la lectura de uno.

**`Plazo` es un agregado propio y no una consulta a otras áreas.** Se abre y se cumple **por eventos**, así Comunicaciones sabe si la tarea ya se hizo sin leer las bases de las Áreas 1–5 (D-A6-05).

**`PoliticaDeComunicacion` es de Comunicaciones y no del programa.** El Coordinador la cambia desde el Área 6 (HU-63 FA-2); el Área 3 solo puede fijar valores iniciales (D-A6-04).

**`Consulta` contiene sus `Mensaje`.** Las reglas (Cerrada no admite mensajes, reabrir al escribir, no duplicar por `IdCliente`) se cumplen sobre la conversación completa.

**`ConsentimientoDePresentacion` es por beca.** Una persona con dos becas en distintos programas puede decidir distinto para cada donante (D-A6-06).

**`ReporteDeImpacto` no se modifica.** Si se necesita otro, se genera uno nuevo (I-RI4): lo enviado a un donante es evidencia.

**Cada `RegistroDeBitacora` es su propio agregado inmutable.** No tiene métodos de modificación; el encadenamiento con el anterior lo hace el `SelladorDeBitacora`, no el registro.

## Referencias entre agregados

Solo por identidad: `Notificacion` y `Plazo` guardan `Destinatario` (con `PersonaId` o `UsuarioId`); `Consulta` y `Plazo` guardan `ReferenciaDeExpediente` (tipo + id); `ConsentimientoDePresentacion` guarda `BecaId`; `ReporteDeImpacto` guarda `DonanteId` y `ProgramaId`; `RegistroDeBitacora` guarda `EntidadAfectada`. Nunca por objeto.

## Alternativas descartadas

| Alternativa | Motivo del descarte |
|---|---|
| Bitácora alimentada por eventos asíncronos | Puede perder registros; HU-70 FA-1 exige que la decisión no se confirme si el registro falla (D-A6-02) |
| Consulta diaria a cada área para saber qué recordar | Acopla Comunicaciones a las bases de otras áreas (D-A6-05) |
| Un solo contexto para toda el Área 6 | Mezclaría la bitácora inmutable con la mensajería en tiempo real (D-A6-01) |
| Consentimiento por persona | No permite decidir distinto para cada donante (D-A6-06) |
