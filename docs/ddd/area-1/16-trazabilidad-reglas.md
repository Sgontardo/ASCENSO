# 16 – Trazabilidad de reglas

| Regla | Descripción | Garantía en el modelo |
|---|---|---|
| RN-01 | No dos coberturas completas vigentes | `PoliticaDobleBeneficio` (Regla B) |
| RN-02 | Conflicto de interés excluye | `ConflictoInteresPort` en HU-08, HU-11 |
| RN-03 | Bitácora inmutable | Eventos a bitácora append-only |
| RN-13 | Archivos en Firebase | `AlmacenArchivos` |
| RN-14 | Fechas límite no se extienden | `CicloPostulacion` inmutable si Abierto; subsanación fija |
| RN-15 | Sin obligatorio no pasa a evaluación | `enviar`, `resolverCompletitud` |
| RN-16 | Rechazo con motivo y reemplazo antes del límite | `rechazarDocumento`, `reemplazarDocumento` |
| RN-26 | Un estado, sin saltos | Máquina de estados de `Postulacion` |
| RD-01 | PDF/JPG/PNG y tamaño | `ValidadorArchivo` |
| RD-02 | Una postulación vigente por ciclo | Índice único + fábrica |
| RD-03 | Copia del perfil al enviar | `CopiaPerfil` |
| RD-04 | Ciclo Abierto inmutable | `CicloPostulacion.modificar` |
| RD-05 | Definición de beca vigente | `BecasVigentesPort` |
| RD-101 | Un perfil por cuenta con correo verificado | Índice único `CuentaId` + política `Postulante` (`email_verified`) |
| RD-102 | Identificación única normalizada | `Identificacion` + índice único `(tipo, numero_normalizado)` |
| RD-103 | Confidencialidad de datos socioeconómicos | `ObtenerPerfil` + cifrado en reposo + exclusión en logs/eventos |
| RD-104 | Evento de actualización sin valores sensibles ni evento vacío | `Postulante.Actualizar` |
| RD-105 | Universidad aliada vigente y carrera elegible | `ValidadorDeElegibilidadAcademica` + `IConvenios` |
| RD-106 | Dos coberturas completas vigentes bloquean el inicio, incluso en periodos distintos | `PoliticaDobleBeneficio`, regla B |
| RD-107 | El inicio falla si no hay datos confiables para decidir | `VerificadorDeDobleBeneficio`, 503 sin asiento de bloqueo |
| RD-108 | La regla B tiene prioridad sobre la regla A | Orden de evaluación en `PoliticaDobleBeneficio` |
| RD-109 | Apertura inmediata con hora del servidor | `VentanaCiclo.Crear` + `IReloj` |
| RD-110 | Ventanas [apertura, cierre) sin superposición por programa | Consulta de ventanas y restricción PostgreSQL `EXCLUDE` |
| RD-111 | Un documento por tipo y constancia académica obligatoria | `CicloPostulacion` |
| RD-112 | Cupo dentro del disponible al publicar o editar | `Cupo.Crear` + `IProgramasParaCiclos` |
| RD-113 | Admisión por ventana con la hora del servidor | `VentanaCiclo.AdmiteEnvio` |
| RD-114 | Promedio opcional entre 0 y 20 e ingreso opcional mayor que cero | `CriteriosAdicionales.Crear` |
| RD-115 | Convocatorias de consulta pública. El perfil solo se compara para un postulante autenticado. | `ConsultarConvocatorias`, `IndicadorDeElegibilidad` y respuestas sin caché compartida |
| RD-116 | Una postulación vigente por postulante y ciclo | Índice único parcial `ux_postulaciones_vigente` y 409 con la postulación existente |
| RD-117 | Número único de recepción con secuencia anual | `NumeroPostulacion` y contador transaccional por año |
| RD-118 | Revalidar la elegibilidad al enviar | `Postulacion.ValidarEnvio` contra la copia aprobada del ciclo |
| RD-119 | Un solo envío y cambio a Recibida | Bloqueo de fila y registro atómico de número, copia y outbox |
| RD-120 | Firma, extensión y tipo MIME compatibles. Tamaño configurable | `ValidadorArchivo` |
| RD-121 | Una versión vigente y conservación de las anteriores | Confirmación transaccional e índice único parcial |
| RD-122 | La carga sin confirmar queda pendiente de limpieza | Reserva de ruta y limpieza programada después de 24 h |
| RD-123 | Descarga autorizada mediante enlace de cinco minutos | `GestionDeDocumentos` y firma de Storage |
| RD-124 | Procesar cada postulación del cierre una sola vez y poder reanudar el trabajo | Bloqueo de fila, transición por estado y transacción por postulación |
| RD-125 | Dejar sin efecto los borradores al cierre | `Postulacion.DejarSinEfecto` |
| RD-129 | Subsanar en plazo la versión vigente rechazada, sea obligatoria u opcional | `PoliticaDeCargaDocumental.ValidarSubsanacion` y confirmación bajo bloqueo de fila |
| RD-131 | Emitir un resumen único con el total de transiciones y distinguir un ciclo sin envíos | `CierreProcesado`, historial de estados y outbox |
| RD-136 | Conservar la postulación retirada y permitir otra si el ciclo admite envíos | Historial y filtro del índice único de postulaciones vigentes |
| RD-137 | El borrador abandonado queda Sin efecto al cierre | El retiro exige Recibida o En verificación |

## Criterios de aceptación clave (RF-01 / HU-01)
| CA | Dónde se cubre |
|---|---|
| CA-01.1–01.6 | `Postulante`, `PostulanteFactory`, `CopiaPerfil`, proyección por permiso |
| CA-02.1–02.6 | `PoliticaDobleBeneficio` (Suspendida cuenta; Concluida y Revocada no) |
| CA-03.1–03.9 | `CicloPostulacion`, `GestionDeCiclos`, `AbrirYCerrarCiclosJob` e `IProgramasParaCiclos` |
| CA-04.1–04.4 | `ConsultaDeConvocatorias`, `IndicadorDeElegibilidad` y páginas públicas de Web |
| CA-05.1–05.7 | `GestionDePostulaciones`, `Postulacion.Enviar`, `IReloj` y outbox |
| CA-06.1–06.6 | `ValidadorArchivo`, versiones, control de acceso |
| CA-07.1–07.5 | Proceso 1 (idempotente) |
| CA-08.1–08.6 | `aprobarDocumento`, `rechazarDocumento`, permisos |
| CA-09.1–09.5 | `reemplazarDocumento`, historial de versiones |
| CA-10.1–10.7 | Proceso 2, `PoliticaCompletitudDocumental` |
| CA-11.1–11.5, RD-132–RD-134 | `AnularNoElegible`, reserva por ciclo, proyección `rankings_emitidos`, reevaluación en la fecha propia y bitácora de solo inserción. |
| CA-12.1–12.5 | `EstadoPostulacionView` (sin puntuaciones ni evaluadores) |
| CA-13.1–13.5 | `Postulacion.Retirar`, confirmación bajo bloqueo de fila, bitácora e historial |
