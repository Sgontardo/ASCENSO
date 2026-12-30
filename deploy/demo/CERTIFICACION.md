# Certificación manual de ASCENSO con datos de prueba

La [matriz de certificación](MATRIZ-CERTIFICACION.md) enlaza las 80 HU con sus RF y con casos positivos, negativos y excepcionales. Usar esta guía para preparar las entradas y registrar la evidencia de cada flujo. La verificación del sembrado acredita precondiciones y vínculos entre registros. La aprobación de una HU requiere ejecutar la operación descrita en su criterio de aceptación.

## Preparar sin perder el trabajo

1. Arrancar Docker Desktop y `docker compose up -d`. Si aún no se aprovisionó, seguir [README.md](README.md) y preparar la demo base. No borrar volúmenes ni repetir aprovisionamiento si ya está hecho.
2. Desde la raíz, definir el programa principal ya aprovisionado si no se conserva la variable. Para la demo estándar:

```powershell
$env:KEYCLOAK_DEMO_PROGRAMAS = '8a2c5d10-3b4e-4f61-8c70-00000000c0a1'
./deploy/demo/sembrar-certificacion.ps1 -DemoLocal -Lote 1 -Integral -WhatIf
./deploy/demo/sembrar-certificacion.ps1 -DemoLocal -Lote 1 -Integral
./deploy/demo/sembrar-certificacion.ps1 -DemoLocal -Lote 1 -Integral -Verificar
./deploy/demo/generar-documentos-prueba-area1.ps1
```

3. Usar las cuentas originales de la demo. Entrar como `postulante.demo` para consultar sus expedientes, como `becario.demo` para probar acceso a expedientes ajenos y como `coordinador.demo` para revisar el programa **Demo A1 L01 - ...**. El coordinador y los dos evaluadores demo reciben alcance adicional sobre los programas reservados que les corresponden. Cerrar sesión y volver a autenticar si es necesario.

4. Los documentos se generan en `out/documentos-prueba-area1`. Incluyen PDF v1/v2, identificación, referencia, PNG/JPG, TXT y archivo mayor de 5 MB, además de compromiso y reporte ficticios. Usar únicamente datos de prueba.

### Casos temporizados (activar únicamente estando listo)

```powershell
./deploy/demo/sembrar-certificacion.ps1 -DemoLocal -Lote 1 -Integral -Temporizados
./deploy/demo/sembrar-certificacion.ps1 -DemoLocal -Lote 1 -Integral -Temporizados -Verificar
```

El caso de apertura abre a los 2 minutos y cierra a los 5. Cierre automático incluye un expediente recibido y un borrador de control. Comprobar que queden En verificación y Sin efecto, respectivamente. Fin de subsanación vence a los 5 minutos. El obligatorio rechazado debe quedar No elegible y ambos controles En evaluación. A4/A5 agregan la revisión vencida, el seguimiento con 15 días de atraso y una entrada distinta para entregar tarde. Esperar el intervalo de cada planificador. Para volver a probar con plazos nuevos, usar otro lote del 1 al 99. Repetir el mismo lote conserva fechas, estados y vínculos ya sembrados.

## Área 1 — matriz de trabajo

Todos los nombres llevan prefijo Demo A1 L01. Los controles sintéticos se inspeccionan como coordinador; no son credenciales con sesión. Los expedientes propios se consultan en Mis postulaciones.

