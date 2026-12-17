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

En la rama revisada se encontró un manejador de liberación por `BecaRevocada` y una proyección de historial por `BecaConcluida`. Verificar o incorporar la liberación por conclusión antes del retiro en Programas.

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
