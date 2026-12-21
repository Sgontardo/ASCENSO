# 15 · Decisiones y supuestos

## Supuestos heredados del PRD y de las HU

| # | Supuesto | Fuente |
|---|---|---|
| H1 | La evaluación de mérito sigue siendo humana; la permanencia solo propone suspensión o revocación. | PRD (supuestos), RD-19 |
| H2 | Las universidades aliadas comparten información académica; el mecanismo (manual o automatizado) no está definido. | PRD (supuestos) |
| H3 | Una beca `Otorgada` puede revocarse (compromiso nunca entregado, información falsa). | RD-15 |
| H4 | Una beca `Renovada` que se suspende vuelve a `Activa` al reactivarse. | RD-16 |
| H5 | Concluida y Revocada son finales; continuar exige postular de nuevo. | PRD, RN-19 |

## Decisiones nuevas (a confirmar)

| # | Decisión | Alternativa | Impacto |
|---|---|---|---|
| 1 | Gestión de la Beca ejecuta los comandos legales de HU-45 a HU-48. Desembolsos aplica los efectos sobre pagos. | — | Acordado en el plan |
| 2 | **Orden de severidad:** `Revocación > Suspensión > Llamado de atención`. El PRD solo lo declara en HU-54. | — | Bajo |
| 3 | **Contrato de configuración del programa con el Área 3.** `IConfiguracionDelPrograma` expone: condiciones de permanencia y consecuencias, mínimo de renovación, ventana, duración, pausa máxima, compromiso exigido y excepción de conclusión. Hay que acordar nombres y firmas con quien modele HU-27. | — | **Alto. Confirmar con el responsable del Área 3.** |
| 4 | Reserva previa por HTTP a Programas y compensación idempotente. Programas controla disponibilidad, cupo y presupuesto. | — | Acordado. Detalles en D6 y D12 |
| 5 | Persistencia por servicio. Los cambios legales se publican con outbox. Desembolsos consulta previamente el estado y concilia pagos posteriores al cambio. | — | Acordado |
| 6 | **Una sola suspensión `Vigente` por beca.** Se deriva de que solo se suspende desde `Activa`/`Renovada`; los documentos no la enuncian. | — | Bajo |
| 7 | **Plazo de gracia de 5 días** antes de cancelar desembolsos al concluir (HU-58 FA-4): política de `Application`, parametrizable, no invariante de dominio; la gracia aplica **solo si hay desembolsos `Programado`s** en el periodo (verificada mediante `IConsultaDeDesembolsosPendientes`). | Concluir siempre al fin del periodo sin consultar desembolsos | Medio. **[CONFIRMAR contrato con el Área 4.]** |
| 8 | **Conflicto de interés** verificado en `Application` por `IConflictoDeInteresPort`; el agregado recibe un actor ya autorizado. Depende del registro de conflictos (RF-39, Área 7). | Verificarlo dentro del agregado | Medio |
| 9 | **Mecanismo de intercambio con universidades.** Se modela el automatizado (API simulada en Postman) y se mantiene la vía manual del becario (HU-51) como respaldo. | Solo vía manual | Bajo |
| 10 | **Shared Kernel alineado al código real de `Ascenso.Desembolsos`.** `Dinero` y `PeriodoAcademico` se toman con la misma definición de `Ascenso.Desembolsos.Domain.Comun`. `ComprobanteOtp` en `Desembolsos` exige `Huella` (`Exigir(operacion, actorId, huella)`); `ContextoDeDecision` aún no existe en `Desembolsos` y aquí se mantiene como VO propio del contexto (o alineado al registro de actor/justificación en la UoW). | Duplicar con firmas incompatibles | Medio |
| 11 | **Hora del servidor y zona horaria** fijadas por configuración y accedidas por `IReloj` (ventanas, fechas límite, inicio de pausas). | — | Bajo |
| 12 | **Lista de espera:** `BecaRevocada` propone al siguiente solo si la lista del ciclo de origen sigue vigente; la consume el Área 2 (HU-24). | — | Bajo |
| 13 | La aceptación y la aprobación del compromiso originan el otorgamiento y la activación dentro del contexto. La oferta local aporta la universidad. | — | D1 y D12 |
| 14 | Si el compromiso es opcional, la aceptación otorga y activa inmediatamente. | — | Criterio de HU-51 |
| 15 | La activación inicial cuenta como primer periodo cubierto. | — | Criterio de HU-51 e INV-BEC-14 |
| 16 | Se propone iniciar la reserva por HTTP al solicitar en HU-56 y reutilizarla o reintentarla en HU-57. La solicitud se conserva aunque falte monto o presupuesto. La aprobación exige reserva confirmada. | — | D6 |
| 17 | **Emisor de `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`** (#20): Área 3 o Área 7 (calendario académico, RF-38). **Nota de cruce:** `area-6/15` espera estos eventos desde el Área 5; hay que cerrar quién los origina (D2). | Procesos programados propios en Área 5 | Medio. **[CONFIRMAR en cruce con Áreas 3, 6 y 7 (D2).]** |
| 18 | Lecturas de estado para pagos y detalle de beca. Las rutas de `/api/seguimiento/becas` son el contrato de los adaptadores actuales y se validan en la transición. | — | D13 |
| 19 | **Rechazo de renovación no concluye de inmediato.** `INV-BEC-09` y `CA-57.2` prevalecen sobre la redacción del flujo de HU-57: rechazar libera la reserva y deja la beca encaminada a `Concluida`, ejecutándose la conclusión al terminar el periodo (HU-58). | Concluir la beca en el instante del rechazo | Medio |

## Puntos abiertos derivados de los changes (`hu51`–`hu61`)

| # | Punto abierto | Change(s) | Con quién confirmar |
|---|---|---|---|
| D1 | Leer la universidad desde la oferta local. Acordar la traducción de `periodoAcademicoId` a `AAAA-N` y el tratamiento de datos históricos incompletos. | HU-35, HU-51 | Identidad |
| D2 | Confirmar si Programas o Administración emite `PeriodoDeReporteAbierto` con el contrato de HU-51 descrito abajo. Acordar aparte `VentanaDeRenovacionAbierta` y alinear `area-6/15`, que espera estos eventos desde Área 5. | `hu51`, `hu56` | Área 3 / Área 6 / Área 7 |
| D3 | Fuente y contrato HTTP de la fecha de fin de periodo ("al terminar el periodo") en `Ascenso.Calendario` (`IConsultaDePeriodos`). | `hu52`, `hu58` | Área 7 |
| D4 | Origen de la consecuencia por reporte no entregado (`PlazosDelPrograma` en Área 3 hoy solo tiene `DiasParaReporteAcademico`, sin consecuencia). | `hu53` | Área 3 / Profesor |
| D5 | Confirmar la consulta interna de configuración académica de HU-51 descrita abajo, protegida con `Integracion`. El GET existente `/api/programas/{id}/configuracion` exige `RequiereCoordinador2FA` y omite la escala universitaria. Para renovación siguen pendientes `DuracionEnPeriodos` y el costo siguiente. | `hu51`, `hu54`, `hu56`, `hu58`, `hu59` | Área 3 |
| D6 | Precisar el momento del primer intento HTTP de renovación, el reintento en HU-57, la liberación al rechazar y las claves para distinguir un nuevo intento de una llamada cuyo resultado se desconoce. | HU-56, HU-57 | Programas |
| D7 | Contrato definitivo del servicio OTP (`api/identidad/otp/emitir` y `validar` con `huella` propuestos por Área 4) y claims `becarioId`, `personaId` en Keycloak. | `hu55`, todas | Área 4 / Área 7 |
| D8 | Acordar con Reportería la consulta consolidada por `becaId`, su autorización y la deduplicación de hitos locales. | HU-61 | Reportería |
| D9 | Fecha de revisión por defecto de una suspensión por incumplimiento (`hu55`); si un reporte certificado de universidad sin condiciones propias del programa se considera "completo" para evaluar o espera confirmación (`hu52`). | `hu52`, `hu55` | Profesor |
| D10 | La activación cuenta como primer periodo cubierto. | HU-51 | Resuelto por el spec vigente |
| D11 | Acordar quién detecta el vencimiento de la revisión, escala a Dirección y solicita el envío a Comunicaciones. Gestión de la Beca cambia la fecha. | HU-46 | Desembolsos y Comunicaciones |
| D12 | Acordar la vinculación de la reserva a `becaId`, su recuperación ante fallos parciales, la coordinación de la escritura local y la liberación de las reservas que correspondan al revocar o concluir. | HU-33 a HU-35, HU-48, HU-55, HU-58 | Programas |
| D13 | Confirmar prefijo API, aliases, nombre de base y esquema. Validar las lecturas de pagos, no doble beneficio, enlaces anteriores y cambio de productor de eventos antes de conmutar. | HU-02, HU-34 a HU-39, HU-42 y HU-43 | Postulaciones, Desembolsos y Web |
| D14 | Acordar la consulta de pagos programados. HU-58 difiere la conclusión si falla la consulta. HU-60 muestra la bandeja con el detalle financiero temporalmente indisponible. | HU-58 y HU-60 | Desembolsos |

### HU-48 · Revocación directa (A1/A2, D7 y D12)

El Coordinador solicita el código en `POST /api/seguimiento/becas/{becaId}/revocar/otp` con causa y motivo. Confirma en `POST /api/seguimiento/becas/{becaId}/revocar` añadiendo `codigoOtp`. Ambas rutas requieren JWT, segundo factor, alcance por programa y ausencia de conflicto sobre la persona mediante `RevocarBecas`. La huella vincula operación, actor, beca, versión, programa, persona, causa y motivo normalizado. Identidad registra cada intento en una transacción independiente. El bloqueo local protege la segunda comprobación de la huella y `Beca.Revocar`, reutilizable por HU-55.

Una beca Otorgada sin activar tiene versión financiera 1. Solo se deduce esa base para una fila histórica Otorgada de versión 1. `BecaRevocada` incluye el predecesor financiero y el instante de la decisión. Programas cierra las reservas iniciales y de renovación por revocación o conclusión y conserva el historial del compromiso pendiente. La réplica terminal impide nuevas cargas y alertas de vencimiento. Los importes liberados se consultan en los movimientos de Programas.

## Contratos pendientes de HU-51

Área 5 implementa su parte de los siguientes contratos propuestos. Las contrapartes todavía deben confirmarlos e implementarlos. Los identificadores de los ejemplos son ilustrativos.

### D5 · Consulta de Programas (Área 3)

`GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica` en `AREA3_PROGRAMAS_URL`. Ambos parámetros son UUID de la beca. La cuenta de servicio usa un JWT Bearer de Keycloak con política `Integracion`. Se espera HTTP 200 con este objeto JSON directo.

```json
{
  "escalaMinima": 0,
  "escalaMaxima": 20,
  "coordinadorId": "11111111-1111-1111-1111-111111111111",
  "condiciones": [
    {"nombre": "Horas", "tipoDeDato": 1, "obligatoria": true, "esPromedioMinimo": false}
  ]
}
```

La escala es decimal y el máximo debe superar al mínimo. El coordinador es el usuario responsable del programa, con UUID no vacío. El arreglo admite cero condiciones. Cada nombre es único y se compara respetando mayúsculas. Los códigos numéricos de `tipoDeDato` son 1 para número, 2 para sí/no, 3 para archivo y 4 para texto. Las condiciones de promedio mínimo no requieren un segundo valor del becario.

### Avisos de Comunicaciones (Área 6A)

Registrar ambas entradas en `CatalogoDeNotificaciones`. Área 5 envía cada evento por `POST /internos/eventos` con el sobre común. Deduplicar por `eventoId` en los reintentos.

| Tipo | Destinatario | Aviso |
|---|---|---|
| `ReporteAcademicoRecibido` | `Becario(becarioId)` | Confirmar recepción de la versión entregada. |
| `ReporteAcademicoTardio` | `Usuario(coordinadorId)` | Alertar por la primera entrega fuera de plazo. |

Ejemplo de recepción tardía. El aviso al coordinador utiliza el mismo contenido con `tipo` igual a `ReporteAcademicoTardio` y un `eventoId` diferente. En ambos envíos a Comunicaciones se omite `promedio`.

```json
{
  "eventoId": "22222222-2222-2222-2222-222222222222",
  "tipo": "ReporteAcademicoRecibido",
  "origen": "Ascenso.GestionDeBecas",
  "ocurridoEn": "2027-02-16T14:30:00Z",
  "correlacion": "33333333-3333-3333-3333-333333333333",
  "contenido": {
    "becaId": "33333333-3333-3333-3333-333333333333",
    "becarioId": "44444444-4444-4444-4444-444444444444",
    "personaId": "55555555-5555-5555-5555-555555555555",
    "programaId": "66666666-6666-6666-6666-666666666666",
    "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
    "periodo": "2026-2",
    "reporteId": "88888888-8888-8888-8888-888888888888",
    "version": 1,
    "origen": "Becario",
    "escalaMaxima": 20,
    "entregaTardia": true,
    "coordinadorId": "11111111-1111-1111-1111-111111111111",
    "fechaLimiteDeEntrega": "2027-02-15",
    "instante": "2027-02-16T14:30:00Z"
  }
}
```

El origen del contenido puede ser `Becario` o `Universidad`. Las correcciones conservan la marca de tardanza original y solo generan el evento de recepción.

### D2 · Apertura desde Programas o Administración (Áreas 3 y 7)

Falta acordar un único emisor. Área 5 recibe el sobre por `POST /internos/eventos` con política `Integracion`. El origen de este ejemplo es provisional.

```json
{
  "eventoId": "99999999-9999-9999-9999-999999999999",
  "tipo": "PeriodoDeReporteAbierto",
  "origen": "Ascenso.Administracion",
  "ocurridoEn": "2027-02-01T12:00:00Z",
  "correlacion": "apertura-2026-2",
  "contenido": {
    "periodoAcademicoId": "77777777-7777-7777-7777-777777777777",
    "periodo": "2026-2",
    "fechaLimiteDeEntrega": "2027-02-15",
    "programaId": "66666666-6666-6666-6666-666666666666"
  }
}
```

El UUID del periodo debe corresponder al código del calendario. La fecha límite es inclusiva en la zona horaria de la Fundación. Si se omite `programaId` o vale `null`, la apertura es global. Si los plazos varían, emitir una apertura por programa con su propio UUID de evento. Reutilizar el mismo `eventoId` al reintentar. Un seguimiento ya abierto conserva su fecha límite.

## HU-52 · Certificación universitaria

### D2 y D3 · Apertura y calendario

La consulta parte de un seguimiento abierto por HU-51. Se supone que el emisor de `PeriodoDeReporteAbierto` espera al fin académico. Falta confirmar emisor y fecha con Áreas 3 y 7. El adaptador de calendario actual solo consume el código. Se mantiene la población de becas activas, renovadas y suspendidas del periodo. Queda pendiente la cobertura histórica de becas que ya cambiaron de periodo.

### D5 · Autorización del intercambio

Área 3 debe ampliar la configuración académica de HU-51 con dos booleanos, `intercambioDeDatosHabilitado` y `convenioVigente`. Ambos deben ser verdaderos. Se mantiene la entrega manual sin intercambio. La habilitación requiere el contrato de configuración pendiente, las condiciones tipadas, la escala y el coordinador.

Para las simulaciones se consulta la identificación documental con el contrato existente `POST /internos/otorgamiento/programas/{programaId}/datos-compromiso` a partir de postulante y postulación de la oferta. Confirmar con Programas el uso para seguimiento y con cada universidad el formato. Una identificación ausente o el marcador «—» impiden consultar. Un carnet requiere un contrato adicional.

### D9 · Completitud e historial

El certificado universitario prevalece y conserva la declaración anterior. Las condiciones obligatorias ausentes dejan el reporte en `Pendiente`. HU-51 permite completar las pendientes. La evaluación queda fuera de HU-52. Renovación conserva la referencia, versión, promedio y escala originales. El campo opcional `estadoMatricula` diferencia Inscrito, NoInscrito y Retirado. Un booleano falso legado exige aclaración. Si falta la apertura o D5, el PUT conserva el certificado para renovación y el proceso habilitado reconcilia la proyección posteriormente.

### Proveedores simulados y operación

Configurar las claves de .env.example solo en el entorno. Los dos proveedores usan POST HTTPS y Bearer. Ambos devuelven universidadId, periodo AAAA-N, version positiva, referencia y valores opcionales como diccionario de cadenas. A recibe identificacion y periodo y devuelve identificacion, promedio sobre 10, aprobadas, reprobadas y estadoMatricula. B recibe student.document y periodo y devuelve student.document, academic.average sobre 20, subjects.passed, subjects.failed y enrollment.status (active, inactive o withdrawn). HTTP 404 significa estudiante desconocido. La consulta de matrícula reutiliza el contrato completo. Las respuestas inválidas se restringen a revisión interna. Acordar acceso y plazo de conservación antes de usar datos reales.

Activar Hangfire y GESTION_BECAS_CONSULTAS__HABILITADO. Por defecto el trabajo revisa pendientes cada minuto y utiliza tres intentos totales (inicial y dos reintentos), separados al menos cinco minutos, con timeout de diez segundos. La fecha diaria usa Fundacion__ZonaHoraria o America/Caracas. Una reserva interrumpida vence a los cinco minutos. Revisar incidencias de configuración antes de reintentar.

### Áreas 6A y 6B

Comunicaciones debe incorporar ReporteAcademicoCertificadoPorUniversidad para la persona becaria con pendientes, DiscrepanciaDeReporteDetectada, RetiroUniversitarioInformado, BecarioNoReconocidoPorUniversidad y DatosAcademicosInvalidosRecibidos para el coordinador y ConsultaAUniversidadFallida para coordinador y Dirección. El contenido incluye becaId, becarioId, personaId, programaId, universidadId, periodoAcademicoId, periodo, coordinadorId, instante, origen y pendientes. Los avisos excluyen promedio, documento y respuesta cruda. Faltan plantillas y resolución de destinatarios. Sin destino los mensajes esperan sin consumir intentos. Revisar manualmente mensajes universitarios con diez intentos sin entrega.

Reportería recibe RegistroDeBitacora y la proyección del certificado completo mediante ReporteAcademicoRecibido. Confirmar deduplicación por beca y periodo frente a entregas anteriores. El historial local y la auditoría se confirman antes del envío.

## HU-53 · Alertas de reporte académico vencido

### Calendario y operación (D2 y D3)

La apertura de HU-51 acredita la cobertura del periodo y conserva el límite inclusivo. Con el intervalo de siete días los avisos corresponden a D+1, D+8 y D+15. Si hay una interrupción se registra como máximo un aviso por beca, periodo y día local. Se cuenta desde el último aviso registrado. Una certificación pendiente exige completar las condiciones. Recibido o Evaluado detienen el proceso y se vuelven a comprobar antes del despacho. Si hay un certificado más reciente sin proyectar se espera la reconciliación de HU-52.

Para PausaSolicitada, confirmar con Calendario que el GET de periodo devuelve id, fechaInicio y fechaFin (fechas ISO inclusivas). Se compara SuspendidaEn en la zona de la Fundación y FinDePausa con el periodo completo. Si faltan datos se pospone el caso y se registra una incidencia. HU-60 deberá aportar las pausas históricas una vez que dejen de figurar como vigentes.

El trabajo gestion-becas-alertar-reportes-no-entregados se activa con GESTION_BECAS_ALERTAS_REPORTE__HABILITADO=true. En ese grupo CRON usa por defecto 0 8 * * *, INTERVALO_DIAS usa 7 y TAMANO_LOTE usa 100. Se aplica Fundacion__ZonaHoraria (America/Caracas por defecto). URL_BASE_BECAS debe apuntar a la ruta de detalle sin el identificador. Confirmar con el equipo la ruta relativa provisional /becas/{becaId}. No hay endpoint operativo adicional.

### Programas (D4 y D5)

Solicitar en la configuración académica de HU-51 el campo opcional consecuenciaPorReporteNoEntregado con el nombre LlamadoDeAtencion, Suspension o Revocacion. Otros valores se consideran ausentes. El tercer aviso origina una única propuesta Pendiente, sin cambiar la beca. Si falta D4 se informa a Dirección y se recupera la propuesta en una ejecución posterior mientras continúe el atraso. Si falla D5 se conserva el aviso al becario, se informa a Dirección y los resúmenes esperan la resolución de coordinadorId. HU-55 definirá el efecto de las decisiones sobre las alertas. HU-54 podrá asociar propuestas a evaluaciones por origen e identificador.

### Comunicaciones y Reportería

Acordar con 6A plantillas y destinatarios para POST /internos/eventos. ReporteAcademicoNoEntregado identifica beca, becario, persona, programa, periodo, límite, atraso, número, instante y acción requerida. ResumenDeReportesAcademicosNoEntregados agrupa por coordinadorId y día con enlaces a las becas. ConsecuenciaPorReporteNoEntregadoPropuesta incluye propuestaId, consecuencia y enlace. ConfiguracionDeReporteAcademicoFaltante se dirige a Dirección por seguimiento y causa. Se omiten notas, documentos y respuestas universitarias. Deduplicar por eventoId. Sin destino no se consumen intentos. Revisar manualmente los mensajes de 6A con diez intentos fallidos.

El historial local se consulta por beca y periodo en avisos_de_reporte. El evento, la bitácora inmutable de Sistema y los mensajes salientes se confirman juntos. Reportería recibe RegistroDeBitacora con el identificador de seguimiento, programa, beca, periodo, número, días de atraso e instante.

## HU-54 · Evaluación de permanencia

### D5 · Contrato por confirmar con Programas

El GET interno de HU-51 conserva la identidad de servicio y los campos de HU-52 y HU-53. En cada condición se admiten minimo y maximo numéricos inclusivos, valorEsperado booleano (por defecto verdadero), consecuencia y campoAcademico. Se esperan los nombres LlamadoDeAtencion, Suspension y Revocacion. Un nombre de consecuencia desconocido o ausente se trata como falta de configuración. La consecuencia por reporte no entregado es independiente.

Se propone campoAcademico con Promedio, Aprobadas, Reprobadas o Valores. También se reconocen MateriasAprobadas y MateriasReprobadas. Los campos base no se vuelven a pedir en el formulario. Para Valores se usa el nombre exacto de la condición. Acordar umbrales de promedio sobre 20. El reporte se normaliza desde su propia escala. En archivos y texto se evalúa presencia y se conserva ese resultado sin copiar el documento ni el texto.

Con configuración legada sin criterios, campo desconocido o rangos numéricos incompletos o incoherentes, el reporte queda Recibido. No hay reproceso masivo en la migración. Queda por acordar la recuperación de esos reportes cuando D5 esté completo. Si se puede evaluar y falta una consecuencia entre los incumplimientos, se registra incidencia en PermanenciaIncumplida y se selecciona la más severa disponible. Sin consecuencias válidas no se aplica sanción.

### Vigencia, corrección y consulta

Cada versión completa evaluable se evalúa al recibirla dentro de la transacción. El historial por reporte conserva sus reglas. Una certificación posterior prevalece y cierra como NoAplicable la propuesta Pendiente de la evaluación sustituida, incluso si el nuevo certificado necesita datos adicionales. La nueva evaluación espera a que se complete. Se conserva el llamado histórico. Una propuesta decidida impide el reemplazo automático. Las propuestas ReporteNoEntregado siguen independientes. La corrección de una declaración manual por el Coordinador del programa queda en dominio y aplicación, sin endpoint de escritura.

Mientras se resuelve D13 se usa GET /api/seguimiento/mi-beca/permanencia/{periodo} con política Becario y becaId opcional, obligatorio ante varias coincidencias. Se consulta solo la evaluación vigente del titular. Los valores obtenidos se muestran aquí y quedan en auditoría local.

### Comunicaciones y Reportería

Acordar con 6A las plantillas y destinatarios de PermanenciaCumplida, PermanenciaIncumplida y LlamadoDeAtencionRegistrado en POST /internos/eventos. Deduplicar por eventoId. El contenido identifica beca, becario, persona, programa, periodo, coordinador, reporte, evaluación, propuesta, consecuencia e instante. Incluye condiciones con nombre y esperado, sin obtenido. avisarBecario evita duplicar el aviso del llamado y avisarCoordinador identifica propuestas e incidencias. La discrepancia se advierte mediante DiscrepanciaDeReporteDetectada de HU-52. Sin destino se espera. Tras diez intentos fallidos de envío a 6A se requiere revisión operativa.

6B recibe RegistroDeBitacora con registroId del evento, actor Sistema, acción, seguimiento, programa, beca, periodo, evaluación, reporte, nombres de condiciones incumplidas, consecuencia, incidencia e instante. Confirmar el consumo de esos campos con Reportería. La bitácora inmutable, la evaluación y los mensajes se confirman juntos antes del envío.

## HU-58 · Conclusión de becas

### Ventana, periodo y concurrencia

La ventana de HU-56 corresponde al siguiente periodo. La marca guarda ese destino y se elimina al aprobar la renovación. Los pagos, el avance y los eventos de cierre corresponden al periodo vigente de la beca. Hangfire ejecuta `ConclusionDeBecas:CronCierre` (00:05) y `CronFin` (00:30) en `Fundacion:ZonaHoraria` (America/Caracas por defecto). Calendario proporciona `fechaFin` mediante GET /api/calendario/periodos/{id}. El último día es inclusivo. Una respuesta sin fecha o con otro ID difiere la conclusión.

Se consultan lotes ordenados por ID y se revalida bajo bloqueo de la beca. Cada cambio confirma avance, bitácora y outbox en una transacción. La clave de avance es (beca, periodo, proceso, día). La marca y los hitos Gracia y Suspendida impiden repetir avisos entre días. Un fallo externo deja la beca reevaluable. La aprobación cambia el periodo. Un rechazo posterior al fin se procesa en la siguiente corrida.

### Excepción y D13

POST /api/seguimiento/becas/{becaId}/solicitud-tardia recibe `plazo` (instante ISO 8601 con zona) y `justificacion`. Se exige Coordinador con segundo factor, asignación vigente coincidente en D5 y contexto de renovación y marca para el siguiente periodo. Solo la autorización concedida bloquea la conclusión hasta el límite inclusive. Vencida sin solicitud vuelve a ser candidata sin repetir la marca. Una solicitud PendienteDeEvaluacion siempre impide concluir.

### Contratos pendientes

- **D14 · Desembolsos.** Se propone GET /internos/becas/{becaId}/periodos/{periodoAcademicoId}/desembolsos-programados con JWT de integración de Gestión de Becas. Respuesta 200 con `{ "becaId": "<uuid>", "periodoAcademicoId": "<uuid>", "hayProgramados": true }`. Debe incluir reprogramaciones del periodo de origen. La consulta pública por fecha y programa carece de periodo. Hasta acordar el contrato el adaptador devuelve indisponible. Un fallo, respuesta ambigua o ID distinto difiere incluso tras vencer la gracia. El primer positivo inicia `ConclusionDeBecas:DiasDeGracia` (5 días calendario). Un negativo posterior permite concluir de inmediato. Con pagos todavía programados se concluye al alcanzar el día límite.
- **D5 · Programas.** GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica con credenciales de servicio `GESTION_BECAS_CONFIGURACION_ACADEMICA`. Agregar al DTO académico los datos de renovación con `excepcionAConclusionAutomatica` booleano en la raíz, procedente de `Renovacion.ExcepcionAConclusionAutomatica`, y conservar `coordinadorId` UUID. Ausencia o null significa desconocido y difiere la marca y la autorización. El valor false permite marcar e impide autorizar.
- **6A · Comunicaciones.** POST /internos/eventos con el sobre común, deduplicado por eventoId. `RenovacionNoSolicitada` avisa a personaId de la conclusión prevista. `SolicitudTardiaAutorizada` comunica el plazo al titular resuelto por becaId. `BecaConcluida` comunica causa y fecha al titular. `AvisoDeConclusion` lleva `aviso`, `becaId`, `programaId`, `periodoAcademicoId`, `coordinadorId` nullable, `rol`, `excepcionAConclusionAutomatica` nullable, `dia`, `vence` nullable e `instante`. Cierre solicita consolidar la lista por Coordinador, programa, periodo y día e indicar si admite excepción. Suspendida solicita resolución al Coordinador (resolver por programa si falta el ID). Gracia avisa al AdministradorFinanciero del vencimiento. Quedan pendientes el catálogo, la resolución de destinatarios y la consolidación en 6A.
- **D12 y Área 4.** Programas identifica reservas por becaId e instante. Desembolsos exige causa textual y versionFinancieraAnterior positiva coincidente con su proyección. El valor proviene de la versión financiera previa del agregado. La entrega usa el mismo eventoId en cada reintento. Antes de conmutar verificar con los receptores reales la cancelación, el saldo liberado y el cupo. El Área 5 no efectúa estas operaciones por HTTP síncrono.

## HU-59 · Solicitud de pausa

### Duración, titularidad y ciclo de vida

En /api/seguimiento/mi-beca/pausas se exige la política Becario y se selecciona por personaId del JWT. GET y POST admiten becaId y lo exigen si hay varias coincidencias. DELETE /{solicitudId} resuelve también la titularidad. Cada solicitud abarca ambos extremos, con fin posterior al inicio y sin fechas pasadas de inicio. Se acumulan todas las aprobadas contiguas antes y después. Un día sin pausa separa cadenas. No se admite solapamiento.

Se valida de nuevo bajo bloqueo de la beca y un índice único parcial protege la única Pendiente por beca. El retiro conserva el archivo. Una solicitud no modifica el estado, los pagos ni las alertas de HU-53. No bloquea HU-58. Si la beca termina, se conserva el antecedente y no se permite retirarlo. HU-60 decide y aplica las pausas.

### Contratos pendientes y avisos

- **D5 · Programas.** GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica con JWT de servicio GESTION_BECAS_CONFIGURACION_ACADEMICA. Añadir en la raíz del DTO académico `duracionMaximaDePausaEnDias` (entero positivo de PlazosDelPrograma.DuracionMaximaDePausaEnDias) y conservar `coordinadorId` (UUID no vacío). No utilizar el endpoint humano del Coordinador. Ausencia, null, valor inválido o fallo de consulta impiden solicitar (503). GET mantiene el historial con maximoDisponible falso. DELETE no consulta D5.
- **6A · Comunicaciones.** POST /internos/eventos con sobre de Ascenso.GestionDeBecas. Pendiente incorporar al catálogo PausaSolicitada y SolicitudDePausaRetirada. Ambos llevan solicitudId, becaId, becarioId, personaId, programaId, coordinadorId e instante. El primero añade inicio, fin y urgente. Confirmar al titular y avisar al Coordinador, deduplicando por eventoId y destinatario. La diferencia entre inicio y día local de registro debe ser menor que Pausas:DiasDeAntelacionUrgente (3 por defecto, 0 desactiva). No se requiere un trabajo periódico nuevo.
- **6B · Reportería.** RegistroDeBitacora viaja por el outbox con registroId igual a eventoId, actor Becario, entidad Beca, programa, solicitud, estado y fechas originales. Se excluyen motivo médico, documento y referencias privadas. El envío posterior al commit admite reintentos.

### Justificante y compensación

Un archivo PDF, JPEG o PNG de hasta 10 MiB, con extensión, MIME y firma válidos. El servidor genera la ruta privada bajo becas/{becaId}/periodos/{periodoId}/pausas/{solicitudId}/. Se sube antes del bloqueo y se compensa ante fallos previos al commit. Si se pierde la confirmación del commit se conserva el objeto para evitar romper referencias confirmadas. Los fallos de eliminación y resultados inciertos requieren reconciliación con la base de datos antes de eliminar objetos.

## HU-60 · Evaluación de la pausa

- **D13 y RN-02.** Bajo /api/seguimiento/pausas, la bandeja, el justificante y ambas decisiones requieren Coordinador con OTP e identidad válida. Área 7 decide el alcance vigente por programa y persona con EvaluarPausas y se verifica el conflicto declarado mediante PersonaId. El coordinador registrado al solicitar no concede acceso. Las lecturas protegidas usan Cache-Control no-store. Solo se descarga el archivo de solicitudes pendientes.
- **Decisión.** Solo se evalúan pendientes de becas Activa o Renovada. Una pendiente de una beca finalizada queda como antecedente sin posibilidad de aprobar, rechazar ni retirar. Se conserva el máximo aplicado al solicitar. El fin debe ser posterior al día local para aprobar. Si el inicio ya llegó, la suspensión se confirma con la aprobación o se revierte la operación completa. No hay efecto retroactivo.
- **Aplicación.** Hangfire busca a las 00:01 de la Fundación aprobadas con inicio alcanzado. Se bloquea la beca y se confirma por solicitud. Se reutiliza la clave única de eventos procesados con el identificador de solicitud y el manejador InicioDePausa:yyyyMMdd. AplicadaEn o NoAplicableEn evitan repeticiones posteriores. FA-3 o plazo vencido mantienen Aprobada, registran causa y encolan PausaNoAplicada al coordinador que decidió. Los fallos técnicos permiten reintentar.
- **Ciclo de vida.** BecaSuspendida lleva PausaSolicitada, fin como revisión definida, versión de estado y versión financiera anterior. Solo Área 4 detiene pagos. La pausa no genera incumplimiento ni libera presupuesto. HU-58 trata la beca como suspendida y HU-47 exige matrícula para reactivarla. HU-53 considera la cobertura histórica desde el día local de aplicación hasta el menor entre el fin y el día anterior a la reactivación.
- **D14 pendiente con Área 4.** HayProgramados(beca, periodo) devuelve verdadero, falso o null. La bandeja distingue hayProgramados de detalleFinancieroDisponible. El adaptador actual indica indisponibilidad. Falta acordar fechas, importes e identificadores de pagos afectados por el intervalo, incluidas reprogramaciones. Un positivo del periodo no permite deducir ese listado.
- **6A pendiente.** Incorporar al catálogo de Comunicaciones PausaAprobada (fechas e instrucciones de regreso al Becario), PausaRechazada (motivo de rechazo al Becario) y PausaNoAplicada (causa al Coordinador). Recibir por /internos/eventos y deduplicar por eventoId y destinatario. El aviso financiero sigue el flujo de BecaSuspendida. Los reintentos del outbox son posteriores al commit.
- **RN-03 y 6B.** El motivo original permanece en la solicitud y lecturas autorizadas. BecaSuspendida y PausaAprobada usan «Pausa solicitada aprobada». RegistroDeBitacora conserva actor, acción, fechas, identificación y justificación operativa o de rechazo, sin documento ni ruta. La ejecución diferida se identifica como Sistema.

## HU-61 · Línea de tiempo de la beca

- **D13 y solo lectura.** Bajo `/api/seguimiento`, el titular lista sus becas en `/mi-beca` y consulta `/mi-beca/linea-de-tiempo`. El personal utiliza `/becas/{becaId}/linea-de-tiempo`. El detalle se incluye en cada hito. El controlador deshabilita la caché. La consulta no escribe en bitácora ni outbox. El titular se identifica por `sub` y `persona_id`. Sin ID se elige la única beca, se exige selección con 400 si hay varias y se devuelve 404 si no hay ninguna. El listado vacío devuelve 200. Un ID ajeno o inexistente recibe el mismo 403.
- **Área 7.** Coordinador, AdministradorFinanciero y Direccion requieren OTP y contexto vigente de `GET /internos/autorizacion/contexto/{usuarioId}`. Validar identidad, actividad, alcance y conflictos. `Todos` permite una lista de programas vacía. La lista vacía por sí sola no concede acceso. Con alcance limitado se comprueba programa o asignación alternativa explícita. Un conflicto prevalece sobre cualquier alcance. Si falla la verificación, responder 503 sin exponer hitos. El financiero accede a esta lectura funcional por rol y contexto. Queda pendiente acordar el permiso específico con Administración, pues el rol carece de ConsultarBitacora.
- **D8 pendiente con Reportería.** Propuesta M2M de `GET /internos/becas/{becaId}/linea-de-tiempo` para pagos, carta y compromiso externos. Acordar formato, identidad original y señal de completitud. Sin configuración o respuesta fiable, conservar los hitos disponibles y devolver 200 con `vistaParcial` y aviso funcional. Desactivar redirecciones automáticas para Área 7 y D8.
- **Correlación.** Usar el índice `ix_bitacora_agregado_id_ocurrido_en_evento_id` y relacionar beca, seguimientos, compromisos y oferta inequívoca. Aislar tablas opcionales de Otorgamiento. Deduplicar por registroId o eventoId original dando prioridad local. Orden cronológico estable. Resolver periodos solo con evidencia histórica. Calcular el próximo paso antes de filtrar, considerando entrega y aprobación del compromiso. Para una beca activa recién otorgada con D8 parcial indicar «Verificar los datos de pago».
- **Privacidad.** Proyectar campos permitidos por tipo. Omitir actor y rol administrativos, justificación interna e incidencias técnicas para el titular. Ningún rol recibe JSON crudo, datos bancarios sensibles, motivo médico privado ni rutas de Firebase. Cada ruta de línea de tiempo admite la descarga autenticada bajo `/{eventoId}/documentos/{documentoId}` con ID opaco, versión exacta y nueva autorización. Los justificantes médicos se restringen al titular y al Coordinador autorizado. La matriz completa figura en la decisión 4 del diseño de HU-61.