| HU | Entrada preparada | Qué demostrar realmente / brechas |
|---|---|---|
| 01 | Perfil de postulante.demo y catálogo existente | Consultar y actualizar el perfil. Comprobar que la postulación enviada conserva la copia de los datos que tenía al enviarse. Para probar el alta inicial y sus validaciones, usar `PerfilApiTests` en PostgreSQL desechable. |
| 02 | Envio y archivos + programa base HU02; Acumulacion permitida | Postulante sin beca: crea. Becario con beca vigente: bloqueo sin acumulación; en Acumulacion permitida prueba Regla A con cobertura parcial. Dos coberturas completas y beca en periodo distinto requieren fixtures específicos adicionales. |
| 03 | Publicacion, Programa no vigente, Convocatoria futura, Apertura automatica | Publicación correcta; fechas desordenadas/pasadas, cupo cero/excedido, constancia obligatoria, duplicados, superposición; inmutabilidad tras apertura y alcance. Editar ciclo programado solo si existe la ruta implementada. |
| 04 | Envio y archivos, Convocatoria futura, Revision, visitante y postulante.demo | Como visitante, comprobar listado, orden, detalle y requisitos. Como postulante.demo, comprobar el indicador de elegibilidad. La sesión sin perfil y el listado vacío requieren un entorno aislado. |
| 05 | Envio y archivos, Convocatoria futura y Cierre automatico | Iniciar borrador, salir y recuperar, no duplicar, bloquear envío incompleto, enviar dejando opcional vacío, número y fecha, rechazar después de cierre. |
| 06 | Envio y archivos y archivos ficticios | PDF/PNG/JPG, formato no permitido, mayor a 5 MB, versión v1/v2, contador y descarga del archivo realmente cargado. |
| 07 | Cierre automatico | Esperar cierre real, recibido pasa a verificación; borrador a Sin efecto. Repetir planificador no debe repetir transición/aviso. |
| 08 | Revision, Opcional rechazado, Subsanacion | Aprobar/rechazar, exigir motivo, historial, revisión de opcional y alcance. Para revisar el contenido real, cargar archivos nuevos en un expediente que luego pase a revisión. |
| 09 | Subsanacion (rechazada obligatoria), Opcional rechazado | Sustituir rechazo dentro del plazo, conservar historial y nueva versión pendiente; negar fuera del plazo y documento no rechazado. |
| 10 | Fin de subsanacion | Vencimiento real: rechazo obligatorio -> No elegible; todo obligatorio aprobado -> En evaluación aunque opcional rechazado. |
| 11 | Anular y reabrir, Anular a evaluacion | Justificación, plazo nuevo futuro y segunda decisión antes de ranking; dos destinos independientes. Ranking emitido y conflicto real requieren preparación adicional coordinada con A2/A7. |
| 12 | Expedientes de postulante.demo en estado Recibida, En verificación, No elegible y En evaluación | Con postulante.demo, ver cronología, estados, motivos y notificaciones. Con becario.demo, comprobar que el expediente del otro titular queda fuera de su alcance. |
| 13 | Retiro, Retiro en verificacion, Retiro no permitido | Retirar Recibida y En verificación; cancelar confirmación; intentar en En evaluación; comprobar irreversibilidad y auditoría. Concurrencia requiere coordinar con cierre automático. |

## Resto de áreas — catálogo de puntos de partida

Leyenda: **Nuevo** = ampliación de esta tarea; **Base** = semilla previa del proyecto; **Manual** = requiere una transición o preparación adicional. No equivale a criterio aprobado. Los datos de áreas 4–7 están en sus respectivas herramientas; no resembrar a ciegas después de cambiar estados.

