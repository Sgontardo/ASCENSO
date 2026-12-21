# HU-61 · Consultar la línea de tiempo de la beca

## Alcance

RF-28 y RN-03. Consulta CQRS de solo lectura en Gestión de Becas. No se cargan agregados para escritura ni se generan eventos, bitácora, notificaciones o mensajes de outbox. La consolidación pertenece a Reportería. Quedan fuera las pantallas y los cambios en otros servicios.

## 1. Fuentes y correlación

Tras autorizar, `ConsultarLineaDeTiempo` combina dos adaptadores de `IFuenteDeLineaDeTiempo`.

- **Local.** Proyecciones EF sin seguimiento. Buscar en `bitacora.agregado_id` la beca, los IDs de `seguimientos_academicos` vinculados por `beca_id`, los compromisos de `compromisos_del_becario` y la oferta inequívocamente asociada. Restringir los tipos por agregado y descartar datos contradictorios. Aislar la consulta opcional de Otorgamiento para admitir instalaciones de primera etapa sin esas tablas. No relacionar ofertas por mera coincidencia de persona.
- **D8 pendiente.** Se propone `GET /internos/becas/{becaId}/linea-de-tiempo` con credenciales M2M para desembolsos, carta y compromiso externos. La búsqueda administrativa por entidad no cubre D8. Verificar beca, identidad original y completitud de la respuesta. Sin configuración, ante errores HTTP, timeout, respuesta inválida o incompleta, devolver 200 con los hitos disponibles, `vistaParcial = true` y el aviso «Algunos acontecimientos de la beca no están disponibles temporalmente». Propagar la cancelación del solicitante. Si falla la fuente local indispensable, responder 503.
- Configurar `AllowAutoRedirect = false` en todos los clientes HTTP nuevos, incluidos D8 y Área 7. No reenviar tokens personales a Reportería ni seguir redirecciones.

Deduplicar por `registroId` original o `eventoId` original, con preferencia local. El ID del sobre y el ID de fila no acreditan identidad del evento. No fusionar por fecha y tipo. Ordenar por `ocurrido_en` ascendente, respetando causalidad conocida en empates y usando el identificador como desempate estable.

Aplicar los filtros combinables `tipo` (nombre canónico) y `periodo` (código académico). Resolver el periodo por datos del evento o relaciones históricas fiables con seguimiento, solicitud o renovación. Sin evidencia, dejarlo desconocido y excluirlo del filtro por periodo. Nunca completar con el periodo actual por defecto.

## 2. Detalle y confidencialidad

El servidor asigna `NivelDeDetalle` según la ruta y la identidad. Cada hito incluye el detalle autorizado. Proyectar por lista permitida de campos y tipo de evento, con textos funcionales seguros. Ningún rol recibe JSON crudo, rutas de almacenamiento, motivo médico privado ni datos bancarios sensibles, incluso en texto libre, campos anidados o errores. Sustituir textos no confiables por descripciones controladas.

- `Becario` ve fecha, acontecimiento, periodo conocido, motivo comunicable y acción esperada. Omitir actor y rol administrativos, justificación interna e incidencias técnicas. Para reactivación sin motivo público, describir la verificación de matrícula.
- `Fundacion` puede ver además actor, rol y justificación permitida. Restringir incidencias técnicas a este nivel. Para tipos desconocidos, omitirlos del titular y mostrar como máximo una descripción genérica al personal.

## 3. Autorización

- Titular por `sub` válido del JWT y `becas.persona_id`, con la política actual `Becario`. La ruta del titular nunca eleva el detalle aunque el token tenga otros roles.
- Fundación requiere `Coordinador`, `AdministradorFinanciero` o `Direccion`, segundo factor `amr=otp` y contexto vigente de `GET /internos/autorizacion/contexto/{usuarioId}` con los roles autenticados. Verificar identidad, actividad y alcance. `Todos` admite programas vacíos. Con alcance limitado exigir el programa asignado o una asignación alternativa explícita para esa persona. El conflicto declarado prevalece incluso con alcance global. No inferir alcance global de una lista vacía.
- La lectura funcional del financiero se autoriza por rol y contexto. Queda pendiente un permiso específico de Área 7. No sustituirlo por permisos de operación de pagos.
- Sin autenticación devolver 401. Usar 403 uniforme para ID ajeno, inexistente o acceso denegado. Si el contexto necesario no puede verificarse, cerrar el acceso con 503. Usar `ResultadoHttp.De(...)` y no consultar hitos ni documentos antes de autorizar.

## 4. API y documentos

Prefijo D13 `/api/seguimiento`. Aplicar `[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]` a `LineaDeTiempoController`.

| GET | Acceso |
|---|---|
| `/mi-beca` | Becario, incluidas becas finalizadas. Sin becas, 200 con colección vacía |
| `/mi-beca/linea-de-tiempo?becaId=&tipo=&periodo=` | Becario |
| `/becas/{becaId}/linea-de-tiempo?tipo=&periodo=` | Fundación |
| `/mi-beca/linea-de-tiempo/{eventoId}/documentos/{documentoId}?becaId=` | Becario |
| `/becas/{becaId}/linea-de-tiempo/{eventoId}/documentos/{documentoId}` | Fundación |

Al omitir la beca en una consulta del titular que requiere selección, elegir la única propia, devolver 400 si hay varias y 404 si no tiene ninguna. Para ID explícito aplicar el 403 uniforme.

Las descargas autenticadas usan IDs opacos y `Cache-Control: no-store`. Revalidar alcance, vínculo beca–evento–documento y versión exacta en cada acceso. Resolver la referencia en el servidor. No aceptar rutas del cliente ni sustituir un adjunto histórico por la última versión. Omitir enlaces sin referencia autorizable.

| Documento | Titular | Coordinador autorizado | Administrador financiero | Dirección |
|---|---|---|---|---|
| Constancia académica o compromiso | Sí | Sí | No | Solo con autorización documental |
| Carta | Sí | Sí | Según contrato | Según contrato |
| Justificante de pausa | Sí | Sí | No | No |

Ante falta de contrato o permiso documental, denegar por defecto. Conservar las reglas de evaluación de HU-60 en su propio endpoint.

## 5. Próximo paso

Calcular `proximoPaso` sobre el historial combinado antes de filtrar. Solo corresponde a la etapa inicial. Si está Otorgada y exige compromiso, indicar «Entregar el compromiso» o «Esperar la revisión del compromiso» si ya se entregó. Si está Activa sin actividad posterior, indicar «Verificar los datos de pago» con vista parcial o «Registrar datos de pago» si se confirma que faltan. Omitir si ya se registraron, hay actividad posterior o la beca está suspendida o finalizada.

## Migración

Crear únicamente `ix_bitacora_agregado_id_ocurrido_en_evento_id` en `bitacora (agregado_id, ocurrido_en, evento_id)`. Conservar los índices existentes. La reversión elimina solo el índice nuevo.