| HU | Punto de partida / prueba a preparar |
|---|---|
| 14 | Nuevo: Demo A2 L01 - Comite y rubrica sin comité. Conformarlo con evaluadores demo. |
| 15 | Nuevo: mismo programa/ciclo, sin rúbrica; configurar pesos y criterios. |
| 16 | Nuevo: cuatro expedientes En evaluación para asignar después de comité/rúbrica. |
| 17 | Nuevo: Conflicto y reasignacion con asignaciones pendientes a los dos evaluadores demo. |
| 18 | Nuevo: Conflicto y reasignacion para enviar notas después de declarar la situación. |
| 19 | Nuevo: Cierre, ranking y espera tiene ocho evaluaciones enviadas. Usar Conflicto y reasignacion para verificar el bloqueo por pendientes. |
| 20 | Nuevo: Cierre, ranking y espera permite cerrar, consolidar y emitir. Ranking base para lectura. |
| 21 | Nuevo: Discrepancia y desempate. Para umbral 20, enviar calificaciones 9/10 y 5/10 en todos los criterios del mismo expediente. Comparar con 9/10 y 7/10 en otro expediente. |
| 22 | Base: resolver discrepancia por jefatura, comprobar justificación. |
| 23 | Base: ranking/casos límite; Manual: reproducir empate y resolución con notas elegidas. |
| 24 | Base: dos entradas de lista de espera; observar promoción al liberar cupo. |
| 25 | Base: lista de espera, Manual: acreditar vencimiento o cierre. |
| 26 | Manual: registrar un programa nuevo; donante base disponible. |
| 27 | Manual: configurar programa recién registrado. |
| 28 | Nuevo: Aprobar configuracion y Devolver configuracion, programas separados pendientes de aprobación. |
| 29 | Base: donante y aporte; añadir otro/ajustar según HU. |
| 30 | Base: universidad, convenio y carrera; Manual: registrar otra y probar vencimiento. |
| 31 | Base: costo matrícula; probar modificación por periodo. |
| 32 | Nuevo: Demo A3 L01 - Presupuesto sin reservas y principal con reservas. |
| 33 | Nuevo: presupuesto libre; Manual: iniciar reserva real mediante oferta elegible. |
| 34 | Base: ranking y oferta emitida; generar oferta a un candidato elegible si corresponde. |
| 35 | Base: oferta emitida a candidato sintético; acceso de titular puede requerir nueva oferta a cuenta real. |
| 36 | Base: oferta emitida; Manual: ventana corta de expiración mediante flujo real. |
| 37 | Base: becario y compromiso; Manual: subir PDF firmado ficticio en caso habilitado. |
| 38 | Base: compromiso En revisión. |
| 39 | Base: historial de beca activa y ofertas. |
| 40 | Base: cuenta de pago protegida; registro inicial requiere becario sin datos de pago. |
| 41 | Base: cuenta de pago que termina en 4501; modificar con OTP real. |
| 42 | Nuevo: beca activa sin calendario del periodo. |
| 43 | Nuevo: cuota programada de ayer y cuota futura del mismo calendario. Confirmar el pago de ayer con OTP. |
| 44 | Nuevo: beca con cuotas Programado, Fallido y Devuelto. Resolver o reprogramar según el estado de origen. |
| 45 | Nuevo: beca para suspensión, con una cuota pagada y otra programada. |
| 46 | Nuevo con `-Temporizados`: revisión vencida, beca separada de HU47. Esperar aviso real. |
| 47 | Nuevo: beca suspendida con constancia `CERT-L01-HU47` (ajustar al lote). |
| 48 | Nuevo: beca activa cancelable con OTP, cuota pagada y programada. Para probar liberación financiera, usar una beca otorgada con reserva real. |
| 49 | Nuevo: calendarios de becario.demo en distintos estados. |
| 50 | Base: programa principal con pagos en distintos estados. |
| 51 | Nuevo: seguimiento con límite a 15 días y, con `-Temporizados`, otro con límite vencido para entrega tardía. |
| 52 | Base: universidad y registro certificado; Manual: llamada/evento real de integración. |
| 53 | Nuevo con `-Temporizados`: seguimiento sin reporte con límite de hace 15 días. Para contar las tres notificaciones reales, ejecutar cada iteración del planificador en sus fechas con una beca de prueba. |
| 54 | Base: reporte certificado de suspendida; Manual: evaluar condiciones y escenarios alternativos. |
| 55 | Manual: evaluación de incumplimiento y consecuencia con beca de prueba independiente. |
| 56 | Nuevo: beca con periodos disponibles y control independiente con duración cumplida. La ventana se abre mediante el flujo del calendario. |
| 57 | Manual: solicitud HU56 previa; evaluar aprobar/rechazar. |
| 58 | Nuevo: beca con los cuatro periodos cubiertos. Ejecutar el cierre del periodo conforme a la política del entorno dedicado. |
| 59 | Nuevo: beca activa para solicitar pausa con el justificante de prueba. |
| 60 | Nuevo: dos solicitudes pendientes en becas independientes para aprobar o rechazar. Para acreditar lectura del justificante, usar una solicitud creada al cargar el archivo en HU59. |
| 61 | Base: historial de otorgamiento, activación y suspensión. |
| 62 | Base: bandeja con notificaciones leídas/no leídas; activar hitos reales para comprobar entrega. |
| 63 | Base: política de antelaciones; Manual: evento futuro elegible y planificador. |
| 64 | Base: comité; Manual: asignaciones y plazos para disparar aviso. |
| 65 | Base: consulta abierta y expediente conocido; Nuevo: consultas independientes. |
| 66 | Nuevo: cuatro consultas con prefijo QA L01 asociadas al expediente propio Revisión. Usar la antigua para seguimiento y la cerrada para el control de envío. |
| 67 | Nuevo: consentimiento otorgado en una beca del lote. Retirarlo en ella y usar una beca recién otorgada para comprobar el estado inicial sin consentimiento. |
| 68 | Base: proyecciones de donante, aportes y becas; generar reporte respetando consentimiento. |
| 69 | Base: proyecciones institucionales de postulaciones, becas y desembolsos. |
| 70 | Base: bitácora reservada; realizar operación real para demostrar captura. |
| 71 | Base: registros de bitácora para consultar/filtrar. |
| 72 | Base: proyecciones y bitácora; exportar y comprobar anonimización/permisos. |
| 73 | El alta y la verificación del correo requieren una cuenta nueva. Probar este flujo en un entorno aislado cuando se quiera conservar solo las cuentas originales en la demo. |
| 74 | Base: usuario interno con TOTP; entrar realmente. |
| 75 | Base: usuarios internos; crear/modificar uno propio de certificación. |
| 76 | Base: tipos de usuario y permisos; crear tipo de prueba, no modificar los tipos base. |
| 77 | Usar postulante.demo y becario.demo para comprobar titularidad de expedientes. Usar los roles internos originales para comprobar permisos de operación y alcance de programa. |
| 78 | Base: periodo Actual y Futuro; cambiar solo en entorno separado para no romper pruebas de otras áreas. |
| 79 | Manual: declarar conflicto con persona de un caso QA; comprobar restricción real, no sobre expediente compartido. |
| 80 | Base: proyecciones de indicadores; comprobar filtros y consistencia con datos de origen. |

### Semillas base restantes
Si la demo base ya está aprovisionada, verificar antes de cargar; el verificador original exige estados iniciales y puede señalar cambios efectuados en pruebas anteriores. No resetea nada. Para A6/A7, volver a sembrar agrega las cuatro consultas QA sin restablecer las originales:

```powershell
./deploy/demo/sembrar-areas6-7-demo.ps1 -DemoLocal
./deploy/demo/sembrar-areas6-7-demo.ps1 -DemoLocal -Verificar
```

Áreas 4/5: utilizar el directorio de claves existente de Desembolsos (no regenerar), según README.
```powershell
./deploy/demo/sembrar-areas4-5-demo.ps1 -DemoLocal -RutaClaves $rutaClaves
./deploy/demo/sembrar-areas4-5-demo.ps1 -DemoLocal -RutaClaves $rutaClaves -Verificar
```

### Límites
Los documentos precargados usan referencias simuladas de la semilla base. Para la descarga/persistencia real, subir los archivos suministrados en la interfaz con el almacenamiento configurado. Las semillas no emiten eventos históricos retroactivamente; comprobar la transición real para demostrar auditoría, email/SMS, OTP y contratos inter-áreas. El lote crea aportes ficticios independientes: puede aumentar los conteos de la demo, no cambia configuraciones compartidas. No ejecutar contra datos productivos. 

## Pruebas de integración

Ejecutar `./deploy/demo/sembrar-certificacion.ps1 -Aislado` para probar las herramientas contra PostgreSQL desechable. Se ejercitan migraciones, segunda carga, dos lotes, preservación de estados y relaciones. Para los flujos de extremo a extremo, usar el selector impreso por el lanzador para localizar los registros y capturar evidencia del origen y de cada consumidor.

| Flujo | Preparación y operación real | Evidencia y control |
|---|---|---|
| E2E-01 Postulación → Evaluación → Otorgamiento | Envio y archivos para enviar y verificar. Usar Comite y rubrica para recorrer asignación y evaluación, o Cierre, ranking y espera para probar cierre y emisión. Para el recorrido continuo, trabajar sobre el expediente que se envió en el flujo. | El mismo expediente pasa la revisión y aparece en Evaluación. El ranking emitido habilita oferta, reserva y carta. Un expediente sin requisitos obligatorios queda fuera. |
| E2E-02 Otorgamiento → Gestión de Becas → Desembolsos | Emitir una oferta nueva, aceptarla como titular y revisar el compromiso si aplica. Programar y pagar una cuota con OTP. | Coinciden beca, programa y periodo en los servicios. Antes de activar, programar debe rechazarse. La confirmación válida registra un solo pago y alimenta el reporte financiero. |
| E2E-03 Suspensión → Desembolsos → Reactivación | Usar la beca HU45 del lote. Suspenderla con fecha de revisión. Usar HU47 como prueba independiente de la reactivación con certificado existente o conseguir una constancia válida para la misma beca suspendida en el primer paso. | La cuota programada se detiene, el pago anterior se conserva y no se libera presupuesto por suspender. Revisar correlación y una sola aplicación al reintentar el evento. |
| E2E-04 Revocación → Desembolsos → Fondos y espera | Partir de E2E-02 para comprobar la reserva real. Conservar una cuota pagada y otra pendiente. Revocar con OTP válido. | Las cuotas pendientes se cancelan. El importe ya pagado queda en el historial. Se libera el remanente de la reserva y se propone el siguiente candidato si aplica. OTP incorrecto conserva todos los estados. |
| E2E-05 Universidad → Seguimiento → Permanencia y avisos | En la beca HU51–55, entregar reporte y recibir luego el reporte certificado por el flujo de universidad. Usar otra beca con límite vencido como control. | Conservar ambas fuentes y comprobar cuál queda vigente. Verificar evaluación y cese de avisos para el reporte recibido. La indisponibilidad de la universidad mantiene el caso pendiente sin inventar la certificación. |
| E2E-06 Renovación o pausa → Gestión y pagos | Usar la beca HU56 con ventana abierta por el calendario, y las dos solicitudes HU60 del lote para aprobar y rechazar por separado. | La renovación aprobada utiliza una reserva real y habilita el nuevo periodo. La pausa programada surte efecto en la fecha de inicio. Rechazo y solicitud incompleta dejan el estado y las cuotas según el criterio correspondiente. |
| E2E-07 Comunicaciones → Expediente → Bitácora | Usar el expediente Revisión del lote con postulante.demo. Abrir y responder una consulta nueva, verificar la bandeja y consultar bitácora. | Coinciden expediente, programa, titular e identificadores de mensajes. Becario.demo no puede acceder a la consulta del otro titular. Reintentar un envío idempotente conserva un solo mensaje. |
| E2E-08 Consentimiento → Reporte y exportación | Retirar el consentimiento de la beca HU67 del lote como becario.demo. Generar el reporte con el rol correspondiente y usar los filtros de reporte y auditoría. | El reporte posterior respeta los permisos y el consentimiento vigente. La exportación protege los datos personales y las operaciones autorizadas conservan evidencia. |

Como apoyo adicional, el [libro de certificación existente](excel/ASCENSO-Certificacion-80-HU.xlsx) incluye sus propios guiones de operación. Usar los identificadores del lanzador para sustituir referencias fijas de la demo base cuando se pruebe por lote.
