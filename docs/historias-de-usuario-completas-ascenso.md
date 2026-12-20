# HISTORIAS DE USUARIO COMPLETAS ASCENSO

## HU-01: Registrar el perfil de postulante

- **RF:** RF-01
- **Prioridad:** Debe tener
- **Actor principal:** Postulante
- **Reglas:** RN-03, RD-03

Como Postulante, quiero registrar mi perfil con mi información personal, académica y socioeconómica, para poder postular a los programas de beca de la Fundación

**Requisito OpenSpec:** El sistema MUST registrar el perfil de un postulante solo con los campos mínimos completos, una universidad aliada con convenio vigente y una carrera elegible de ese convenio.

**Precondiciones:** el postulante tiene una cuenta de acceso con su correo verificado; existe al menos una universidad aliada con convenio vigente; existe un periodo académico actual.

### Flujo principal

1. El Postulante entra a Mi perfil y elige registrar su perfil.
2. El sistema muestra el formulario con los campos mínimos: identificación (tipo y número), datos de contacto (correo, teléfono, dirección), universidad aliada, carrera, periodo académico actual, condición académica (matriculado o admitido), ingreso familiar declarado y composición familiar.
3. El sistema ofrece en la lista de universidades solo las universidades aliadas con convenio vigente.
4. El Postulante selecciona su universidad aliada.
5. El sistema ofrece en la lista de carreras solo las carreras elegibles del convenio de esa universidad.
6. El Postulante completa los datos y presiona Guardar perfil.
7. El sistema valida que todos los campos mínimos estén completos, que el ingreso familiar sea mayor o igual a cero y que la composición familiar tenga al menos un integrante.
8. El sistema valida que la identificación no pertenezca a otro perfil.
9. El sistema registra el perfil, lo asocia a la cuenta y muestra que ya puede postular.
10. El sistema registra el evento PerfilDePostulanteRegistrado en la bitácora. Fin.

### Flujos alternos

- FA-1 Campos mínimos incompletos (paso 7): el sistema no guarda, señala cada campo faltante y conserva lo ya escrito. Retoma en el paso 6.
- FA-2 Datos socioeconómicos inválidos (paso 7): ingreso negativo o composición familiar sin integrantes. El sistema no guarda e indica el valor permitido. Retoma en el paso 6.
- FA-3 Identificación ya registrada (paso 8): el sistema no guarda e informa que ya existe un perfil con esa identificación, sin mostrar sus datos. Fin.
- FA-4 Universidad o carrera no disponible (pasos 3 y 5): el postulante no encuentra su universidad o su carrera. El sistema informa que solo pueden postular estudiantes de universidades aliadas en carreras de su convenio. Fin.
- FA-5 Actualizar el perfil: el Postulante modifica su perfil ya registrado; el sistema aplica las mismas validaciones (pasos 7 y 8), guarda los cambios y registra PerfilDePostulanteActualizado. Las postulaciones ya enviadas conservan los datos con que se enviaron (RD-03). Fin.

**Postcondiciones:** éxito → perfil registrado y habilitado para postular. Fallo → no se registra nada.

### Criterios de aceptación

- CA-01.1 Registro válido. Dado un postulante con cuenta verificada, cuando guarda su perfil con todos los campos mínimos, una universidad aliada con convenio vigente y una carrera elegible de ese convenio, entonces el perfil queda registrado y puede iniciar una postulación.
- CA-01.2 Campo mínimo faltante. Dado un perfil sin ingreso familiar declarado, cuando el postulante guarda, entonces el perfil no se registra y el campo se señala como obligatorio.
- CA-01.3 Solo universidades y carreras elegibles. Dada una universidad con convenio vencido, cuando el postulante abre la lista de universidades, entonces esa universidad no aparece; y dada una carrera fuera del convenio, no aparece en la lista de carreras.
- CA-01.4 Identificación única. Dado un perfil existente con la identificación V-12345678, cuando otro postulante intenta registrar esa misma identificación, entonces el registro se rechaza.
- CA-01.5 Confidencialidad. Dado un perfil registrado, cuando un usuario sin función de evaluación o decisión sobre sus postulaciones consulta el perfil, entonces no ve el ingreso familiar ni la composición familiar.
- CA-01.6 Copia al enviar. Dada una postulación Recibida, cuando el postulante cambia su carrera en el perfil, entonces la postulación conserva la carrera con que se envió.

**Bitácora:** PerfilDePostulanteRegistrado, PerfilDePostulanteActualizado (quién, cuándo, campos cambiados). **Notificación:** ninguna.

Nota de alcance: la condición "matriculado o admitido" del RF-01 se declara en el perfil y se respalda con un documento obligatorio de la convocatoria (constancia de inscripción o de admisión), que verifica el coordinador en HU-08.

## HU-02: Verificar el no doble beneficio al iniciar una postulación

- **RF:** RF-01
- **Prioridad:** Debe tener
- **Actor principal:** Sistema
- **Secundario:** Postulante
- **Disparador:** el postulante elige Postular en un ciclo Abierto (HU-05, paso 2)
- **Reglas:** RN-01, RD-05; la regla de acumulación del RF-01

Como Sistema, quiero verificar las becas vigentes del postulante cuando inicia una postulación, para impedir el doble beneficio que prohíbe la Fundación.

**Requisito OpenSpec:** El sistema MUST impedir iniciar una postulación cuando el postulante tiene una beca vigente en el mismo periodo académico y el programa destino no permite acumulación, y MUST impedirla siempre que resultaría en dos becas de cobertura completa vigentes.

Esta HU aplica dos reglas distintas del PRD:

- Regla A (RF-01): no se postula a un programa si ya se tiene una beca vigente en el mismo periodo académico, salvo que ese programa permita acumulación.
- Regla B (RN-01, regla transversal): nunca dos becas de cobertura completa vigentes a la vez, aunque el programa permita acumulación.

**Precondiciones:** el postulante tiene perfil registrado (HU-01); el ciclo destino está Abierto.

### Flujo principal

1. El Postulante elige Postular en la convocatoria.
2. El sistema consulta el historial de becas del postulante por su identificación, en todos los programas.
3. El sistema determina que no tiene ninguna beca vigente (RD-05) en el periodo académico del ciclo destino.
4. El sistema permite continuar con la creación de la postulación (HU-05, paso 3). Fin.

### Flujos alternos

- FA-1 Beca vigente y programa sin acumulación (paso 3): el sistema bloquea el inicio, muestra "Ya tienes una beca vigente en el periodo {periodo} en el programa {programa}; este programa no permite acumulación" y registra PostulacionBloqueadaPorDobleBeneficio. Fin.
- FA-2 Beca vigente y programa con acumulación (paso 3): si no se viola la Regla B, el sistema permite continuar y marca la postulación como con acumulación, indicando la beca vigente con la que se acumula. Retoma en el paso 4.
- FA-3 Dos coberturas completas (paso 3): el postulante tiene una beca vigente de cobertura completa y el programa destino es de cobertura completa. El sistema bloquea aunque el programa permita acumulación, muestra el motivo y registra PostulacionBloqueadaPorDobleBeneficio. Fin.

**Postcondiciones:** éxito → el postulante puede crear la postulación. Bloqueo → no se crea postulación y queda el intento en bitácora.

### Criterios de aceptación

- CA-02.1 Sin becas vigentes. Dado un postulante sin becas vigentes, cuando elige postular a un ciclo Abierto, entonces puede crear la postulación.
- CA-02.2 Mismo periodo sin acumulación. Dado un postulante con una beca Activa en el periodo 2026-1, cuando elige postular a un ciclo del periodo 2026-1 de un programa que no permite acumulación, entonces se bloquea y se informa el motivo.
- CA-02.3 Acumulación permitida. Dado un postulante con una beca parcial Activa en 2026-1, cuando postula en 2026-1 a un programa de cobertura parcial que permite acumulación, entonces puede continuar y la postulación queda marcada con acumulación.
- CA-02.4 Dos coberturas completas. Dado un postulante con una beca de cobertura completa Activa, cuando postula a un programa de cobertura completa que permite acumulación, entonces se bloquea.
- CA-02.5 Becas no vigentes no cuentan. Dado un postulante cuya única beca está Concluida o Revocada, cuando postula, entonces puede continuar.
- CA-02.6 Suspendida sí cuenta. Dado un postulante con una beca Suspendida en 2026-1, cuando postula en 2026-1 a un programa sin acumulación, entonces se bloquea.

**Bitácora:** PostulacionBloqueadaPorDobleBeneficio (postulante, programa destino, beca vigente que causó el bloqueo, regla aplicada). **Notificación:** ninguna; el mensaje se muestra en pantalla.

Nota: la Regla B se vuelve a verificar al emitir y al aceptar la oferta de beca (Área 3), porque entre la postulación y el otorgamiento el postulante puede recibir otra beca.

## HU-03: Publicar la convocatoria de un ciclo de postulación

- **RF:** RF-02
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Sistema (abre y cierra el ciclo a sus horas)
- **Reglas:** RN-14, RN-15, RD-04, RN-03; estados del programa (HU-28)

Como Coordinador de programa, quiero publicar la convocatoria de un ciclo de postulación de un programa vigente, con sus fechas, criterios de elegibilidad, documentos requeridos y cupo, para abrir la recepción de postulaciones del programa.

**Requisito OpenSpec:** El sistema MUST publicar un ciclo de postulación solo para un programa Vigente, con fechas coherentes, al menos un documento obligatorio y un cupo que no exceda el cupo disponible del programa. MUST abrir y cerrar el ciclo automáticamente en sus fechas.

**Precondiciones:**

- El Coordinador inició sesión con verificación en dos pasos y es el Coordinador responsable del programa (HU-26).
- El programa está Vigente, es decir, la Dirección aprobó su configuración (HU-28).
- El periodo académico del ciclo está registrado.

### Flujo principal

1. El Coordinador selecciona el programa y elige Nuevo ciclo de postulación.
2. El sistema muestra, en solo lectura, lo que viene de la configuración aprobada del programa (HU-27): universidades y carreras elegibles, tipo de cobertura, duración y condiciones de permanencia.
3. El sistema solicita:
    - periodo académico;
    - fecha y hora de apertura y de cierre;
    - fecha límite de subsanación;
    - cupo del ciclo, precargado con el cupo disponible del programa;
    - documentos requeridos, cada uno marcado como obligatorio u opcional;
    - criterios de elegibilidad adicionales: promedio mínimo y umbral de ingreso familiar.
4. El Coordinador completa la información y elige Publicar.
5. El sistema valida que:
    - la apertura no esté en el pasado;
    - el cierre sea posterior a la apertura;
    - la fecha límite de subsanación sea posterior al cierre;
    - el cupo sea mayor que cero y no exceda el cupo disponible del programa;
    - haya al menos un documento obligatorio;
    - no exista otro ciclo del mismo programa con la ventana superpuesta.
6. El sistema registra el ciclo en estado Programado (o Abierto si la apertura es inmediata) y registra CicloDePostulacionPublicado.
7. Al llegar la fecha y hora de apertura, el sistema cambia el ciclo a Abierto y lo muestra en las convocatorias (HU-04).
8. Al llegar la fecha y hora de cierre, el sistema cambia el ciclo a Cerrado y deja de recibir postulaciones (continúa en HU-07). Fin.

### Flujos alternos

- FA-1 Fechas incoherentes (paso 5): el sistema no publica e indica la fecha que viola el orden apertura < cierre < fecha límite de subsanación. Retoma en el paso 4.
- FA-2 Cupo inválido (paso 5): el cupo es cero o mayor al disponible del programa. El sistema no publica y muestra el cupo disponible con su desglose: cupo del programa, ofertas emitidas vigentes y becas vigentes. Retoma en el paso 4.
- FA-3 Sin documentos obligatorios (paso 5): el sistema no publica y pide marcar al menos un documento como obligatorio. Retoma en el paso 4.
- FA-4 Ventana superpuesta (paso 5): el sistema no publica e indica el ciclo con el que choca. Retoma en el paso 4.
- FA-5 Editar un ciclo Programado: el Coordinador modifica cualquier dato antes de la apertura. Se repiten las validaciones del paso 5 y se registra CicloDePostulacionModificado. Fin.
- FA-6 Intento de editar un ciclo Abierto o Cerrado: el sistema no permite cambiar fechas, cupo ni documentos requeridos (RD-04: las ventanas no se extienden) e informa el motivo. Fin.
- FA-7 Programa no vigente (paso 1): el programa está En configuración o Pendiente de aprobación. El sistema no ofrece Nuevo ciclo de postulación, informa el estado del programa e indica que la Dirección debe aprobarlo (HU-28). Fin.

**Postcondiciones:**

- **Éxito:** el ciclo queda publicado y ligado al programa Vigente y al periodo académico.
- **Fallo:** no se publica nada.

### Criterios de aceptación

- CA-03.1 Publicación válida. Dado un programa Vigente con cupo disponible de 20, cuando el Coordinador publica un ciclo con apertura 2026-11-10 08:00, cierre 2026-11-24 23:59, subsanación 2026-11-30 23:59, cupo 15 y dos documentos obligatorios, entonces el ciclo queda Programado.
- CA-03.2 Apertura y cierre automáticos. Dado un ciclo Programado, cuando llega su fecha de apertura, entonces pasa a Abierto; y cuando llega su fecha de cierre, pasa a Cerrado.
- CA-03.3 Orden de fechas. Dado un ciclo con el cierre anterior a la apertura, o con la fecha límite de subsanación anterior al cierre, cuando se publica, entonces se rechaza.
- CA-03.4 Cupo. Dado un programa con cupo de becarios 25, 3 ofertas emitidas vigentes y 2 becas vigentes, cuando se publica un ciclo con cupo 21, entonces se rechaza porque el cupo disponible es 20.
- CA-03.5 Documento obligatorio. Dado un ciclo sin documentos obligatorios, cuando se publica, entonces se rechaza.
- CA-03.6 Inmutabilidad en ventana. Dado un ciclo Abierto, cuando el Coordinador intenta cambiar la fecha de cierre, entonces se rechaza.
- CA-03.7 Alcance. Dado un Coordinador que no es el responsable del programa, cuando intenta publicar un ciclo de ese programa, entonces se le niega el acceso.
- CA-03.8 Programa no vigente. Dado un programa Pendiente de aprobación, cuando el Coordinador intenta publicar un ciclo, entonces se rechaza y se informa que el programa debe ser aprobado por la Dirección.
- CA-03.9 Elegibilidad heredada. Dado un programa cuya configuración aprobada admite solo Ingeniería Informática, cuando se publica un ciclo, entonces la convocatoria muestra esa carrera como elegible y no permite cambiarla.

**Bitácora:** CicloDePostulacionPublicado, CicloDePostulacionModificado, CicloDePostulacionAbierto, CicloDePostulacionCerrado. **Notificación:** ninguna en esta HU (los recordatorios son del Área 6).

Nota: los criterios de elegibilidad adicionales (promedio mínimo y umbral de ingreso) se publican para que el postulante sepa si califica y para que el comité los considere. El sistema no los verifica automáticamente. Las universidades y carreras elegibles son las del programa aprobado.

## HU-04: Consultar las convocatorias abiertas

- **RF:** RF-02
- **Prioridad:** Debe tener
- **Actor principal:** Postulante
- **Reglas:** RN-14

Como Postulante, quiero consultar las convocatorias abiertas con sus requisitos, para saber a qué programas de beca puedo postular.

**Requisito OpenSpec:** El sistema MUST mostrar como convocatorias abiertas solo los ciclos de postulación en estado Abierto, con sus criterios de elegibilidad, documentos requeridos, cupo y fecha de cierre.

**Precondiciones:** ninguna para consultar. Para postular hace falta perfil (HU-01).

### Flujo principal

1. El Postulante entra a Convocatorias.
2. El sistema lista los ciclos de postulación en estado Abierto, ordenados por fecha de cierre más próxima.
3. Por cada ciclo el sistema muestra: programa, tipo de cobertura y monto o porcentaje, periodo académico, universidades y carreras elegibles, fecha y hora de cierre y cupo.
4. Si el postulante tiene perfil, el sistema indica en cada ciclo si su universidad y su carrera están entre las elegibles.
5. El Postulante selecciona una convocatoria.
6. El sistema muestra el detalle: criterios de elegibilidad adicionales, lista de documentos requeridos (obligatorio u opcional), fecha límite de subsanación y la acción Postular (HU-05). Fin.

### Flujos alternos

- FA-1 No hay convocatorias abiertas (paso 2): el sistema informa que no hay convocatorias abiertas y muestra las Programadas con su fecha de apertura. Fin.
- FA-2 Carrera no elegible (paso 4): el sistema marca la convocatoria como "Tu carrera no es elegible en este programa" y no ofrece Postular. Fin.
- FA-3 Postulante sin perfil (paso 6): al elegir Postular, el sistema pide registrar el perfil primero (HU-01). Fin.
- FA-4 Error al cargar la información (paso 2): el sistema informa que no pudo cargar las convocatorias y ofrece Reintentar sin salir de la pantalla. Retoma en el paso 2.

**Postcondiciones:** ninguna; es una consulta.

### Criterios de aceptación

- CA-04.1 Solo abiertas. Dados un ciclo Abierto, uno Programado y uno Cerrado, cuando el postulante consulta las convocatorias, entonces solo el Abierto aparece como abierto.
- CA-04.2 Información completa. Dado un ciclo Abierto, cuando el postulante abre su detalle, entonces ve criterios de elegibilidad, documentos requeridos con su carácter obligatorio u opcional, cupo, fecha de cierre y fecha límite de subsanación.
- CA-04.3 Indicador de elegibilidad. Dado un postulante de Ingeniería Informática y un programa que solo admite Medicina, cuando consulta ese ciclo, entonces se le indica que su carrera no es elegible y no puede postular.
- CA-04.4 Sin convocatorias. Dado que no hay ciclos Abiertos, cuando el postulante consulta, entonces ve el aviso y las próximas aperturas.

**Bitácora:** no aplica (consulta). **Notificación:** ninguna.

Nota: el indicador de "carrera elegible" responde a la necesidad del postulante de "entender si califica" (PRD, actores) sin evaluar su rendimiento; solo compara su perfil con las universidades y carreras que el programa admite (RF-11, RF-14).

## HU-05: Crear y enviar una postulación dentro de la ventana

- **RF:** RF-02, RF-03
- **Prioridad:** Debe tener
- **Actor principal:** Postulante
- **Secundario:** Sistema (HU-02)
- **Reglas:** RN-14, RN-15, RN-26, RD-02, RD-03

Como Postulante, quiero crear y enviar mi postulación a un ciclo abierto con todos los documentos obligatorios, para optar a una beca del programa.

**Requisito OpenSpec:** El sistema MUST aceptar el envío de una postulación solo mientras su ciclo está Abierto y solo si tiene cargados todos los documentos obligatorios de la convocatoria; al aceptarla MUST dejarla en estado Recibida.

**Precondiciones:** el postulante tiene perfil (HU-01); el ciclo está Abierto; su universidad y carrera están entre las elegibles del programa.

### Flujo principal

1. El Postulante elige Postular en una convocatoria abierta (HU-04).
2. El sistema ejecuta la verificación de no doble beneficio (HU-02).
3. El sistema verifica que el postulante no tenga otra postulación vigente en ese ciclo (RD-02).
4. El sistema crea la postulación en preparación y muestra la lista de documentos requeridos con su avance (por ejemplo, "2 de 4 obligatorios cargados").
5. El Postulante carga los documentos (HU-06).
6. El Postulante elige Enviar postulación.
7. El sistema verifica, con la hora del servidor, que el ciclo sigue Abierto.
8. El sistema verifica que todos los documentos obligatorios estén cargados.
9. El sistema registra la postulación en estado Recibida con su fecha y hora de recepción, guarda la copia de los datos del perfil (RD-03) y asigna un número de postulación.
10. El sistema registra PostulacionRecibida y notifica al Postulante: número, programa, fecha de recepción y próximo paso (verificación después del cierre del ciclo). Fin.

### Flujos alternos

- FA-1 Doble beneficio (paso 2): se aplica el bloqueo de HU-02. Fin.
- FA-2 Ya postuló a este ciclo (paso 3): el sistema no crea otra y lleva al Postulante a su postulación existente. Fin.
- FA-3 Faltan documentos obligatorios (paso 8): el sistema no envía, lista los documentos obligatorios faltantes y conserva la postulación en preparación. Retoma en el paso 5.
- FA-4 El ciclo cerró antes del envío (paso 7): el sistema no envía e informa "El ciclo cerró el {fecha y hora}". La postulación en preparación queda sin efecto. Fin.
- FA-5 El ciclo aún no abre (paso 1, acceso directo): el sistema no permite crear la postulación e informa la fecha de apertura. Fin.
- FA-6 Conexión interrumpida (pasos 4 a 6): el sistema conserva los datos y documentos ya guardados; al volver, el Postulante continúa donde quedó. Retoma en el paso 5.
- FA-7 Reemplazar un documento después de enviar: mientras la postulación esté Recibida y el ciclo Abierto, el Postulante puede reemplazar un documento cargado (HU-06); la versión anterior se conserva. Los datos del formulario no se modifican después del envío. Fin.

**Postcondiciones:** éxito → postulación Recibida con todos los obligatorios cargados. Fallo → no existe postulación Recibida.

### Criterios de aceptación

- CA-05.1 Envío válido. Dado un ciclo Abierto con 3 documentos obligatorios y una postulación en preparación con los 3 cargados, cuando el postulante la envía, entonces queda Recibida con fecha y hora de recepción.
- CA-05.2 Falta un obligatorio. Dada una postulación en preparación con 2 de 3 obligatorios, cuando el postulante la envía, entonces no pasa a Recibida y se le indica el documento faltante.
- CA-05.3 Opcionales no bloquean. Dada una postulación con todos los obligatorios y ningún opcional, cuando se envía, entonces queda Recibida.
- CA-05.4 Fuera de ventana. Dado un ciclo que pasó a Cerrado, cuando el postulante intenta enviar, entonces se rechaza el envío; y dado un ciclo Programado, no se puede crear la postulación.
- CA-05.5 Una por ciclo. Dado un postulante con una postulación Recibida en un ciclo, cuando intenta crear otra en el mismo ciclo, entonces no se crea.
- CA-05.6 Hora del servidor. Dado un envío cuya hora local del dispositivo está dentro de la ventana pero la hora del servidor ya pasó el cierre, cuando se envía, entonces se rechaza.
- CA-05.7 Notificación. Dada una postulación que pasa a Recibida, entonces el postulante recibe un correo con el número de postulación y el próximo paso.

**Bitácora:** PostulacionRecibida (postulante, ciclo, fecha y hora, documentos enviados). **Notificación:** "Postulación recibida" al Postulante (RF-29).

Nota: una postulación con acumulación (HU-02, FA-2) conserva esa marca al quedar Recibida.

## HU-06: Cargar los documentos de soporte

- **RF:** RF-03
- **Prioridad:** Debe tener
- **Actor principal:** Postulante · Secundario: servicio de archivos de la Fundación (Firebase)
- **Reglas:** RN-13, RD-01, RN-03

Como Postulante, quiero adjuntar los documentos de soporte que pide la convocatoria, para completar mi postulación.

**Requisito OpenSpec:** El sistema MUST aceptar solo documentos de los tipos requeridos por la convocatoria, en formato PDF, JPG o PNG y dentro del tamaño máximo configurado, y MUST almacenarlos en el servicio de archivos existente de la Fundación.

**Precondiciones:** existe una postulación en preparación del postulante, o una postulación Recibida con el ciclo Abierto (reemplazo, HU-05 FA-7).

### Flujo principal

1. El Postulante abre la lista de documentos requeridos de su postulación.
2. El sistema muestra cada tipo de documento (por ejemplo: identificación, notas, constancia de inscripción o admisión, constancia de ingresos, carta de recomendación) con su carácter obligatorio u opcional y su estado.
3. El Postulante elige un tipo de documento y selecciona el archivo.
4. El sistema valida el formato (PDF, JPG o PNG) y el tamaño máximo configurado.
5. El sistema almacena el archivo en el servicio de archivos de la Fundación, asociado a la postulación y al tipo de documento.
6. El sistema registra el documento en estado Cargado y actualiza el avance de obligatorios.
7. El sistema registra DocumentoCargado. Fin.

### Flujos alternos

- FA-1 Formato o tamaño inválido (paso 4): el sistema no almacena el archivo e indica los formatos permitidos y el tamaño máximo. Retoma en el paso 3.
- FA-2 Falla al almacenar (paso 5): el sistema informa que el archivo no se guardó; el documento no cambia de estado y el Postulante puede reintentar. Retoma en el paso 3.
- FA-3 Reemplazar un archivo ya cargado (paso 3): el nuevo archivo queda como versión vigente del documento; la versión anterior se conserva en el historial y no se borra del servicio de archivos. Continúa en el paso 4.
- FA-4 Ciclo cerrado: si la postulación está Recibida y el ciclo pasó a Cerrado, el sistema no permite cargar ni reemplazar documentos por esta vía (solo subsanación, HU-09). Fin.

**Postcondiciones:** éxito → el documento tiene una versión vigente en estado Cargado almacenada en Firebase. Fallo → el documento queda como estaba.

### Criterios de aceptación

- CA-06.1 Carga válida. Dado un PDF de 2 MB y un límite de 5 MB, cuando el postulante lo carga como "constancia de ingresos", entonces queda Cargado, almacenado en el servicio de archivos de la Fundación y asociado a ese tipo.
- CA-06.2 Formato no permitido. Dado un archivo.docx, cuando el postulante lo carga, entonces se rechaza y se indican los formatos PDF, JPG y PNG.
- CA-06.3 Tamaño excedido. Dado un límite de 5 MB, cuando se carga un archivo de 8 MB, entonces se rechaza.
- CA-06.4 Avance. Dados 4 documentos obligatorios, cuando el postulante carga el segundo, entonces el avance muestra "2 de 4 obligatorios cargados".
- CA-06.5 Versión anterior conservada. Dado un documento ya cargado, cuando el postulante lo reemplaza, entonces la versión nueva queda vigente y la anterior sigue consultable en el historial.
- CA-06.6 Acceso. Dado un documento de una postulación, cuando otro postulante intenta acceder a él, entonces se le niega el acceso.

**Bitácora:** DocumentoCargado, DocumentoReemplazado (postulación, tipo, versión, fecha y hora). **Notificación:** ninguna.

## HU-07: Pasar las postulaciones a En verificación al cerrar el ciclo

- **RF:** RF-03, RF-04
- **Prioridad:** Debe tener
- **Actor principal:** Sistema (proceso programado)
- **Secundarios:** Postulante y Coordinador de programa (notificados)
- **Disparador:** llega la fecha y hora de cierre del ciclo de postulación
- **Reglas:** RN-26, RN-03

Como Sistema, quiero pasar a En verificación todas las postulaciones Recibidas cuando cierra su ciclo, para que la Fundación revise la documentación de un grupo cerrado de postulaciones.

**Requisito OpenSpec:** El sistema MUST cambiar a En verificación cada postulación Recibida de un ciclo en el momento en que ese ciclo pasa a Cerrado, y MUST dejar sin efecto las postulaciones en preparación no enviadas.

**Precondiciones:** el ciclo está Abierto y llega su fecha y hora de cierre.

### Flujo principal

1. El proceso programado detecta que llegó la fecha y hora de cierre del ciclo.
2. El sistema cambia el ciclo a Cerrado (HU-03, paso 7).
3. El sistema cambia cada postulación Recibida del ciclo a En verificación y registra PostulacionEnVerificacion por cada una.
4. El sistema deja sin efecto las postulaciones en preparación que nunca se enviaron.
5. El sistema notifica a cada Postulante que su postulación está en verificación e indica la fecha límite de subsanación.
6. El sistema notifica al Coordinador del programa el total de postulaciones en verificación. Fin.

### Flujos alternos

- FA-1 Postulación retirada (paso 3): una postulación Retirada no cambia de estado. Continúa con la siguiente.
- FA-2 Ciclo sin postulaciones (paso 3): el sistema cierra el ciclo y notifica al Coordinador que no se recibieron postulaciones. Fin.
- FA-3 Proceso interrumpido (paso 3): al reanudarse, el sistema procesa solo las postulaciones que siguen Recibidas, sin repetir cambios ni notificaciones ya hechos. Retoma en el paso 3.
- FA-4 Retiro simultáneo (paso 3): si un postulante retira su postulación en el mismo instante del cierre, prevalece el primer cambio que se registre; la postulación queda en un solo estado (RN-26). Continúa con la siguiente.

**Postcondiciones:** ciclo Cerrado; ninguna postulación del ciclo queda Recibida.

### Criterios de aceptación

- CA-07.1 Transición al cierre. Dado un ciclo con 50 postulaciones Recibidas y cierre 2026-11-24 23:59, cuando llega esa hora, entonces el ciclo queda Cerrado y las 50 quedan En verificación.
- CA-07.2 Retiradas intactas. Dada una postulación Retirada en ese ciclo, cuando el ciclo cierra, entonces sigue Retirada.
- CA-07.3 No enviadas. Dada una postulación en preparación sin enviar, cuando el ciclo cierra, entonces no pasa a ningún estado del PRD y ya no puede enviarse.
- CA-07.4 Sin duplicados. Dado que el proceso se ejecuta dos veces para el mismo cierre, entonces cada postulación tiene un solo evento PostulacionEnVerificacion y una sola notificación.
- CA-07.5 Notificación. Dada una postulación que pasa a En verificación, entonces el postulante recibe un correo con la fecha límite de subsanación.

**Bitácora:** CicloDePostulacionCerrado, PostulacionEnVerificacion (actor: Sistema). Notificaciones: al Postulante ("tu postulación está en verificación") y al Coordinador (resumen del cierre).

Decisión de diseño (D-01): se eligió el cierre del ciclo como disparador porque es un único momento verificable y deja un periodo claro de verificación entre el cierre y la fecha límite de subsanación.

## HU-08: Verificar los documentos de una postulación

- **RF:** RF-03
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Postulante (notificado)
- **Reglas:** RN-02, RN-16, RN-03

Como Coordinador de programa, quiero aprobar o rechazar con motivo cada documento de una postulación en verificación, para que solo lleguen a evaluación expedientes con documentación válida.

**Requisito OpenSpec:** El sistema MUST permitir al Coordinador responsable aprobar o rechazar documentos de postulaciones En verificación hasta la fecha límite de subsanación, y MUST exigir un motivo para todo rechazo.

Por qué cambia el actor: el comité solo ve postulaciones En evaluación; la revisión documental ocurre antes y la hace el equipo de la Fundación (RF-03: "un documento rechazado por el equipo").

**Precondiciones:** el Coordinador inició sesión con verificación en dos pasos y es responsable del programa; la postulación está En verificación; no ha vencido la fecha límite de subsanación; el Coordinador no tiene un conflicto de interés declarado con el postulante.

### Flujo principal

1. El Coordinador abre la bandeja Postulaciones en verificación del ciclo.
2. El sistema lista las postulaciones con su número, postulante y cantidad de documentos Cargados, Aprobados y Rechazados.
3. El Coordinador selecciona una postulación.
4. El sistema muestra cada documento con su tipo, su carácter obligatorio u opcional, su estado y su versión vigente.
5. El Coordinador revisa un documento y elige Aprobar.
6. El sistema cambia el documento a Aprobado y registra DocumentoAprobado.
7. Cuando todos los documentos obligatorios están Aprobados, el sistema marca la postulación como "documentación verificada". Fin.

### Flujos alternos

- FA-1 Rechazar un documento (paso 5): el Coordinador elige Rechazar; el sistema exige el motivo; el Coordinador lo escribe y confirma; el sistema cambia el documento a Rechazado, registra DocumentoRechazado con el motivo y notifica al Postulante el documento, el motivo y la fecha límite de subsanación. Continúa en el paso 4.
- FA-2 Rechazo sin motivo (FA-1): el sistema no registra el rechazo y señala que el motivo es obligatorio. Retoma en FA-1.
- FA-3 Fecha límite de subsanación vencida (paso 5): el sistema no permite aprobar ni rechazar e informa que la verificación de ese ciclo terminó (la completitud ya la resolvió HU-10). Fin.
- FA-4 Conflicto de interés declarado (paso 3): el sistema no muestra la postulación al Coordinador e indica que otra persona responsable debe verificarla. Fin.
- FA-5 Documento reemplazado (paso 4): si el Postulante subsanó (HU-09), la versión nueva aparece Cargada y la rechazada se muestra en el historial con su motivo. Continúa en el paso 5.

**Postcondiciones:** cada documento revisado queda Aprobado o Rechazado con su motivo. La postulación sigue En verificación hasta que HU-10 decida.

### Criterios de aceptación

- CA-08.1 Aprobar. Dado un documento Cargado de una postulación En verificación, cuando el Coordinador lo aprueba, entonces queda Aprobado y el evento registra quién y cuándo.
- CA-08.2 Rechazar con motivo. Dado un documento Cargado, cuando el Coordinador lo rechaza con el motivo "Constancia sin sello de la universidad", entonces queda Rechazado y el postulante recibe un correo con ese motivo y la fecha límite de subsanación.
- CA-08.3 Motivo obligatorio. Dado un rechazo con el motivo vacío o solo con espacios, cuando se confirma, entonces no se registra.
- CA-08.4 Fuera de plazo. Dado un ciclo cuya fecha límite de subsanación ya pasó, cuando el Coordinador intenta aprobar o rechazar, entonces se rechaza la acción.
- CA-08.5 Solo En verificación. Dada una postulación Recibida o En evaluación, cuando el Coordinador intenta verificar sus documentos, entonces no se permite.
- CA-08.6 Comité sin acceso. Dado un Miembro del comité evaluador, cuando intenta abrir la bandeja de verificación, entonces se le niega el acceso.

**Bitácora:** DocumentoAprobado, DocumentoRechazado (documento, versión, Coordinador, fecha y hora, motivo). **Notificación:** "Documento rechazado" al Postulante, con qué debe hacer y hasta cuándo (RF-29).

## HU-09: Reemplazar un documento rechazado

- **RF:** RF-03
- **Prioridad:** Debe tener
- **Actor principal:** Postulante
- **Secundario:** Coordinador de programa (notificado)
- **Reglas:** RN-16, RN-14, RN-13, RD-01, RN-03

Como Postulante, quiero ver el motivo de un documento rechazado y reemplazarlo antes de la fecha límite de subsanación, para que mi postulación no quede incompleta.

**Requisito OpenSpec:** El sistema MUST permitir reemplazar un documento Rechazado solo mientras la postulación está En verificación y no vence la fecha límite de subsanación, y MUST conservar la versión rechazada con su motivo.

**Precondiciones:** la postulación está En verificación; tiene al menos un documento Rechazado; no ha vencido la fecha límite de subsanación.

### Flujo principal

1. El Postulante abre su postulación (desde la notificación o desde Mis postulaciones).
2. El sistema muestra el aviso de documentación por corregir: documento, motivo del rechazo y fecha límite de subsanación.
3. El Postulante elige Reemplazar documento sobre el documento rechazado y selecciona el archivo nuevo.
4. El sistema valida formato y tamaño (RD-01).
5. El sistema almacena el archivo en el servicio de archivos de la Fundación como versión nueva del documento; la versión rechazada se conserva con su motivo.
6. El sistema cambia el documento a Cargado y registra DocumentoReemplazado.
7. El sistema notifica al Coordinador que hay un documento subsanado por revisar (HU-08). Fin.

### Flujos alternos

- FA-1 Plazo vencido (paso 2): el sistema muestra el documento rechazado y su motivo, pero no ofrece Reemplazar documento e informa que la fecha límite pasó. Fin.
- FA-2 Archivo inválido (paso 4): el sistema no almacena e indica formatos y tamaño permitidos. Retoma en el paso 3.
- FA-3 Nuevo rechazo: si el Coordinador rechaza la versión nueva (HU-08, FA-1), el Postulante puede volver a reemplazarla mientras no venza la fecha límite; no hay límite de intentos. Retoma en el paso 1.
- FA-4 Intento sobre un documento no rechazado (paso 3): el sistema no ofrece reemplazo para documentos Cargados o Aprobados una vez cerrado el ciclo. Fin.

**Postcondiciones:** éxito → el documento vuelve a Cargado con una versión nueva y queda pendiente de revisión. Fallo → el documento sigue Rechazado.

### Criterios de aceptación

- CA-09.1 Ver el motivo. Dado un documento Rechazado con el motivo "Ilegible", cuando el postulante abre su postulación, entonces ve el documento, el motivo y la fecha límite de subsanación.
- CA-09.2 Reemplazo en plazo. Dada la fecha límite 2026-11-30 23:59, cuando el postulante reemplaza el documento el 2026-11-28, entonces queda Cargado con la versión nueva y el Coordinador es notificado.
- CA-09.3 Reemplazo fuera de plazo. Dada la fecha límite 2026-11-30 23:59, cuando el postulante intenta reemplazar el 2026-12-01, entonces no se permite.
- CA-09.4 Historial. Dado un documento reemplazado, cuando el Coordinador lo consulta, entonces ve la versión rechazada con su motivo y la versión nueva.
- CA-09.5 Solo rechazados. Dado un documento Aprobado con el ciclo Cerrado, cuando el postulante intenta reemplazarlo, entonces no se permite.

**Bitácora:** DocumentoReemplazado (documento, versión anterior y nueva, fecha y hora). **Notificación:** al Coordinador, "documento subsanado por revisar".

## HU-10: Verificar automáticamente la completitud documental

- **RF:** RF-04 (y RF-03)
- **Prioridad:** Debe tener
- **Actor principal:** Sistema (proceso programado)
- **Secundarios:** Postulante y Coordinador de programa (notificados)
- **Disparador:** llega la fecha y hora límite de subsanación del ciclo
- **Reglas:** RN-15, RN-26, RN-03

Como Sistema, quiero comprobar que cada postulación en verificación tenga todos sus documentos obligatorios al vencer la fecha límite de subsanación, para pasar a evaluación solo las completas y marcar No elegible las incompletas sin ocupar tiempo del comité.

**Requisito OpenSpec:** Al vencer la fecha límite de subsanación, el sistema MUST cambiar a En evaluación cada postulación En verificación que cumple la completitud documental, y MUST cambiar a No elegible, con el motivo y la lista de documentos, cada una que no la cumple.

Qué verifica y qué no. Completitud documental = cada documento obligatorio de la convocatoria tiene una versión vigente en estado Cargado o Aprobado. Un obligatorio Rechazado sin reemplazo cuenta como faltante. No se verifican promedio, ingreso ni ningún otro criterio de elegibilidad; esos los considera el comité.

**Precondiciones:** el ciclo está Cerrado y llega su fecha límite de subsanación.

### Flujo principal

1. El proceso programado detecta que venció la fecha límite de subsanación del ciclo.
2. El sistema toma cada postulación En verificación del ciclo.
3. El sistema compara los documentos obligatorios de la convocatoria con las versiones vigentes de la postulación.
4. La postulación cumple la completitud documental.
5. El sistema la cambia a En evaluación y registra PostulacionEnEvaluacion.
6. El sistema notifica al Postulante que su postulación pasó a evaluación.
7. Al terminar el ciclo, el sistema notifica al Coordinador cuántas pasaron a En evaluación y cuántas quedaron No elegible. Fin.

### Flujos alternos

- FA-1 Documentación incompleta (paso 4): al menos un obligatorio falta o está Rechazado. El sistema cambia la postulación a No elegible con el motivo "Documentación incompleta" y la lista de documentos faltantes o rechazados; registra PostulacionNoElegible; notifica al Postulante el motivo. La postulación no aparece en la bandeja del comité. Continúa con la siguiente postulación.
- FA-2 Documentos sin revisar (paso 3): un obligatorio sigue Cargado sin que el Coordinador lo haya revisado; cuenta como presente y la postulación puede pasar a En evaluación. El sistema avisa al Coordinador qué documentos pasaron sin revisión. Continúa en el paso 4.
- FA-3 Postulación retirada (paso 2): las Retiradas no se procesan. Continúa con la siguiente.
- FA-4 Proceso interrumpido: al reanudarse, procesa solo las postulaciones que siguen En verificación del ciclo, sin repetir cambios ni notificaciones. Retoma en el paso 2.

**Postcondiciones:** ninguna postulación del ciclo queda En verificación (salvo reaperturas de HU-11); cada una está En evaluación, No elegible o Retirada.

### Criterios de aceptación

- CA-10.1 Completa pasa a evaluación. Dada una postulación En verificación con sus 3 obligatorios Aprobados, cuando vence la fecha límite de subsanación, entonces queda En evaluación.
- CA-10.2 Rechazado sin reemplazo. Dada una postulación con un obligatorio Rechazado sin versión nueva, cuando vence la fecha límite, entonces queda No elegible con el motivo "Documentación incompleta" y el nombre de ese documento.
- CA-10.3 Opcional rechazado no bloquea. Dada una postulación con todos los obligatorios Aprobados y un opcional Rechazado, cuando vence la fecha límite, entonces queda En evaluación.
- CA-10.4 Motivo visible. Dada una postulación No elegible, cuando el postulante la consulta, entonces ve el motivo y la lista de documentos.
- CA-10.5 Invisible al comité. Dada una postulación No elegible, cuando un Miembro del comité consulta su bandeja, entonces no la ve.
- CA-10.6 No antes de tiempo. Dada una fecha límite que aún no vence, entonces ninguna postulación del ciclo pasa a En evaluación ni a No elegible por esta HU.
- CA-10.7 Sin saltos. Dada una postulación Recibida, el proceso no la cambia a En evaluación (RN-26).

**Bitácora:** PostulacionEnEvaluacion, PostulacionNoElegible (motivo, documentos, actor: Sistema). Notificaciones: al Postulante (resultado y, si aplica, motivo) y al Coordinador (resumen).

## HU-11: Anular el resultado No elegible en un caso límite

- **RF:** RF-04
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Postulante (notificado)
- **Reglas:** RN-02, RN-03, RN-26 (transición de excepción)

Como Coordinador de programa, quiero anular con justificación el resultado No elegible de una postulación en un caso límite, para no excluir a un postulante por una causa que no corresponde.

**Requisito OpenSpec:** El sistema MUST permitir al Coordinador responsable anular un resultado No elegible, solo con justificación y antes de que se emita el ranking del ciclo, llevando la postulación a En evaluación o reabriendo su subsanación en En verificación.

Casos típicos: el documento se entregó por otro medio autorizado; el rechazo del documento fue un error; el postulante demostró una causa de fuerza mayor para no subsanar a tiempo.

**Precondiciones:** la postulación está No elegible; el Coordinador es responsable del programa, inició sesión con verificación en dos pasos y no tiene conflicto de interés declarado con el postulante; el ranking del ciclo aún no se ha emitido (Área 2).

### Flujo principal

1. El Coordinador abre una postulación No elegible y ve su motivo y los documentos faltantes o rechazados.
2. El Coordinador elige Anular resultado No elegible.
3. El sistema pide la justificación del caso límite y el destino: Admitir a evaluación o Reabrir subsanación.
4. El Coordinador escribe la justificación, elige Admitir a evaluación y confirma.
5. El sistema cambia la postulación a En evaluación y registra ResultadoNoElegibleAnulado con la justificación.
6. El sistema notifica al Postulante que su postulación fue admitida a evaluación. Fin.

### Flujos alternos

- FA-1 Reabrir subsanación (paso 4): el Coordinador elige Reabrir subsanación e indica una fecha límite nueva para esa postulación. El sistema valida que la fecha sea futura, cambia la postulación a En verificación, registra ResultadoNoElegibleAnulado y notifica al Postulante qué debe cargar y hasta cuándo. Al vencer esa fecha, la completitud se verifica de nuevo con HU-10 solo para esa postulación. Fin.
- FA-2 Sin justificación (paso 4): el sistema no anula y señala que la justificación es obligatoria. Retoma en el paso 4.
- FA-3 Ranking ya emitido (paso 2): el sistema no ofrece la anulación e informa que el ranking del ciclo ya fue emitido. Fin.
- FA-4 Fecha de reapertura inválida (FA-1): fecha en el pasado. El sistema la rechaza. Retoma en FA-1.
- FA-5 Conflicto de interés (paso 1): el sistema no permite la acción al Coordinador con conflicto declarado. Fin.

**Postcondiciones:** éxito → postulación En evaluación o En verificación con fecha límite propia, y la anulación queda en bitácora de forma permanente. Fallo → sigue No elegible.

### Criterios de aceptación

- CA-11.1 Admitir a evaluación. Dada una postulación No elegible, cuando el Coordinador anula con la justificación "Constancia entregada en físico el 2026-11-29" y elige admitir, entonces queda En evaluación y la bitácora registra Coordinador, fecha y hora, justificación y estados anterior y nuevo.
- CA-11.2 Reabrir subsanación. Dada una postulación No elegible, cuando el Coordinador reabre la subsanación hasta 2026-12-03, entonces queda En verificación y el postulante puede reemplazar documentos hasta esa fecha.
- CA-11.3 Justificación obligatoria. Dada una anulación sin justificación, cuando se confirma, entonces no se aplica.
- CA-11.4 Después del ranking. Dado un ciclo con ranking emitido, cuando el Coordinador intenta anular, entonces no se permite.
- CA-11.5 Bitácora inmutable. Dada una anulación registrada, cuando cualquier usuario intenta editarla o borrarla, entonces no se permite.

**Bitácora:** ResultadoNoElegibleAnulado (Coordinador, justificación, destino, fecha límite nueva si aplica). **Notificación:** al Postulante, con el nuevo estado y la acción que se espera de él.

## HU-12: Consultar el estado de mi postulación

- **RF:** RF-01, RF-03, RF-04 (necesidad del Postulante descrita en el PRD)
- **Prioridad:** Debe tener
- **Actor principal:** Postulante
- **Reglas:** RN-26; confidencialidad de las evaluaciones (RF-08)

Como Postulante, quiero consultar el estado de mi postulación, los documentos que me faltan y lo que debo hacer a continuación, para saber en qué etapa estoy sin tener que preguntar a la Fundación.

**Requisito OpenSpec:** El sistema MUST mostrar al Postulante, para cada una de sus postulaciones, el estado actual con el nombre del PRD, la fecha de cada cambio de estado, el estado de cada documento y los motivos de rechazo o de No elegible, y MUST NOT mostrarle puntuaciones ni comentarios de evaluadores.

**Precondiciones:** el Postulante inició sesión.

### Flujo principal

1. El Postulante entra a Mis postulaciones.
2. El sistema lista sus postulaciones con número, programa, ciclo, periodo académico, estado actual y fecha del último cambio.
3. El Postulante selecciona una postulación.
4. El sistema muestra la secuencia de etapas (Recibida → En verificación → En evaluación → resultado), marcando la actual y la fecha y hora en que alcanzó cada una.
5. El sistema muestra la lista de documentos con su estado (Cargado, Aprobado, Rechazado) y, para los rechazados, el motivo y la fecha límite de subsanación.
6. El sistema muestra la próxima acción esperada del Postulante, si existe, con su fecha límite (por ejemplo, "Reemplaza la constancia de ingresos antes del 30/11"). Fin.

### Flujos alternos

- FA-1 Sin postulaciones (paso 2): el sistema informa que no tiene postulaciones y enlaza a las convocatorias abiertas (HU-04). Fin.
- FA-2 No elegible (paso 4): el sistema muestra el motivo detallado y la lista de documentos faltantes o rechazados (RF-04). Fin.
- FA-3 Postulación en preparación (paso 2): aparece como "No enviada" con la fecha de cierre del ciclo y la acción Continuar. Fin.
- FA-4 Otorgada (paso 4): el sistema enlaza a la oferta de beca para responderla (Área 3). Fin.
- FA-5 Acceso ajeno: si se intenta abrir la postulación de otra persona, el sistema niega el acceso. Fin.

**Postcondiciones:** ninguna; es una consulta.

### Criterios de aceptación

- CA-12.1 Estado y fechas. Dada una postulación que pasó a Recibida el 2026-11-15 y a En verificación el 2026-11-24, cuando el postulante la consulta, entonces ve En verificación como estado actual y ambas fechas.
- CA-12.2 Nombres del PRD. Dada cualquier postulación, entonces su estado se muestra con uno de los nombres: Recibida, En verificación, En evaluación, No elegible, Otorgada, Rechazada o Retirada.
- CA-12.3 Documento rechazado. Dado un documento Rechazado, cuando el postulante consulta, entonces ve el motivo, la fecha límite de subsanación y la acción Reemplazar documento (HU-09).
- CA-12.4 Evaluaciones ocultas. Dada una postulación En evaluación con puntuaciones registradas, cuando el postulante la consulta, entonces no ve puntuaciones, comentarios ni nombres de evaluadores.
- CA-12.5 Solo lo propio. Dado un postulante autenticado, cuando solicita una postulación que no es suya, entonces se le niega el acceso.

**Bitácora:** no aplica (consulta). **Notificación:** ninguna.

## HU-13: Retirar voluntariamente una postulación

- **RF:** RF-05
- **Prioridad:** Debería tener
- **Actor principal:** Postulante
- **Secundario:** Coordinador de programa (notificado)
- **Reglas:** RN-26, RN-03, RD-02

Como Postulante, quiero retirar mi postulación antes de que comience su evaluación, para desistir del proceso si mis circunstancias cambian.

**Requisito OpenSpec:** El sistema MUST permitir al Postulante retirar su postulación solo cuando está Recibida o En verificación, MUST dejarla en estado Retirada de forma irreversible y MUST conservar el retiro en el historial para la reportería.

**Precondiciones:** la postulación del Postulante está Recibida o En verificación.

### Flujo principal

1. El Postulante abre su postulación (HU-12).
2. El sistema verifica que está Recibida o En verificación y muestra la acción Retirar postulación.
3. El Postulante elige Retirar postulación.
4. El sistema pide confirmación, advierte que el retiro no se puede deshacer y ofrece un campo opcional para el motivo.
5. El Postulante confirma.
6. El sistema verifica de nuevo el estado, cambia la postulación a Retirada y registra PostulacionRetirada con fecha, hora y motivo si lo dio.
7. El sistema notifica al Postulante el retiro y, si la postulación estaba En verificación, al Coordinador del programa. Fin.

### Flujos alternos

- FA-1 Evaluación iniciada (paso 2): la postulación está En evaluación o en un estado posterior. El sistema no muestra la acción e informa que ya no puede retirarse porque la evaluación comenzó. Fin.
- FA-2 Cancelar (paso 5): el Postulante no confirma; la postulación no cambia. Fin.
- FA-3 Cambio de estado simultáneo (paso 6): si mientras confirmaba la postulación pasó a En evaluación (HU-10), el sistema rechaza el retiro e informa el estado actual. Fin.
- FA-4 Nueva postulación al mismo ciclo: si el ciclo sigue Abierto, el Postulante puede crear una nueva postulación en él (HU-05); la retirada no cuenta para RD-02 y sigue en su historial. Fin.
- FA-5 Acceso por API: si alguien intenta retirar una postulación ajena o en un estado no permitido llamando directamente al servicio, el sistema lo rechaza. Fin.

**Postcondiciones:** éxito → postulación Retirada de forma definitiva, visible en el historial y contabilizada en la reportería. Fallo → sin cambios.

### Criterios de aceptación

- CA-13.1 Retiro permitido. Dada una postulación En verificación, cuando el postulante confirma el retiro, entonces queda Retirada y la bitácora registra fecha, hora y motivo.
- CA-13.2 Retiro bloqueado. Dada una postulación En evaluación, cuando el postulante intenta retirarla, entonces no se permite.
- CA-13.3 Irreversible. Dada una postulación Retirada, cuando cualquier usuario intenta devolverla a otro estado, entonces no se permite.
- CA-13.4 Concurrencia. Dada una postulación que pasa a En evaluación mientras el postulante confirma el retiro, entonces el retiro se rechaza y la postulación queda En evaluación.
- CA-13.5 Historial. Dada una postulación Retirada, cuando la Fundación consulta el historial del postulante o los reportes del ciclo, entonces aparece como retirada.

**Bitácora:** PostulacionRetirada (postulante, estado previo, motivo, fecha y hora). **Notificación:** al Postulante (confirmación) y al Coordinador si estaba En verificación.

## HU-14: Conformar el comité evaluador del programa

- **RF:** RF-06
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Miembro del comité evaluador (notificado)
- **Reglas:** RN-07, RN-03

Como Coordinador de programa, quiero conformar el comité evaluador del programa con miembros internos o externos y designar su jefatura, para contar con evaluadores suficientes e independientes.

**Requisito OpenSpec:** El sistema MUST permitir al Coordinador responsable conformar un comité evaluador por programa con miembros internos o externos registrados como usuarios, MUST registrar una jefatura del comité y MUST advertir cuando el comité tiene menos de dos miembros activos.

**Precondiciones:** el Coordinador inició sesión con verificación en dos pasos y es responsable del programa; los miembros existen como usuarios con el rol de Miembro del comité evaluador (Área 7).

### Flujo principal

1. El Coordinador abre el programa y elige Comité evaluador.
2. El sistema muestra los miembros actuales (nombre, tipo interno o externo, activo o inactivo, jefatura).
3. El Coordinador elige Agregar miembro y busca entre los usuarios con rol de Miembro del comité evaluador.
4. El Coordinador selecciona uno o varios y elige Agregar.
5. El sistema los agrega como miembros activos y les notifica su incorporación al comité del programa.
6. El Coordinador designa a un miembro como jefatura del comité.
7. El sistema registra MiembroAgregadoAlComite y JefaturaDelComiteDesignada. Fin.

### Flujos alternos

- FA-1 Menos de dos miembros activos (paso 7): el sistema guarda, pero muestra la advertencia "El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones". Fin.
- FA-2 Persona sin rol de evaluador (paso 3): no aparece en la búsqueda; el sistema indica que debe darse de alta primero (Área 7). Fin.
- FA-3 Desactivar un miembro: el Coordinador desactiva a un miembro; sus evaluaciones Asignadas o En borrador pasan a Anuladas y el sistema alerta que esas postulaciones necesitan reasignación (HU-16). Sus evaluaciones Enviadas se conservan. Registra MiembroDesactivadoDelComite. Fin.
- FA-4 Cambiar la jefatura (paso 6): la nueva designación reemplaza a la anterior; solo hay una jefatura a la vez. Fin.
- FA-5 Miembro en varios comités: una misma persona puede integrar comités de distintos programas. Fin.

**Postcondiciones:** comité del programa con sus miembros activos y una jefatura.

### Criterios de aceptación

- CA-14.1 Conformación. Dado un programa sin comité, cuando el Coordinador agrega un miembro interno y uno externo, entonces el comité queda con dos miembros activos y ambos reciben notificación.
- CA-14.2 Advertencia de mínimo. Dado un comité con un solo miembro activo, cuando el Coordinador guarda, entonces se muestra la advertencia de mínimo.
- CA-14.3 Una jefatura. Dado un comité con jefatura asignada, cuando se designa a otro miembro, entonces solo el nuevo queda como jefatura.
- CA-14.4 Desactivación. Dado un miembro con una evaluación Asignada y otra Enviada, cuando se le desactiva, entonces la Asignada pasa a Anulada y la Enviada se conserva.
- CA-14.5 Alcance. Dado un Coordinador que no es responsable del programa, cuando intenta modificar su comité, entonces se le niega el acceso.

**Bitácora:** MiembroAgregadoAlComite, MiembroDesactivadoDelComite, JefaturaDelComiteDesignada. **Notificación:** al Miembro, su incorporación o retiro del comité.

## HU-15: Configurar la rúbrica de evaluación del ciclo

- **RF:** RF-07
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Sistema (congela la rúbrica)
- **Reglas:** RN-06a, RN-06b, RD-06, RD-08, RN-03

Como Coordinador de programa, quiero definir los criterios de evaluación del ciclo con su peso y su rango, el umbral de discrepancia y el puntaje mínimo de aprobación, para que el comité evalúe según las prioridades del programa.

**Requisito OpenSpec:** El sistema MUST guardar como Vigente solo una rúbrica cuyos pesos sumen exactamente 100 y cuyos rangos sean válidos, y MUST impedir cualquier cambio a la rúbrica una vez Congelada.

**Precondiciones:** el Coordinador es responsable del programa y su sesión tiene verificación en dos pasos; existe el ciclo de postulación (HU-03); la rúbrica del ciclo no está Congelada.

### Flujo principal

1. El Coordinador abre el ciclo y elige Rúbrica de evaluación.
2. El sistema muestra la rúbrica del ciclo en Borrador; si el programa tuvo una rúbrica en el ciclo anterior, ofrece copiarla como punto de partida.
3. El Coordinador agrega criterios (por ejemplo: mérito académico, necesidad socioeconómica, ensayo). Para cada uno indica nombre, descripción para el evaluador, peso en porcentaje y rango de puntuación (mínimo y máximo).
4. El Coordinador indica el umbral de discrepancia (puntos sobre 100) y, si el programa lo usa, el puntaje mínimo de aprobación (RD-08).
5. El Coordinador elige Guardar rúbrica.
6. El sistema valida que la suma de pesos sea exactamente 100, que cada peso sea mayor que cero, que cada máximo sea mayor que su mínimo y que el umbral esté entre 0 y 100.
7. El sistema guarda la rúbrica como Vigente y registra RubricaGuardada.
8. Cuando se registra la primera asignación de evaluadores del ciclo (HU-16), el sistema cambia la rúbrica a Congelada y registra RubricaCongelada. Fin.

### Flujos alternos

- FA-1 Pesos que no suman 100 (paso 6): el sistema no guarda como Vigente, muestra "La suma de los pesos debe ser exactamente 100%. Suma actual: {X}%" y la rúbrica sigue en Borrador. Retoma en el paso 3.
- FA-2 Rango inválido (paso 6): máximo menor o igual al mínimo, o valores negativos. El sistema señala el criterio. Retoma en el paso 3.
- FA-3 Modificar una rúbrica Vigente: antes de la primera asignación, el Coordinador puede cambiarla; se repiten las validaciones y se registra RubricaModificada. Fin.
- FA-4 Intento de modificar una rúbrica Congelada: el sistema rechaza agregar, quitar o cambiar criterios, pesos, rangos, umbral o puntaje mínimo, e informa "La rúbrica está congelada porque la evaluación del ciclo ya comenzó". Fin.

**Postcondiciones:** rúbrica Vigente lista para asignar evaluadores; después de la primera asignación, Congelada para todo el ciclo.

### Criterios de aceptación

- CA-15.1 Rúbrica válida. Dados tres criterios con pesos 40, 40 y 20 y rango 0– 10, cuando el Coordinador guarda, entonces la rúbrica queda Vigente.
- CA-15.2 Suma distinta de 100. Dados pesos 40, 40 y 15, cuando se guarda, entonces no queda Vigente y se informa "Suma actual: 95%".
- CA-15.3 Rango inválido. Dado un criterio con rango 10–5, cuando se guarda, entonces se rechaza.
- CA-15.4 Congelamiento. Dada una rúbrica Vigente, cuando se registra la primera asignación de evaluadores del ciclo, entonces queda Congelada.
- CA-15.5 Inmutable congelada. Dada una rúbrica Congelada, cuando el Coordinador intenta cambiar un peso, entonces se rechaza y la rúbrica no cambia.
- CA-15.6 Finanzas no edita. Dado un usuario con rol de Administrador financiero, cuando intenta modificar una rúbrica, entonces se le niega el acceso (RF-37).

**Bitácora:** RubricaGuardada, RubricaModificada, RubricaCongelada. **Notificación:** ninguna.

Nota: la rúbrica pertenece al programa pero se fija por ciclo; así un programa puede ajustar su rúbrica entre ciclos sin alterar evaluaciones de ciclos pasados.

## HU-16: Asignar postulaciones a evaluadores

- **RF:** RF-06
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Miembro del comité evaluador (notificado)
- **Reglas:** RN-07, RN-02, RD-06, RD-07, RN-03

Como Coordinador de programa, quiero asignar cada postulación en evaluación a al menos dos miembros del comité y fijar la fecha límite de revisión, para garantizar una evaluación independiente dentro del plazo.

**Requisito OpenSpec:** El sistema MUST asignar a cada postulación En evaluación al menos dos evaluadores activos del comité del programa sin conflicto declarado con el postulante, salvo una excepción de evaluador único autorizada con justificación; y MUST congelar la rúbrica con la primera asignación del ciclo.

**Precondiciones:** hay postulaciones En evaluación en el ciclo; la rúbrica del ciclo está Vigente o Congelada (HU-15); el comité tiene miembros activos (HU-14); el periodo de revisión no está cerrado.

### Flujo principal

1. El Coordinador abre Asignación de evaluadores del ciclo.
2. Si es la primera asignación del ciclo, el sistema pide la fecha límite de revisión.
3. El sistema lista las postulaciones En evaluación con su cantidad de evaluaciones válidas (no Anuladas).
4. El Coordinador selecciona una o varias postulaciones y elige los evaluadores.
5. El sistema ofrece solo miembros activos del comité del programa que no tengan conflicto declarado con el postulante.
6. El sistema valida que cada postulación quede con al menos dos evaluaciones válidas.
7. El sistema crea una evaluación Asignada por cada par postulación–evaluador y registra EvaluadorAsignado.
8. Si es la primera asignación del ciclo, el sistema congela la rúbrica (HU-15, paso 8).
9. El sistema notifica a cada evaluador las postulaciones asignadas y la fecha límite de revisión. Fin.

### Flujos alternos

- FA-1 Excepción de evaluador único (paso 6): una postulación quedaría con una sola evaluación. El sistema exige la justificación de la excepción; con ella, asigna y registra ExcepcionDeEvaluadorUnicoAutorizada. Continúa en el paso 7.
- FA-2 Excepción sin justificación (FA-1): justificación vacía o solo espacios. El sistema no asigna y muestra "Debe justificar la excepción de evaluador único". Retoma en el paso 4.
- FA-3 Reasignación por conflicto o desactivación: una evaluación pasó a Anulada (HU-17 o HU-14 FA-3) y la postulación quedó con menos de dos válidas. El sistema la muestra en la bandeja como "Requiere reasignación" y el Coordinador asigna un sustituto. Continúa en el paso 5.
- FA-4 Sin evaluadores disponibles (paso 5): todos los miembros activos tienen conflicto o ya están asignados. El sistema informa que debe incorporar un miembro al comité (HU-14) o autorizar la excepción de evaluador único. Fin.
- FA-5 Rúbrica en Borrador (paso 1): el sistema no permite asignar hasta que la rúbrica esté Vigente. Fin.
- FA-6 Evaluador duplicado (paso 4): el mismo evaluador no puede tener dos evaluaciones de la misma postulación; el sistema lo omite. Continúa en el paso 6.

**Postcondiciones:** cada postulación del ciclo tiene al menos dos evaluaciones válidas o una excepción justificada; rúbrica Congelada; fecha límite de revisión registrada.

### Criterios de aceptación

- CA-16.1 Asignación válida. Dada una postulación En evaluación, cuando el Coordinador asigna dos evaluadores sin conflicto, entonces se crean dos evaluaciones Asignadas y ambos evaluadores son notificados.
- CA-16.2 Mínimo de dos. Dada una postulación con un solo evaluador seleccionado y sin justificación, cuando se confirma, entonces no se asigna.
- CA-16.3 Excepción justificada. Dada una postulación con un evaluador y la justificación "Comité reducido por licencia de un miembro", cuando se confirma, entonces se asigna y la excepción queda en bitácora.
- CA-16.4 Conflicto excluido. Dado un miembro con conflicto declarado con el postulante, cuando el Coordinador asigna esa postulación, entonces ese miembro no aparece como opción.
- CA-16.5 Congela la rúbrica. Dada una rúbrica Vigente y ninguna asignación en el ciclo, cuando se registra la primera asignación, entonces la rúbrica queda Congelada.
- CA-16.6 Reasignación. Dada una postulación con una evaluación Anulada por conflicto y una válida, cuando se consulta la bandeja, entonces aparece como "Requiere reasignación".

**Bitácora:** EvaluadorAsignado, ExcepcionDeEvaluadorUnicoAutorizada (con justificación). **Notificación:** al Evaluador, postulaciones asignadas y fecha límite (los recordatorios previos al cierre son del Área 6, RF-31).

## HU-17: Declarar conflicto de interés antes de evaluar

- **RF:** RF-06 (y regla transversal de conflicto; RF-39 en Área 7 cubre la declaración del coordinador)
- **Prioridad:** Debe tener
- **Actor principal:** Miembro del comité evaluador
- **Secundario:** Coordinador de programa (notificado)
- **Reglas:** RN-02, RD-07, RN-03

Como Miembro del comité evaluador, quiero declarar si tengo o no un conflicto de interés con el postulante antes de ver su expediente, para que mi participación sea imparcial y quede constancia de ello.

**Requisito OpenSpec:** El sistema MUST exigir al evaluador una declaración de conflicto de interés (con o sin conflicto) antes de mostrarle el expediente de una postulación asignada; si declara conflicto, MUST anular su evaluación, retirarle el acceso y alertar al Coordinador para reasignar.

**Precondiciones:** el evaluador tiene una evaluación Asignada de la postulación; el periodo de revisión no está cerrado.

### Flujo principal

1. El Evaluador abre su bandeja y selecciona una postulación asignada.
2. El sistema muestra solo el nombre del postulante, su universidad y su carrera, y pide la declaración de conflicto de interés.
3. El Evaluador declara No tengo conflicto de interés con este postulante y confirma.
4. El sistema registra la declaración con fecha y hora (DeclaracionSinConflictoRegistrada).
5. El sistema muestra el expediente y la rúbrica para evaluar (HU-18). Fin.

### Flujos alternos

- FA-1 Declara conflicto (paso 3): el Evaluador elige Tengo conflicto de interés, selecciona la causa (parentesco, relación académica, relación laboral, relación personal u otra) y escribe una explicación breve. El sistema pide confirmar que la acción no se puede deshacer. Al confirmar: registra ConflictoDeInteresDeclarado, cambia la evaluación a Anulada, retira la postulación de su bandeja, no le muestra el expediente y notifica al Coordinador que debe reasignarla (HU-16, FA-3). Fin.
- FA-2 Conflicto descubierto después (paso 5 o posterior): con la evaluación En borrador o Enviada y el periodo de revisión abierto, el Evaluador declara conflicto desde la postulación. Se aplica FA-1 y, si estaba Enviada, su puntaje deja de contar para el consolidado (RD-07). Fin.
- FA-3 Explicación vacía (FA-1): el sistema no registra y pide la explicación. Retoma en FA-1.
- FA-4 Cancelar (FA-1): el Evaluador no confirma; vuelve a la declaración. Retoma en el paso 2.
- FA-5 Periodo de revisión cerrado: el sistema ya no permite declarar sobre ese ciclo y sugiere informar al Coordinador por mensajería. Fin.

**Postcondiciones:** existe una declaración registrada por cada evaluador que vio un expediente; con conflicto, la evaluación queda Anulada y la postulación pendiente de reasignación.

### Criterios de aceptación

- CA-17.1 Declaración previa. Dada una evaluación Asignada, cuando el evaluador abre la postulación, entonces no ve el expediente ni la rúbrica hasta registrar su declaración.
- CA-17.2 Sin conflicto. Dada la declaración "sin conflicto", cuando se confirma, entonces queda en bitácora con evaluador, postulación, fecha y hora, y se muestra el expediente.
- CA-17.3 Con conflicto. Dada la declaración "con conflicto" por parentesco, cuando se confirma, entonces la evaluación queda Anulada, la postulación sale de su bandeja y el Coordinador recibe la alerta de reasignación.
- CA-17.4 Conflicto tras enviar. Dada una evaluación Enviada con el periodo de revisión abierto, cuando el evaluador declara conflicto, entonces la evaluación queda Anulada y no cuenta para el consolidado.
- CA-17.5 Exclusión futura. Dado un conflicto declarado con un postulante, cuando se asignan evaluadores a cualquier otra postulación de ese mismo postulante en el ciclo, entonces ese miembro no aparece como opción.
- CA-17.6 Bitácora inmutable. Dada una declaración registrada, cuando cualquier usuario intenta editarla o borrarla, entonces no se permite.

**Bitácora:** DeclaracionSinConflictoRegistrada, ConflictoDeInteresDeclarado (causa y explicación), EvaluacionAnulada. **Notificación:** al Coordinador, "postulación requiere reasignación por conflicto de interés".

Por qué la declaración es obligatoria aunque no haya conflicto: la regla transversal del PRD dice que quien tiene poder de decisión "debe declarar un conflicto de interés antes de participar". Registrar también la ausencia de conflicto deja evidencia verificable de que la regla se cumplió.

## HU-18: Registrar la evaluación de una postulación

- **RF:** RF-08
- **Prioridad:** Debe tener
- **Actor principal:** Miembro del comité evaluador
- **Reglas:** RN-08, RN-02, RN-03; consistencia bajo concurrencia (RNF)

Como Miembro del comité evaluador, quiero puntuar y comentar cada criterio de la rúbrica de una postulación asignada, sin ver las puntuaciones de los demás, para emitir una evaluación independiente.

**Requisito OpenSpec:** El sistema MUST aceptar el envío de una evaluación solo si todos los criterios de la rúbrica tienen una puntuación dentro de su rango y un comentario, y MUST NOT mostrar a un evaluador las puntuaciones ni comentarios de otros evaluadores mientras el periodo de revisión esté abierto.

**Precondiciones:** el evaluador tiene una evaluación Asignada o En borrador de la postulación; registró su declaración sin conflicto (HU-17); el periodo de revisión está abierto.

### Flujo principal

1. El Evaluador abre la postulación desde su bandeja.
2. El sistema muestra el expediente (datos de la postulación y documentos) y la rúbrica: cada criterio con su descripción, su rango y un campo de comentario. No muestra puntuaciones de otros evaluadores.
3. El Evaluador asigna una puntuación y escribe un comentario por cada criterio.
4. El Evaluador elige Enviar evaluación.
5. El sistema valida que todos los criterios tengan puntuación dentro de su rango y comentario no vacío.
6. El sistema pide confirmar que, una vez enviada, la evaluación no se puede modificar.
7. El Evaluador confirma.
8. El sistema calcula el puntaje del evaluador (fórmula de las convenciones), cambia la evaluación a Enviada y registra EvaluacionEnviada.
9. El sistema muestra la postulación como evaluada en la bandeja del Evaluador. Fin.

### Flujos alternos

- FA-1 Guardar borrador (paso 4): el Evaluador elige Guardar borrador; el sistema guarda lo ingresado sin validar completitud y deja la evaluación En borrador. Fin.
- FA-2 Criterio sin puntuación o sin comentario (paso 5): el sistema no envía, señala los criterios incompletos y muestra "Debe puntuar y comentar todos los criterios antes de enviar". Retoma en el paso 3.
- FA-3 Puntuación fuera de rango (paso 5): el sistema rechaza el valor e indica el rango permitido del criterio. Retoma en el paso 3.
- FA-4 Periodo de revisión cerrado (paso 4): el sistema no permite enviar ni guardar e informa que la revisión del ciclo terminó. Fin.
- FA-5 Doble envío (paso 8): si la misma evaluación se envía dos veces (doble clic o dos pestañas), solo el primer envío tiene efecto; el segundo informa que ya fue enviada. Fin.
- FA-6 Evaluación anulada mientras evaluaba (paso 8): si la evaluación pasó a Anulada (HU-14 FA-3 o HU-17), el sistema rechaza el envío. Fin.

**Postcondiciones:** evaluación Enviada con su puntaje de evaluador, inmodificable.

### Criterios de aceptación

- CA-18.1 Envío válido. Dada una rúbrica de 3 criterios con rango 0–10 y pesos 40, 40 y 20, cuando el evaluador envía notas 8, 6 y 10 con comentarios, entonces la evaluación queda Enviada con puntaje 76,00.
- CA-18.2 Criterio faltante. Dada una evaluación con un criterio sin puntuar, cuando se envía, entonces se rechaza y sigue En borrador o Asignada.
- CA-18.3 Fuera de rango. Dado un criterio con rango 0–10, cuando se ingresa 12, entonces se rechaza.
- CA-18.4 Ciego entre evaluadores. Dadas dos evaluaciones de la misma postulación, una Enviada, cuando el otro evaluador abre la postulación con el periodo abierto, entonces no ve la puntuación ni el comentario de la primera.
- CA-18.5 Inmodificable. Dada una evaluación Enviada, cuando el evaluador intenta cambiar una puntuación, entonces se rechaza.
- CA-18.6 Concurrencia. Dados dos evaluadores que envían a la vez sus evaluaciones de la misma postulación, entonces ambas quedan Enviadas de forma independiente y ninguna sobrescribe a la otra.

**Bitácora:** EvaluacionEnviada (evaluador, postulación, puntaje, fecha y hora; las notas quedan en la evaluación, no en la bitácora visible a otros). **Notificación:** ninguna.

Nota sobre la justificación por criterio: el PRD pide "puntuar y comentar"; exigir un comentario en cada criterio es regla derivada del equipo, pensada para que una discrepancia (HU-21) pueda revisarse con fundamentos.

## HU-19: Cerrar el periodo de revisión del ciclo

- **RF:** RF-08
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Miembro del comité evaluador (notificado)
- **Reglas:** RN-07, RN-08, RN-03

Como Coordinador de programa, quiero cerrar el periodo de revisión del ciclo cuando todas las evaluaciones están enviadas, para habilitar la consolidación y que los evaluadores puedan ver las puntuaciones cruzadas.

**Requisito OpenSpec:** El sistema MUST permitir cerrar el periodo de revisión solo cuando cada postulación En evaluación del ciclo tiene al menos dos evaluaciones Enviadas (o una, con excepción autorizada) y ninguna evaluación válida pendiente; al cerrarlo MUST impedir nuevos envíos y MUST habilitar la visibilidad cruzada de puntuaciones.

**Precondiciones:** el periodo de revisión del ciclo está abierto; el Coordinador es responsable del programa.

### Flujo principal

1. El Coordinador abre el avance de revisión del ciclo.
2. El sistema muestra, por postulación, cuántas evaluaciones están Asignadas, En borrador, Enviadas y Anuladas, sin mostrar puntuaciones.
3. El Coordinador elige Cerrar periodo de revisión.
4. El sistema verifica que no haya evaluaciones válidas Asignadas o En borrador y que cada postulación tenga el mínimo de evaluaciones Enviadas.
5. El sistema pide confirmación, advirtiendo que no se aceptarán más evaluaciones.
6. El Coordinador confirma.
7. El sistema cierra el periodo de revisión y registra PeriodoDeRevisionCerrado.
8. El sistema habilita para cada evaluador la consulta de las puntuaciones y comentarios de los demás evaluadores de las postulaciones que evaluó, y para el Coordinador la de todas.
9. El sistema notifica a los evaluadores del ciclo el cierre. Fin.

### Flujos alternos

- FA-1 Evaluaciones pendientes (paso 4): el sistema no cierra y muestra "Existen {N} evaluaciones pendientes de envío" con la lista de postulaciones y evaluadores. Fin.
- FA-2 Postulación bajo el mínimo (paso 4): una postulación tiene menos evaluaciones Enviadas de las requeridas (por ejemplo, tras una anulación por conflicto). El sistema no cierra y la marca como "Requiere reasignación" (HU-16, FA-3). Fin.
- FA-3 Fecha límite de revisión vencida con pendientes: al llegar la fecha límite fijada en HU-16, el sistema notifica al Coordinador las evaluaciones pendientes; el periodo no se cierra solo. Fin.
- FA-4 Cancelar (paso 6): no se cierra nada. Fin.

**Postcondiciones:** periodo de revisión cerrado; evaluaciones inmodificables; consolidación habilitada (HU-20).

### Criterios de aceptación

- CA-19.1 Cierre válido. Dado un ciclo cuyas postulaciones tienen todas al menos dos evaluaciones Enviadas y ninguna pendiente, cuando el Coordinador cierra la revisión, entonces queda cerrada y los evaluadores son notificados.
- CA-19.2 Pendientes bloquean. Dada una evaluación En borrador, cuando el Coordinador intenta cerrar, entonces no se cierra y se informa la cantidad de pendientes.
- CA-19.3 Visibilidad cruzada. Dado el periodo cerrado, cuando un evaluador abre una postulación que evaluó, entonces ve las puntuaciones y comentarios de los otros evaluadores de esa postulación.
- CA-19.4 Sin acceso a lo no evaluado. Dado el periodo cerrado, cuando un evaluador intenta ver puntuaciones de una postulación que no evaluó, entonces se le niega el acceso.
- CA-19.5 Sin nuevos envíos. Dado el periodo cerrado, cuando un evaluador intenta enviar una evaluación, entonces se rechaza.
- CA-19.6 Coordinador sin puntuaciones antes del cierre. Dado el periodo abierto, cuando el Coordinador consulta el avance, entonces ve cantidades por estado pero no puntuaciones.

**Bitácora:** PeriodoDeRevisionCerrado. **Notificación:** a los Evaluadores del ciclo, cierre de la revisión.

Nota: que el Coordinador tampoco vea puntuaciones antes del cierre es regla derivada: evita que sus decisiones de reasignación se vean influidas por resultados parciales.

## HU-20: Consolidar las puntuaciones y emitir el ranking

- **RF:** RF-09
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Sistema (calcula); Postulante (notificado del resultado si queda Rechazada)
- **Reglas:** RN-09, RN-10, RD-07, RD-08, RN-03

Como Coordinador de programa, quiero que el sistema consolide las evaluaciones y me proponga el ranking con su línea de corte por cupo y presupuesto, para emitir la lista de postulantes seleccionados del ciclo.

**Requisito OpenSpec:** El sistema MUST calcular el puntaje consolidado de cada postulación con el método declarado, MUST ordenar de mayor a menor, MUST ubicar la línea de corte donde se agote el cupo del ciclo o el presupuesto disponible del programa, y MUST impedir emitir el ranking mientras haya discrepancias o empates en la línea de corte sin resolver.

**Precondiciones:** el periodo de revisión está cerrado (HU-19); el Coordinador es responsable del programa.

### Flujo principal

1. El Coordinador elige Consolidar evaluaciones en el ciclo.
2. El sistema calcula el puntaje consolidado de cada postulación En evaluación (promedio de sus evaluaciones Enviadas, sin las Anuladas).
3. El sistema ejecuta la detección de discrepancias (HU-21).
4. El sistema ordena las postulaciones de mayor a menor puntaje consolidado.
5. Si la rúbrica tiene puntaje mínimo de aprobación, el sistema marca las que quedan por debajo (RD-08).
6. El sistema recorre el orden y acumula, por cada postulación, un cupo y el monto estimado de su beca según la cobertura del programa; ubica la línea de corte en la última postulación que todavía cabe en el cupo del ciclo y en el presupuesto disponible del programa (Área 3).
7. El sistema guarda el ranking como Preliminar y lo muestra: posición, postulante, puntaje consolidado, marca de discrepancia, monto estimado, posición respecto de la línea de corte y cupo y presupuesto restantes.
8. El Coordinador revisa y elige Emitir ranking, indicando la fecha de vigencia de la lista de espera.
9. El sistema verifica que no haya discrepancias ni empates en la línea de corte sin resolver.
10. El sistema cambia el ranking a Emitido y registra RankingEmitido. Las postulaciones dentro de la línea de corte quedan como seleccionadas para el otorgamiento (Área 3); las de debajo forman la lista de espera (HU-24); las marcadas bajo el puntaje mínimo pasan a Rechazada y se les notifica. Fin.

### Flujos alternos

- FA-1 Revisión abierta (paso 1): el sistema no consolida e informa que primero debe cerrarse el periodo de revisión (HU-19). Fin.
- FA-2 Discrepancias sin resolver (paso 9): el sistema no emite y lista las postulaciones En discrepancia (HU-22). Retoma en el paso 7.
- FA-3 Empate en la línea de corte (paso 6 o 9): dos o más postulaciones con el mismo puntaje compiten por el último cupo o por el presupuesto restante. El sistema las marca y no emite hasta resolverlo (HU-23). Retoma en el paso 7.
- FA-4 Presupuesto insuficiente antes de agotar el cupo (paso 6): la siguiente postulación no cabe en el presupuesto aunque quede cupo. El sistema ubica ahí la línea de corte y lo indica como caso límite que el Coordinador puede resolver (HU-23). Continúa en el paso 7.
- FA-5 Sin cupo ni presupuesto (paso 6): el sistema ubica la línea de corte antes de la primera posición y alerta "Sin cupo o presupuesto disponible para otorgar becas en este ciclo". Continúa en el paso 7.
- FA-6 Recalcular un ranking Preliminar: tras resolver discrepancias o empates, el sistema recalcula los pasos 2 a 7. Un ranking Emitido no se recalcula. Fin.

**Postcondiciones:** ranking Emitido inmodificable, con línea de corte, seleccionadas, lista de espera y fecha de vigencia de la lista. La postulación seleccionada sigue En evaluación hasta que se emita su oferta y pase a Otorgada (Área 3).

### Criterios de aceptación

- CA-20.1 Consolidado. Dadas dos evaluaciones Enviadas de 76,00 y 82,00 y una Anulada de 40,00, cuando se consolida, entonces el puntaje consolidado es 79,00.
- CA-20.2 Orden. Dadas postulaciones con 79,00, 85,50 y 70,25, cuando se consolida, entonces el orden es 85,50; 79,00; 70,25.
- CA-20.3 Corte por cupo. Dado un cupo de 2 y presupuesto suficiente, cuando se consolida, entonces la línea de corte queda después de la segunda posición.
- CA-20.4 Corte por presupuesto. Dado un cupo de 5, un presupuesto disponible de 3.000 y becas estimadas de 1.000 cada una, cuando se consolida, entonces la línea de corte queda después de la tercera posición.
- CA-20.5 Bloqueo por discrepancia. Dada una postulación En discrepancia sin resolver, cuando el Coordinador intenta emitir, entonces no se emite.
- CA-20.6 Puntaje mínimo. Dado un puntaje mínimo de 60 y una postulación con 55,00, cuando se emite el ranking, entonces esa postulación pasa a Rechazada y no entra a la lista de espera.
- CA-20.7 Inmutable. Dado un ranking Emitido, cuando se intenta recalcular o reordenar, entonces se rechaza.

**Bitácora:** RankingConsolidado, RankingEmitido (línea de corte, cupo y presupuesto usados), PostulacionRechazada (por puntaje mínimo). Notificaciones: al Postulante Rechazado ("resultado de evaluación", RF-29); el resultado de las seleccionadas se comunica con la carta de otorgamiento (Área 3).

Nota: la línea de corte solo consulta el presupuesto disponible; la reserva real del monto ocurre al emitir cada carta de otorgamiento (Área 3), que vuelve a validar el presupuesto.

## HU-21: Detectar discrepancia entre evaluadores

- **RF:** RF-09
- **Prioridad:** Debe tener
- **Actor principal:** Sistema
- **Secundario:** Coordinador de programa (notificado)
- **Disparador:** la consolidación del ciclo (HU-20, paso 3)
- **Reglas:** RN-09, RN-03; umbral de discrepancia configurado en la rúbrica (HU-15)

Como Sistema, quiero marcar las postulaciones cuyos evaluadores difieren más que el umbral del programa, para que el Coordinador las revise antes de que el ranking decida sobre ellas.

**Requisito OpenSpec:** El sistema MUST marcar En discrepancia toda postulación cuya diferencia entre el mayor y el menor puntaje de evaluador supere el umbral de discrepancia de la rúbrica del ciclo, y MUST notificarlo al Coordinador.

**Precondiciones:** el periodo de revisión está cerrado; la rúbrica del ciclo tiene umbral de discrepancia.

### Flujo principal

1. Durante la consolidación, el sistema toma los puntajes de las evaluaciones Enviadas de cada postulación.
2. El sistema calcula la discrepancia: mayor puntaje menos menor puntaje.
3. La discrepancia supera el umbral.
4. El sistema marca la postulación En discrepancia, guarda la discrepancia calculada y registra DiscrepanciaDetectada.
5. Al terminar, el sistema notifica al Coordinador la lista de postulaciones En discrepancia con su discrepancia y el umbral. Fin.

### Flujos alternos

- FA-1 Dentro del umbral (paso 3): discrepancia menor o igual al umbral; no se marca. Continúa con la siguiente postulación.
- FA-2 Una sola evaluación (paso 1): con excepción de evaluador único no hay discrepancia que medir; no se marca. Continúa con la siguiente.
- FA-3 Recalculo (HU-20, FA-6): si se agregó una evaluación por resolución de discrepancia (HU-22), la marca se evalúa de nuevo solo si el Coordinador no la resolvió por decisión justificada. Fin.

**Postcondiciones:** cada postulación con discrepancia sobre el umbral tiene la marca y no puede quedar en un ranking emitido sin resolverse.

### Criterios de aceptación

- CA-21.1 Supera el umbral. Dado un umbral de 20 y evaluaciones de 85,00 y 60,00, cuando se consolida, entonces la postulación queda En discrepancia con discrepancia 25,00.
- CA-21.2 Igual al umbral. Dado un umbral de 20 y evaluaciones de 80,00 y 60,00, cuando se consolida, entonces no se marca.
- CA-21.3 Tres evaluaciones. Dado un umbral de 20 y evaluaciones de 70,00, 75,00 y 95,00, cuando se consolida, entonces se marca con discrepancia 25,00.
- CA-21.4 Notificación. Dadas dos postulaciones marcadas, cuando termina la consolidación, entonces el Coordinador recibe una alerta con ambas.
- CA-21.5 No es estado. Dada una postulación En discrepancia, cuando se consulta su estado, entonces sigue siendo En evaluación.

**Bitácora:** DiscrepanciaDetectada (postulación, puntajes, discrepancia, umbral). **Notificación:** al Coordinador.

## HU-22: Resolver una discrepancia

- **RF:** RF-09
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Miembro del comité evaluador (si se pide una evaluación adicional)
- **Reglas:** RN-02, RN-03, RN-09

Como Coordinador de programa, quiero resolver una postulación en discrepancia pidiendo una evaluación adicional o confirmando su puntaje con una justificación, para que pueda entrar al ranking emitido.

**Requisito OpenSpec:** El sistema MUST permitir quitar la marca En discrepancia solo de dos formas: con una evaluación adicional Enviada de otro miembro del comité, o con una decisión justificada del Coordinador que confirma el puntaje consolidado; y MUST NOT permitir modificar ni descartar evaluaciones ya enviadas para resolverla.

**Precondiciones:** la postulación está marcada En discrepancia; el ranking del ciclo está Preliminar; el Coordinador no tiene conflicto declarado con el postulante.

Flujo principal (evaluación adicional)

1. El Coordinador abre la postulación En discrepancia y ve las evaluaciones con sus puntajes y comentarios.
2. El Coordinador elige Pedir evaluación adicional, selecciona un miembro activo del comité que no la haya evaluado y no tenga conflicto, y fija una fecha límite.
3. El sistema crea una evaluación Asignada para ese miembro como excepción al periodo de revisión cerrado, registra EvaluacionAdicionalSolicitada y notifica al miembro.
4. El miembro declara su conflicto (HU-17) y envía la evaluación (HU-18); para él, el expediente se muestra sin las puntuaciones previas.
5. El sistema recalcula el consolidado con todas las evaluaciones Enviadas, quita la marca, registra DiscrepanciaResuelta (forma: evaluación adicional) y recalcula el ranking Preliminar (HU-20, FA-6). Fin.

### Flujos alternos

- FA-1 Confirmar con decisión justificada (paso 2): el Coordinador elige Confirmar puntaje y escribe la justificación (por ejemplo, los comentarios explican la diferencia). El sistema quita la marca sin cambiar el consolidado y registra DiscrepanciaResuelta (forma: decisión justificada) con la justificación. Fin.
- FA-2 Sin justificación (FA-1): el sistema no resuelve y pide la justificación. Retoma en FA-1.
- FA-3 Sin miembros disponibles (paso 2): todos los miembros activos ya la evaluaron o tienen conflicto. El sistema solo ofrece FA-1 o incorporar un miembro (HU-14). Fin.
- FA-4 La evaluación adicional no llega a tiempo (paso 4): al vencer su fecha límite, el sistema avisa al Coordinador; la marca sigue y el ranking no puede emitirse. Retoma en el paso 2 o en FA-1.
- FA-5 Intento de editar o descartar una evaluación (paso 1): el sistema no lo permite. Fin.

**Postcondiciones:** postulación sin marca de discrepancia y con la forma de resolución en bitácora.

### Criterios de aceptación

- CA-22.1 Evaluación adicional. Dada una postulación con 85,00 y 60,00 En discrepancia, cuando un tercer evaluador envía 70,00, entonces el consolidado es 71,67 y la marca se quita.
- CA-22.2 Decisión justificada. Dada una postulación En discrepancia, cuando el Coordinador confirma el puntaje con justificación, entonces la marca se quita, el consolidado no cambia y la justificación queda en bitácora.
- CA-22.3 Sin justificación. Dada una confirmación sin justificación, cuando se guarda, entonces no se resuelve.
- CA-22.4 Evaluaciones intocables. Dada una evaluación Enviada, cuando el Coordinador intenta modificarla o excluirla, entonces se rechaza.
- CA-22.5 Evaluador adicional ciego. Dada una evaluación adicional asignada, cuando el miembro abre la postulación, entonces no ve las puntuaciones de las evaluaciones anteriores.

**Bitácora:** EvaluacionAdicionalSolicitada, DiscrepanciaResuelta (forma y justificación). **Notificación:** al Miembro asignado para la evaluación adicional, con su fecha límite.

## HU-23: Resolver empates y casos límite en la línea de corte

- **RF:** RF-10
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa o Jefatura del comité
- **Reglas:** RN-09, RN-10, RN-02, RN-03

Como Coordinador de programa o Jefatura del comité, quiero decidir con justificación quién ocupa los últimos cupos cuando hay un empate en la línea de corte o el presupuesto no alcanza para lo que sugiere el ranking, para cerrar la selección con una decisión trazable.

**Requisito OpenSpec:** El sistema MUST exigir una decisión justificada del Coordinador o de la Jefatura del comité para cada cupo en disputa en la línea de corte, MUST NOT seleccionar más postulaciones que cupos ni comprometer más que el presupuesto disponible, y MUST llevar las no seleccionadas a la lista de espera.

Casos que cubre: (a) empate: M postulaciones con igual puntaje consolidado compiten por N cupos restantes, con M > N; (b) presupuesto insuficiente: queda cupo, pero el monto de la siguiente postulación supera el presupuesto restante.

**Precondiciones:** el ranking está Preliminar con un caso límite marcado (HU-20, FA-3 o FA-4); quien decide no tiene conflicto declarado con los postulantes involucrados.

Flujo principal (empate)

1. El Coordinador o la Jefatura abre el ranking Preliminar y elige Resolver caso límite.
2. El sistema muestra las postulaciones empatadas, su puntaje, sus evaluaciones con comentarios, el monto estimado y los N cupos en disputa.
3. El decisor selecciona exactamente N postulaciones.
4. El sistema exige una justificación por cada postulación seleccionada.
5. El decisor escribe las justificaciones y confirma.
6. El sistema valida que la selección quepa en el cupo y en el presupuesto restantes.
7. El sistema ubica las seleccionadas dentro de la línea de corte y las demás empatadas al inicio de la lista de espera, en el orden que indique el decisor; registra CasoLimiteResuelto. Fin.

### Flujos alternos

- FA-1 Presupuesto insuficiente (paso 2): el sistema muestra la postulación que no cabe, el presupuesto restante y las siguientes del ranking cuyo monto sí cabe. El decisor elige: dejar el cupo sin asignar o seleccionar una postulación posterior que sí cabe, y lo justifica. La postulación que no cabe queda primera en la lista de espera. Continúa en el paso 6.
- FA-2 Cantidad distinta de N (paso 3): el sistema no permite seleccionar más ni menos de N. Retoma en el paso 3.
- FA-3 Justificación vacía (paso 5): el sistema muestra "Es obligatorio justificar la decisión final" y no guarda. Retoma en el paso 4.
- FA-4 Conflicto de interés (paso 1): si el decisor tiene conflicto con alguno de los postulantes involucrados, el sistema no le permite decidir; debe hacerlo el otro rol (Coordinador o Jefatura). Fin.
- FA-5 Excede el presupuesto (paso 6): la selección supera el presupuesto restante; el sistema la rechaza e indica el monto disponible. Retoma en el paso 3.

**Postcondiciones:** ranking Preliminar sin casos límite pendientes, listo para emitirse (HU-20, paso 8).

### Criterios de aceptación

- CA-23.1 Empate resuelto. Dados 3 postulantes con 78,50 y 1 cupo restante, cuando el Coordinador selecciona uno con justificación, entonces ese queda dentro del corte y los otros dos encabezan la lista de espera.
- CA-23.2 Selección exacta. Dado 1 cupo en disputa, cuando se intenta seleccionar 2, entonces se rechaza.
- CA-23.3 Justificación obligatoria. Dada una selección sin justificación, cuando se confirma, entonces no se guarda.
- CA-23.4 Presupuesto insuficiente. Dado 1 cupo, presupuesto restante de 800 y la siguiente postulación de 1.000, cuando la Jefatura elige una posterior de 700 con justificación, entonces esa queda dentro del corte y la de 1.000 queda primera en la lista de espera.
- CA-23.5 Jefatura habilitada. Dado un miembro designado como Jefatura del comité, cuando resuelve un caso límite, entonces la decisión se acepta; dado un miembro sin jefatura, se le niega el acceso.
- CA-23.6 Trazabilidad. Dada una decisión de caso límite, entonces la bitácora registra decisor, rol, postulaciones involucradas, seleccionadas y justificaciones.

**Bitácora:** CasoLimiteResuelto (tipo de caso, decisor y rol, seleccionadas, justificaciones). **Notificación:** ninguna (el resultado se comunica al emitir el ranking y con la carta de otorgamiento).

## HU-24: Conformar y usar la lista de espera

- **RF:** RF-10 (y RF-16)
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Sistema (conforma y propone); Postulante (notificado)
- **Reglas:** RN-10, RN-09, RN-03

Como Coordinador de programa, quiero consultar la lista de espera del ciclo y recibir del sistema al siguiente postulante cuando se libera un cupo, para reasignar rápidamente los recursos si alguien rechaza su oferta.

**Requisito OpenSpec:** Al emitirse el ranking, el sistema MUST conformar la lista de espera con las postulaciones elegibles bajo la línea de corte en el orden del ranking, MUST conservar su posición sin cambiar el estado de la postulación, y cuando se libere cupo y presupuesto MUST proponer al Coordinador la primera postulación de la lista cuyo monto quepa.

**Precondiciones:** el ranking del ciclo está Emitido (HU-20).

### Flujo principal

1. Al emitirse el ranking, el sistema registra cada postulación bajo la línea de corte (y sobre el puntaje mínimo, si existe) en la lista de espera con su posición (1, 2, 3…), y registra ListaDeEsperaConformada.
2. El sistema notifica a cada postulante en lista de espera su posición y la fecha de vigencia de la lista. Su postulación sigue En evaluación.
3. Se libera cupo y presupuesto en el ciclo porque una oferta fue rechazada o expiró (HU-35, HU-36) o porque una beca de ese ciclo fue revocada (HU-48).
4. El sistema busca la primera postulación de la lista cuyo monto estimado quepa en el presupuesto liberado.
5. El sistema notifica al Coordinador la propuesta: postulante, posición, puntaje y monto, y registra PostulanteDeListaDeEsperaPropuesto.
6. El Coordinador emite la carta de otorgamiento para esa postulación (Área 3), que vuelve a validar cupo y presupuesto.
7. La postulación sale de la lista de espera y las siguientes conservan su orden relativo. Fin.

### Flujos alternos

- FA-1 Lista vacía (paso 4): no hay postulaciones en espera; el sistema reintegra el cupo y el presupuesto al disponible del programa y lo informa al Coordinador. Fin.
- FA-2 Ninguna cabe en el presupuesto liberado (paso 4): el sistema informa al Coordinador el monto liberado y el de la primera de la lista; el cupo queda disponible para una decisión de caso límite. Fin.
- FA-3 Lista vencida (paso 3): si ya pasó la fecha de vigencia, no se propone a nadie (HU-25). Fin.
- FA-4 Consulta (en cualquier momento): el Coordinador abre la lista y ve posición, postulante, puntaje, monto estimado y fecha de vigencia. Fin.
- FA-5 El Coordinador no emite la carta (paso 6): la propuesta sigue visible en su panel; el sistema no salta al siguiente sin una decisión del Coordinador. Fin.

**Postcondiciones:** lista de espera ordenada y vigente; cada llamado queda trazado desde la liberación del cupo hasta la nueva oferta.

### Criterios de aceptación

- CA-24.1 Conformación. Dado un ranking emitido con línea de corte en la posición 10 y 6 postulaciones debajo sobre el puntaje mínimo, cuando se emite, entonces la lista de espera tiene esas 6 en posiciones 1 a 6 y todas siguen En evaluación.
- CA-24.2 No es estado. Dada una postulación en lista de espera, cuando se consulta su estado, entonces es En evaluación.
- CA-24.3 Propuesta. Dada una oferta que expira y libera 1.000, cuando la primera de la lista tiene un monto de 1.000, entonces el Coordinador recibe la propuesta de esa postulación.
- CA-24.4 Salta la que no cabe. Dado un presupuesto liberado de 800, la primera de la lista con 1.000 y la segunda con 700, cuando se libera, entonces se propone la segunda.
- CA-24.5 Sin autoasignación. Dada una propuesta, cuando el Coordinador no actúa, entonces no se emite ninguna oferta automáticamente.
- CA-24.6 Notificación al postulante. Dada una postulación que entra a la lista de espera, entonces el postulante recibe su posición y la fecha de vigencia.

**Bitácora:** ListaDeEsperaConformada, PostulanteDeListaDeEsperaPropuesto. Notificaciones: al Postulante (posición en lista de espera) y al Coordinador (propuesta del siguiente).

Decisión de diseño (D-06): el sistema propone y el Coordinador emite; así el llamado pasa siempre por la validación de presupuesto de la carta y queda una decisión humana registrada.

## HU-25: Cerrar la lista de espera y pasar a Rechazada

- **RF:** RF-10 (y regla de estados del PRD)
- **Prioridad:** Debe tener
- **Actor principal:** Sistema (proceso programado)
- **Secundarios:** Postulante y Coordinador de programa (notificados)
- **Disparador:** llega la fecha de vigencia de la lista de espera fijada al emitir el ranking
- **Reglas:** RN-26, RN-03

Como Sistema, quiero pasar a Rechazada las postulaciones que siguen en la lista de espera cuando vence su vigencia, para que cada postulación del ciclo termine en un estado final del PRD.

**Requisito OpenSpec:** Al vencer la vigencia de la lista de espera, el sistema MUST cambiar a Rechazada cada postulación que siga en ella, con el motivo "No otorgada por falta de cupo o presupuesto", y MUST notificar a cada postulante.

**Precondiciones:** el ranking del ciclo está Emitido; la lista de espera tiene postulaciones.

### Flujo principal

1. El proceso programado detecta que llegó la fecha de vigencia de la lista de espera del ciclo.
2. El sistema cierra la lista de espera y registra ListaDeEsperaCerrada.
3. El sistema cambia cada postulación que seguía en la lista a Rechazada con el motivo "No otorgada por falta de cupo o presupuesto" y registra PostulacionRechazada por cada una.
4. El sistema notifica a cada postulante el resultado y el motivo.
5. El sistema notifica al Coordinador el cierre de la lista y la cantidad de postulaciones rechazadas. Fin.

### Flujos alternos

- FA-1 Lista vacía (paso 2): el sistema cierra la lista sin cambios de estado. Fin.
- FA-2 Oferta en curso (paso 3): una postulación propuesta cuya carta ya se emitió ya salió de la lista y está Otorgada; no se toca. Continúa con la siguiente.
- FA-3 Proceso interrumpido: al reanudarse, procesa solo las que siguen en la lista, sin repetir notificaciones. Retoma en el paso 3.

**Postcondiciones:** ninguna postulación del ciclo queda En evaluación: todas están Otorgada, Rechazada, No elegible o Retirada.

### Criterios de aceptación

- CA-25.1 Cierre. Dada una lista de espera con 4 postulaciones y vigencia hasta 2027-01-15, cuando llega esa fecha, entonces las 4 quedan Rechazadas con el motivo indicado.
- CA-25.2 Notificación. Dada una postulación que pasa a Rechazada por esta HU, entonces el postulante recibe un correo con el resultado y el motivo.
- CA-25.3 Otorgadas intactas. Dada una postulación llamada desde la lista que ya está Otorgada, cuando vence la vigencia, entonces sigue Otorgada.
- CA-25.4 Sin llamados posteriores. Dada una lista cerrada, cuando se libera un cupo, entonces el sistema no propone a nadie de esa lista.
- CA-25.5 Estados finales. Dado un ciclo con la lista de espera cerrada, entonces ninguna de sus postulaciones está En evaluación.

**Bitácora:** ListaDeEsperaCerrada, PostulacionRechazada (motivo, actor: Sistema). Notificaciones: al Postulante (resultado) y al Coordinador (resumen).

## HU-26: Registrar un programa de becas

- **RF:** RF-11
- **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Secundario:** Coordinador de programa (queda asignado como responsable)
- **Reglas:** RN-12, RD-09, RN-03

Como Dirección de la Fundación, quiero registrar un programa de becas con su tipo de cobertura, cupo, duración, donantes y aportes, para habilitar su estructura presupuestaria y asignarle un coordinador.

**Requisito OpenSpec:** El sistema MUST registrar un programa de becas solo con nombre único en el periodo académico, tipo de cobertura, cupo mayor que cero, duración en periodos, al menos un aporte de un donante registrado y un Coordinador responsable; y MUST calcular su presupuesto total como la suma de sus aportes.

**Precondiciones:** la Dirección inició sesión con verificación en dos pasos; existen el periodo académico, al menos un donante (HU-29) y al menos un usuario con rol de Coordinador de programa.

### Flujo principal

1. La Dirección elige Nuevo programa de becas.
2. El sistema solicita: nombre; descripción; periodo académico de inicio; tipo de cobertura (cobertura total, cobertura parcial con su porcentaje, o monto fijo por periodo); cupo de becarios; duración de la beca en periodos académicos; si permite acumulación con otras becas (RF-01); si exige compromiso firmado (RF-17); y el Coordinador responsable.
3. La Dirección agrega los donantes del programa y el aporte de cada uno para el periodo académico.
4. La Dirección elige Guardar.
5. El sistema valida: nombre único en el periodo; porcentaje entre 1 y 99 si la cobertura es parcial; monto mayor que cero si es fijo; cupo y duración mayores que cero; al menos un aporte mayor que cero de un donante activo.
6. El sistema calcula el presupuesto total como la suma de los aportes (RD-09).
7. El sistema registra el programa en estado En configuración, registra ProgramaDeBecaRegistrado y notifica al Coordinador responsable que debe completar la configuración (HU-27). Fin.

### Flujos alternos

- FA-1 Nombre repetido en el periodo (paso 5): el sistema no guarda y pide otro nombre. Retoma en el paso 2.
- FA-2 Sin aportes o con aporte en cero (paso 5): el sistema no guarda y pide al menos un aporte mayor que cero. Retoma en el paso 3.
- FA-3 Donante inactivo (paso 3): el sistema no ofrece donantes inactivos. Fin.
- FA-4 Cobertura inconsistente (paso 5): porcentaje fuera de 1–99 en cobertura parcial, o monto fijo vacío. El sistema señala el campo. Retoma en el paso 2.
- FA-5 Modificar un programa En configuración: la Dirección cambia los datos; se repiten las validaciones y se registra ProgramaDeBecaModificado. En un programa Vigente solo pueden agregarse aportes (HU-29) y aumentarse el cupo. Fin.
- FA-6 Cambiar el Coordinador responsable: la Dirección asigna otro Coordinador; el anterior pierde acceso a las acciones del programa y se registra CoordinadorDeProgramaAsignado. Fin.

**Postcondiciones:** programa En configuración con presupuesto total, cupo y Coordinador responsable.

### Criterios de aceptación

- CA-26.1 Registro válido. Dados dos donantes con aportes de 30.000 y 20.000, cuando la Dirección registra un programa de cobertura parcial al 50%, cupo 10 y duración 4 periodos, entonces queda En configuración con presupuesto total 50.000.
- CA-26.2 Sin aportes. Dado un programa sin aportes, cuando se guarda, entonces se rechaza.
- CA-26.3 Nombre único. Dado un programa "Beca Excelencia" en 2026-1, cuando se registra otro con el mismo nombre en 2026-1, entonces se rechaza.
- CA-26.4 Presupuesto derivado. Dado un programa con aportes de 30.000 y 20.000, cuando se intenta fijar el presupuesto total a mano en 60.000, entonces no se permite y el total sigue siendo 50.000.
- CA-26.5 Responsable asignado. Dado un programa registrado, entonces su Coordinador responsable recibe la notificación y es el único Coordinador que puede configurarlo.
- CA-26.6 Acceso. Dado un usuario sin rol de Dirección, cuando intenta registrar un programa, entonces se le niega el acceso.

**Bitácora:** ProgramaDeBecaRegistrado, ProgramaDeBecaModificado, CoordinadorDeProgramaAsignado. **Notificación:** al Coordinador responsable.

## HU-27: Configurar elegibilidad, permanencia y renovación del programa

- **RF:** RF-11 (y RF-14, RF-25, RF-26, RF-27)
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Dirección de la Fundación (recibe la solicitud de aprobación)
- **Reglas:** RN-12, RN-03

Como Coordinador de programa, quiero definir las universidades y carreras elegibles, las condiciones de permanencia, las reglas de renovación y los plazos del programa, para delimitar a quién se otorga la beca y qué debe cumplir para conservarla.

**Requisito OpenSpec:** El sistema MUST permitir al Coordinador responsable asociar al programa solo universidades aliadas con convenio Vigente y carreras de ese convenio, definir condiciones de permanencia con tipo, límite y consecuencia, y enviar el programa a aprobación solo cuando la configuración está completa.

**Precondiciones:** el programa está En configuración; el Coordinador es su responsable e inició sesión con verificación en dos pasos; existen universidades aliadas con convenio Vigente (HU-30).

### Flujo principal

1. El Coordinador abre el programa y elige Configurar programa.
2. El Coordinador selecciona una o varias universidades aliadas; el sistema ofrece solo las de convenio Vigente.
3. Para cada universidad, el Coordinador selecciona las carreras elegibles; el sistema ofrece solo las carreras de su convenio.
4. El Coordinador define las condiciones de permanencia. Para cada una indica nombre, tipo de dato (número, sí o no, archivo o texto), valor mínimo o máximo si aplica, si es obligatoria y la consecuencia por incumplimiento (llamado de atención, suspensión o revocación). El promedio mínimo es la condición base.
5. El Coordinador define las reglas de renovación: promedio mínimo para renovar, ventana de solicitud de renovación (días antes del cierre del periodo) y si existe excepción a la conclusión automática por no solicitar (RF-26).
6. El Coordinador define los plazos y parámetros: días para responder la oferta, días para entregar el compromiso (si se exige), duración máxima de una pausa (RF-27), fecha límite de entrega del reporte académico (días después del fin de cada periodo), días de antelación de los recordatorios (RF-30) y el texto de las obligaciones del compromiso.
7. El Coordinador elige Enviar a aprobación.
8. El sistema valida que haya al menos una universidad con al menos una carrera, al menos una condición de permanencia, todas las reglas de renovación y todos los plazos mayores que cero.
9. El sistema cambia el programa a Pendiente de aprobación, registra ConfiguracionDeProgramaEnviada y notifica a la Dirección (HU-28). Fin.

### Flujos alternos

- FA-1 Guardar sin enviar (paso 7): el Coordinador elige Guardar; el sistema guarda lo ingresado sin validar completitud y el programa sigue En configuración. Fin.
- FA-2 Universidad sin carreras (paso 8): el sistema señala la universidad y exige al menos una carrera. Retoma en el paso 3.
- FA-3 Condición inválida (paso 8): condición numérica sin límite, o sin consecuencia. El sistema la señala. Retoma en el paso 4.
- FA-4 Plazo en cero o vacío (paso 8): el sistema señala el plazo. Retoma en el paso 6.
- FA-5 Compromiso no exigido (paso 6): si el programa no exige compromiso (HU-26), el sistema no pide días ni texto del compromiso. Continúa en el paso 7.
- FA-6 Programa Vigente (paso 1): el sistema no permite cambiar estas condiciones si el programa tiene un ciclo Abierto o becas vigentes; para un cambio se requiere una nueva configuración aprobada que aplique desde el siguiente ciclo. Fin.

**Postcondiciones:** programa Pendiente de aprobación con su configuración completa.

### Criterios de aceptación

- CA-27.1 Configuración completa. Dado un programa En configuración, cuando el Coordinador asocia una universidad con dos carreras, define el promedio mínimo 15/20 con consecuencia "suspensión", las reglas de renovación y los plazos, y lo envía, entonces queda Pendiente de aprobación.
- CA-27.2 Solo convenios vigentes. Dada una universidad con convenio Vencido, cuando el Coordinador busca universidades, entonces no aparece.
- CA-27.3 Carreras del convenio. Dada una carrera que no está en el convenio, entonces no aparece para esa universidad.
- CA-27.4 Condición con consecuencia. Dada una condición sin consecuencia, cuando se envía a aprobación, entonces se rechaza.
- CA-27.5 Sin compromiso. Dado un programa que no exige compromiso, cuando se configura, entonces no se piden plazo ni texto del compromiso.
- CA-27.6 Alcance. Dado un Coordinador que no es responsable del programa, cuando intenta configurarlo, entonces se le niega el acceso.

**Bitácora:** ConfiguracionDeProgramaGuardada, ConfiguracionDeProgramaEnviada. **Notificación:** a la Dirección, programa pendiente de aprobación.

## HU-28: Aprobar la configuración del programa

- **RF:** RF-11 (actor Dirección: "aprueba configuraciones")
- **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Secundario:** Coordinador de programa (notificado)
- **Reglas:** RN-12, RN-03

Como Dirección de la Fundación, quiero aprobar o devolver con observaciones la configuración que envió el coordinador, para que solo operen programas revisados por la Dirección.

**Requisito OpenSpec:** El sistema MUST cambiar un programa a Vigente solo por aprobación de la Dirección desde Pendiente de aprobación, MUST exigir observaciones al devolverlo y MUST NOT permitir publicar ciclos de postulación de un programa que no esté Vigente.

**Precondiciones:** el programa está Pendiente de aprobación; la Dirección inició sesión con verificación en dos pasos.

### Flujo principal

1. La Dirección abre la bandeja Programas pendientes de aprobación.
2. El sistema muestra el resumen del programa: cobertura, cupo, duración, donantes y aportes, presupuesto total, universidades y carreras, condiciones de permanencia, reglas de renovación y plazos.
3. La Dirección elige Aprobar.
4. El sistema cambia el programa a Vigente, registra ProgramaDeBecaAprobado y notifica al Coordinador que ya puede publicar convocatorias (HU-03). Fin.

### Flujos alternos

- FA-1 Devolver con observaciones (paso 3): la Dirección elige Devolver y escribe las observaciones. El sistema cambia el programa a En configuración, registra ProgramaDeBecaDevuelto y notifica al Coordinador las observaciones. Fin.
- FA-2 Devolución sin observaciones (FA-1): el sistema no la registra y pide las observaciones. Retoma en FA-1.
- FA-3 Ciclo sobre un programa no vigente: si un Coordinador intenta publicar un ciclo de un programa En configuración o Pendiente de aprobación, el sistema lo rechaza. Fin.

**Postcondiciones:** programa Vigente (habilitado para convocatorias) o de vuelta En configuración con observaciones.

### Criterios de aceptación

- CA-28.1 Aprobación. Dado un programa Pendiente de aprobación, cuando la Dirección lo aprueba, entonces queda Vigente y el Coordinador es notificado.
- CA-28.2 Devolución. Dado un programa Pendiente de aprobación, cuando la Dirección lo devuelve con la observación "Falta la carrera de Derecho", entonces queda En configuración y el Coordinador recibe la observación.
- CA-28.3 Observación obligatoria. Dada una devolución sin observaciones, cuando se confirma, entonces no se registra.
- CA-28.4 Sin convocatoria antes de aprobar. Dado un programa En configuración, cuando se intenta publicar un ciclo, entonces se rechaza.
- CA-28.5 Solo Dirección. Dado un Coordinador, cuando intenta aprobar su propio programa, entonces se le niega el acceso.

**Bitácora:** ProgramaDeBecaAprobado, ProgramaDeBecaDevuelto (con observaciones). **Notificación:** al Coordinador responsable.

Nota: HU-03 gana una precondición: el programa debe estar Vigente para publicar un ciclo.

## HU-29: Registrar donantes y sus aportes

- **RF:** RF-13
- **Prioridad:** Debe tener
- **Actor principal:** Administrador financiero
- **Secundario:** Dirección de la Fundación (también puede registrar)
- **Reglas:** RN-12, RD-09, RD-10, RN-03

Como Administrador financiero, quiero registrar a los donantes o patrocinadores y cada aporte que hacen a un programa por periodo, para conservar el historial de fondos y mantener al día el presupuesto de cada programa.

**Requisito OpenSpec:** El sistema MUST registrar donantes con identificación fiscal única y MUST registrar cada aporte como un movimiento inmutable asociado a un donante, un programa y un periodo académico, sumando su monto al presupuesto total del programa.

**Precondiciones:** el usuario inició sesión con verificación en dos pasos y tiene rol de Administrador financiero o Dirección.

### Flujo principal

1. El Administrador financiero elige Nuevo donante.
2. El sistema solicita: nombre o razón social, tipo (empresa, egresado o persona), identificación fiscal (RIF o cédula), contacto (persona, correo y teléfono).
3. El Administrador completa los datos y guarda.
4. El sistema valida campos obligatorios, formato de identificación y que no exista otro donante con esa identificación.
5. El sistema registra el donante Activo y registra DonanteRegistrado.
6. El Administrador elige Registrar aporte para ese donante, selecciona el programa y el periodo académico e ingresa monto, fecha del aporte y referencia del acuerdo.
7. El sistema valida que el monto sea mayor que cero y que el programa y el periodo existan.
8. El sistema registra el aporte, recalcula el presupuesto total y el disponible del programa, y registra AporteRegistrado. Fin.

### Flujos alternos

- FA-1 Identificación duplicada (paso 4): el sistema no registra y ofrece abrir el donante existente. Fin.
- FA-2 Aporte a donante existente (paso 1): el Administrador busca al donante y va directo al paso 6. Continúa en el paso 6.
- FA-3 Monto inválido (paso 7): cero o negativo. El sistema no registra. Retoma en el paso 6.
- FA-4 Corregir un aporte: los aportes no se editan ni se borran (RD-10). El Administrador registra un ajuste (monto negativo o positivo) con justificación que referencia al aporte original. Si el ajuste dejaría el disponible del programa por debajo de cero, el sistema lo rechaza. Fin.
- FA-5 Desactivar un donante: el donante pasa a Inactivo; sus aportes se conservan y no se le pueden registrar aportes nuevos. Fin.
- FA-6 Actualizar contacto: se editan los datos de contacto (no la identificación) y se registra DonanteActualizado. Fin.

**Postcondiciones:** donante registrado; aportes inmutables por programa y periodo; presupuesto del programa actualizado.

### Criterios de aceptación

- CA-29.1 Donante único. Dado un donante con RIF J-12345678-9, cuando se registra otro con el mismo RIF, entonces se rechaza.
- CA-29.2 Aporte suma al presupuesto. Dado un programa con presupuesto total 50.000, cuando se registra un aporte de 10.000, entonces el presupuesto total pasa a 60.000.
- CA-29.3 Varios programas y varios donantes. Dado un donante con aportes a dos programas, y un programa con aportes de tres donantes, entonces cada aporte se consulta por donante, por programa y por periodo.
- CA-29.4 Inmutable. Dado un aporte registrado, cuando alguien intenta editar su monto o borrarlo, entonces se rechaza.
- CA-29.5 Ajuste que no deja saldo negativo. Dado un programa con disponible 5.000, cuando se registra un ajuste de −8.000, entonces se rechaza.
- CA-29.6 Acceso. Dado un Coordinador de programa, cuando intenta registrar un aporte, entonces se le niega el acceso.

**Bitácora:** DonanteRegistrado, DonanteActualizado, AporteRegistrado, AporteAjustado (con justificación). **Notificación:** ninguna.

## HU-30: Registrar una universidad aliada y su convenio

- **RF:** RF-14
- **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Secundario:** Sistema (vence el convenio en su fecha)
- **Reglas:** RN-12, RD-10, RN-03

Como Dirección de la Fundación, quiero registrar cada universidad aliada con su convenio, sus carreras elegibles, el costo de matrícula de referencia por periodo y su contacto designado, para que los programas y las postulaciones usen solo instituciones con convenio vigente.

**Requisito OpenSpec:** El sistema MUST registrar una universidad aliada solo con identificación legal única, un convenio con fecha de inicio y de fin, al menos una carrera con costo de matrícula de referencia mayor que cero para un periodo académico, un contacto designado y los datos bancarios de la universidad para el pago directo; y MUST cambiar el convenio a Vencido al pasar su fecha de fin.

**Precondiciones:** la Dirección inició sesión con verificación en dos pasos; existe el periodo académico al que se asociará el costo.

### Flujo principal

1. La Dirección elige Nueva universidad aliada.
2. El sistema solicita: nombre, identificación legal (RIF), términos del convenio (resumen y documento del convenio en PDF), fecha de inicio y fecha de fin del convenio, contacto designado (nombre, cargo, correo y teléfono) y datos bancarios de la universidad para el pago directo (banco, tipo de cuenta, número de cuenta y titular); y, si el convenio incluye intercambio de datos académicos, la dirección de su API y el formato y la escala de notas que usa (las credenciales se configuran como variables de entorno, nunca en la plataforma ni en el repositorio).
3. La Dirección agrega las carreras del convenio y, para cada una, el costo de matrícula de referencia del periodo académico indicado.
4. La Dirección elige Guardar.
5. El sistema valida identificación única, fecha de fin posterior a la de inicio, al menos una carrera y costos mayores que cero.
6. El sistema guarda el documento del convenio en Firebase, registra la universidad con su convenio Vigente (si la fecha actual está dentro de la vigencia) y registra UniversidadAliadaRegistrada.
7. La universidad queda disponible para el perfil de postulantes (HU-01) y para la configuración de programas (HU-27).
8. Al pasar la fecha de fin, el sistema cambia el convenio a Vencido, lo oculta para nuevos perfiles, programas y postulaciones, registra ConvenioVencido y notifica a la Dirección y a los Coordinadores de programas que la usan. Fin.

### Flujos alternos

- FA-1 Universidad duplicada (paso 5): el sistema no registra y ofrece abrir la existente. Fin.
- FA-2 Fechas o costos inválidos (paso 5): el sistema señala el campo. Retoma en el paso 2 o 3.
- FA-3 Renovar el convenio: la Dirección registra un nuevo convenio con nuevas fechas; el anterior se conserva en el historial y la universidad vuelve a estar disponible. Fin.
- FA-4 Agregar o retirar carreras: agregar una carrera exige su costo de referencia; retirar una carrera no afecta a becas vigentes en ella, pero impide nuevas postulaciones a esa carrera. Fin.
- FA-5 Vencimiento con becas vigentes (paso 8): las becas vigentes de becarios de esa universidad no cambian de estado por el vencimiento; la Dirección decide la renovación del convenio. Fin.

**Postcondiciones:** universidad aliada con convenio, carreras, costos por periodo y contacto designado.

### Criterios de aceptación

- CA-30.1 Registro válido. Dado un convenio del 2026-01-01 al 2028-12-31 con dos carreras de costo 1.200 en 2026-2, cuando la Dirección guarda, entonces la universidad queda con convenio Vigente.
- CA-30.2 Identificación única. Dada una universidad con RIF J-00012345-0, cuando se registra otra con el mismo RIF, entonces se rechaza.
- CA-30.3 Sin carreras. Dado un convenio sin carreras, cuando se guarda, entonces se rechaza.
- CA-30.4 Vencimiento. Dado un convenio con fin 2026-12-31, cuando llega el 2027-01-01, entonces queda Vencido y la universidad no aparece al registrar perfiles nuevos.
- CA-30.5 Documento en Firebase. Dado el PDF del convenio, cuando se guarda, entonces queda almacenado en el servicio de archivos de la Fundación y asociado a la universidad.

**Bitácora:** UniversidadAliadaRegistrada, ConvenioRenovado, ConvenioVencido, CarreraDelConvenioAgregada, CarreraDelConvenioRetirada. **Notificación:** a Dirección y Coordinadores al vencer un convenio.

Nota: el contacto designado es el Enlace de universidad aliada. Su integración como servicio externo para el reporte académico se especifica en el Área 5; aquí solo se registra quién es. Los datos bancarios de la universidad se usan en la modalidad Pago directo a la universidad (HU-42); cambiarlos exige código de un solo uso, igual que en HU-41.

## HU-31: Actualizar el costo de matrícula de referencia por periodo

- **RF:** RF-14
- **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Reglas:** RD-10, RN-03

Como Dirección de la Fundación, quiero registrar el costo de matrícula de referencia de cada carrera para un nuevo periodo académico, sin alterar los valores usados en periodos anteriores, para que los montos de las becas nuevas usen la tarifa vigente.

**Requisito OpenSpec:** El sistema MUST guardar cada costo de matrícula de referencia como un valor por universidad, carrera y periodo académico, MUST NOT modificar valores de un periodo que ya se usó en un cálculo, y MUST calcular cada monto con el costo del periodo al que corresponde.

**Precondiciones:** la universidad aliada tiene convenio Vigente; el periodo académico destino existe.

### Flujo principal

1. La Dirección abre la universidad aliada y elige Costos de matrícula de referencia.
2. El sistema muestra, por carrera, el historial de costos por periodo académico.
3. La Dirección elige Registrar costo para un periodo, selecciona el periodo (por ejemplo, 2027-1) e ingresa el costo de cada carrera.
4. El sistema valida que cada costo sea mayor que cero y que no exista ya un costo de esa carrera para ese periodo.
5. El sistema registra los costos y CostoDeMatriculaRegistrado.
6. Las ofertas, renovaciones y montos de ese periodo usan desde ahora el nuevo costo; los cálculos de periodos anteriores conservan el suyo. Fin.

### Flujos alternos

- FA-1 Costo ya registrado para el periodo (paso 4): si ese costo aún no se usó en ninguna oferta, renovación ni desembolso, la Dirección puede corregirlo con justificación (CostoDeMatriculaCorregido). Si ya se usó, el sistema rechaza el cambio e informa que ese periodo ya tiene cálculos asociados. Fin.
- FA-2 Costo inválido (paso 4): cero o negativo. El sistema señala la carrera. Retoma en el paso 3.
- FA-3 Periodo sin costo: si al calcular un monto de cobertura total o parcial no existe costo para ese periodo, el sistema bloquea la operación que lo necesita (oferta o renovación) y alerta a la Dirección. Fin.

**Postcondiciones:** costo por periodo registrado; historial intacto.

### Criterios de aceptación

- CA-31.1 Nuevo periodo. Dado un costo de 1.200 en 2026-2, cuando se registra 1.350 para 2027-1, entonces ambos quedan en el historial.
- CA-31.2 Valor histórico intacto. Dada una beca ofertada en 2026-2 con monto calculado sobre 1.200, cuando se registra el costo de 2027-1, entonces el monto de 2026-2 sigue basado en 1.200.
- CA-31.3 Periodo nuevo usa la tarifa nueva. Dada una cobertura total, cuando se emite una oferta en 2027-1, entonces su monto es 1.350.
- CA-31.4 Sin edición de valores usados. Dado un costo de 2026-2 usado en una oferta, cuando se intenta cambiar, entonces se rechaza.
- CA-31.5 Falta de costo. Dado un programa de cobertura total sin costo para 2027-1, cuando se intenta emitir una oferta en 2027-1, entonces se bloquea y se alerta a la Dirección.

**Bitácora:** CostoDeMatriculaRegistrado, CostoDeMatriculaCorregido. **Notificación:** a la Dirección cuando falta un costo necesario.

## HU-32: Consultar el presupuesto y el cupo disponibles del programa

- **RF:** RF-12
- **Prioridad:** Debe tener
- **Actor principal:** Administrador financiero
- **Secundarios:** Coordinador de programa (sus programas) y Dirección (todos)
- **Reglas:** RN-04, RN-05, RN-12

Como Administrador financiero, quiero ver en cualquier momento el presupuesto total, comprometido, desembolsado y disponible y el cupo libre de cada programa, para evitar compromisos sin respaldo.

**Requisito OpenSpec:** El sistema MUST mostrar por programa el presupuesto total, comprometido, desembolsado y disponible y el cupo disponible calculados con las fórmulas de las convenciones, y MUST reflejar cada evento que los afecta sin que el usuario recargue la página.

**Precondiciones:** el usuario inició sesión con verificación en dos pasos y tiene rol de Administrador financiero, Dirección, o es Coordinador responsable del programa.

### Flujo principal

1. El usuario entra a Presupuesto de programas.
2. El sistema lista los programas que el usuario puede ver con: presupuesto total, comprometido, desembolsado, disponible, cupo del programa y cupo disponible.
3. El usuario selecciona un programa.
4. El sistema muestra el desglose del comprometido (ofertas emitidas, becas sin desembolsar, renovaciones pendientes), los aportes por donante y los desembolsos pagados, con la fecha y hora del último cálculo.
5. Mientras la pantalla está abierta, cada oferta emitida, aceptada, rechazada o expirada, cada desembolso pagado o devuelto, cada aporte y cada revocación actualiza las cifras sin recargar la página. Fin.

### Flujos alternos

- FA-1 Sin programas (paso 2): el sistema informa que no hay programas visibles para su rol. Fin.
- FA-2 Disponible en cero (paso 2): el sistema resalta el programa como "sin presupuesto disponible". Fin.
- FA-3 Coordinador de otro programa (paso 3): el sistema niega el acceso al detalle de un programa del que no es responsable. Fin.
- FA-4 Exportar: la exportación para donantes es el reporte de estado financiero del Área 4 (RF-23). Fin.

**Postcondiciones:** ninguna; es una consulta.

### Criterios de aceptación

- CA-32.1 Cálculo. Dado un programa con total 50.000, ofertas emitidas por 4.000, becas sin desembolsar por 10.000, renovaciones pendientes por 6.000 y desembolsado 12.000, cuando se consulta, entonces el comprometido es 20.000 y el disponible 18.000.
- CA-32.2 Cupo. Dado un cupo de 10 con 2 ofertas emitidas y 6 becas vigentes, cuando se consulta, entonces el cupo disponible es 2.
- CA-32.3 Renovaciones cuentan. Dada una solicitud de renovación pendiente de 3.000, entonces el disponible baja 3.000 antes de que se apruebe.
- CA-32.4 Actualización en vivo. Dada la pantalla abierta, cuando se emite una oferta de 1.000 en ese programa, entonces el disponible baja 1.000 sin recargar la página.
- CA-32.5 Alcance. Dado un Coordinador, cuando consulta, entonces solo ve los programas de los que es responsable.

**Bitácora:** no aplica (consulta). **Notificación:** ninguna.

Nota de diseño (para design.md): esta pantalla puede leer de un modelo de consulta que se actualiza por eventos (CQRS), pero ninguna decisión se toma con esos datos: decidir y reservar es HU-33, sobre los datos transaccionales.

## HU-33: Validar y reservar presupuesto y cupo antes de comprometer

- **RF:** RF-12 (y RF-11: "el total otorgado no puede superar su presupuesto")
- **Prioridad:** Debe tener
- **Actor principal:** Sistema
- **Secundarios:** Coordinador de programa (recibe el resultado)
- **Disparador:** emisión de una oferta (HU-34) o aprobación de una renovación (Área 5)
- **Reglas:** RN-04, RN-05, RD-12, RN-03; consistencia bajo concurrencia (RNF)

Como Sistema, quiero comprobar y reservar en una sola operación el presupuesto y el cupo antes de comprometer una beca, para que ningún programa otorgue más de lo que tiene aunque dos personas actúen al mismo tiempo.

**Requisito OpenSpec:** Antes de emitir una oferta o aprobar una renovación, el sistema MUST verificar sobre los datos transaccionales que el monto no supera el presupuesto disponible y que queda cupo, y MUST reservarlos en la misma operación atómica; si dos solicitudes compiten por el último saldo, MUST aceptar solo una.

**Precondiciones:** el programa está Vigente; la operación que llama indica programa, periodo y monto.

### Flujo principal

1. La operación que llama (HU-34 o la renovación) solicita reservar un monto y, si es una oferta, un cupo.
2. El sistema bloquea el presupuesto del programa para esa operación.
3. El sistema calcula el disponible y el cupo disponible con los datos transaccionales (no con el modelo de consulta).
4. El monto es menor o igual al disponible y queda cupo.
5. El sistema suma el monto al comprometido, ocupa el cupo, libera el bloqueo y registra PresupuestoReservado.
6. El sistema devuelve la confirmación a la operación que llamó. Fin.

### Flujos alternos

- FA-1 Presupuesto insuficiente (paso 4): el sistema no reserva, libera el bloqueo, registra ReservaDePresupuestoRechazada con el monto pedido y el disponible, y devuelve el rechazo con ambos valores. Fin.
- FA-2 Sin cupo (paso 4): igual que FA-1, con el motivo "sin cupo disponible". Fin.
- FA-3 Solicitudes simultáneas (paso 2): dos reservas compiten por el último saldo; la segunda espera al bloqueo, recalcula en el paso 3 y, si ya no alcanza, sigue FA-1. Fin.
- FA-4 Liberar una reserva: cuando una oferta se rechaza o expira, una renovación se rechaza o una beca se revoca, la operación correspondiente pide liberar; el sistema resta el monto no desembolsado del comprometido, libera el cupo si corresponde y registra PresupuestoLiberado. Fin.

**Postcondiciones:** el comprometido y el cupo reflejan exactamente las reservas vigentes; el disponible nunca es negativo.

### Criterios de aceptación

- CA-33.1 Reserva válida. Dado un disponible de 5.000 y cupo 1, cuando se reserva una oferta de 1.200, entonces el disponible pasa a 3.800 y el cupo a 0.
- CA-33.2 Monto excesivo. Dado un disponible de 1.000, cuando se pide reservar 1.200, entonces se rechaza y se informa "disponible: 1.000".
- CA-33.3 Sin cupo. Dado cupo disponible 0 y presupuesto suficiente, cuando se pide reservar una oferta, entonces se rechaza.
- CA-33.4 Concurrencia. Dado un disponible de 1.500 y dos ofertas de 1.000 emitidas al mismo tiempo, entonces solo una se reserva y la otra se rechaza.
- CA-33.5 Liberación. Dada una oferta de 1.200 que expira, cuando se libera, entonces el comprometido baja 1.200 y el cupo sube 1.
- CA-33.6 Nunca negativo. Dada cualquier secuencia de reservas y liberaciones, entonces el disponible del programa nunca es menor que cero.

**Bitácora:** PresupuestoReservado, ReservaDePresupuestoRechazada, PresupuestoLiberado (programa, monto, operación de origen). **Notificación:** ninguna directa; la operación que llama informa al usuario.

Nota de diseño: el Programa de beca es el agregado que custodia este invariante (DDD): toda reserva o liberación pasa por él, lo que facilita el bloqueo y las pruebas.

## HU-34: Emitir la oferta y la carta de otorgamiento

- **RF:** RF-15
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Sistema (HU-33, HU-02); Postulante (notificado)
- **Reglas:** RN-01, RN-04, RN-26, RD-11, RN-13, RN-03

Como Coordinador de programa, quiero emitir la oferta de beca y su carta de otorgamiento a cada postulante seleccionado, para comunicarle formalmente el monto, la duración, las condiciones y el plazo para responder.

**Requisito OpenSpec:** El sistema MUST emitir una oferta solo para una postulación En evaluación seleccionada en un ranking emitido o propuesta desde la lista de espera, tras revalidar el no doble beneficio y reservar presupuesto y cupo (HU-33); al emitirla MUST generar la carta de otorgamiento en PDF, guardarla en Firebase y cambiar la postulación a Otorgada. Esta es la única HU que produce la transición En evaluación → Otorgada.

**Precondiciones:** el ranking del ciclo está Emitido; la postulación está En evaluación, dentro de la línea de corte o propuesta desde la lista de espera (HU-24), y sin marca de discrepancia; el Coordinador es responsable del programa e inició sesión con verificación en dos pasos.

### Flujo principal

1. El Coordinador abre las postulaciones seleccionadas del ciclo y elige Emitir oferta para una o varias.
2. Por cada postulación, el sistema revalida el no doble beneficio (reglas A y B de HU-02) con las becas vigentes de ese momento.
3. El sistema calcula el monto del primer periodo según el tipo de cobertura y el costo de matrícula de referencia vigente (convenciones).
4. El sistema solicita la reserva de presupuesto y cupo (HU-33).
5. El sistema crea la oferta Emitida con monto por periodo, duración en periodos, condiciones de permanencia, si exige compromiso y fecha límite de respuesta (fecha actual + días configurados en el programa).
6. El sistema genera la carta de otorgamiento en PDF con: nombre e identificación del postulante, programa, universidad y carrera, tipo de cobertura y monto por periodo, duración, condiciones de permanencia (promedio mínimo, horas de servicio si aplica, reportes exigidos), obligación de compromiso si aplica y fecha límite de respuesta.
7. El sistema guarda la carta en Firebase y la asocia a la oferta.
8. El sistema cambia la postulación a Otorgada y registra OfertaDeBecaEmitida y PostulacionOtorgada.
9. El sistema notifica al Postulante con la carta adjunta, el enlace para responder (HU-35) y la fecha límite. Fin.

### Flujos alternos

- FA-1 Doble beneficio detectado (paso 2): el postulante obtuvo otra beca vigente que lo impide. El sistema no emite e informa el motivo; el Coordinador registra la postulación como Rechazada con el motivo "no doble beneficio", y el sistema propone al siguiente de la lista de espera (HU-24). Fin.
- FA-2 Reserva rechazada (paso 4): HU-33 rechaza por presupuesto o cupo. El sistema no emite, la postulación sigue En evaluación y se informa al Coordinador el disponible actual para que lo resuelva como caso límite. Fin.
- FA-3 Falta el costo de matrícula (paso 3): se aplica HU-31 FA-3; no se emite. Fin.
- FA-4 Falla al generar o guardar la carta (pasos 6–7): el sistema deshace la emisión completa (sin oferta, sin cambio de estado, sin reserva) e informa el error para reintentar. Fin.
- FA-5 Falla del correo (paso 9): la oferta queda emitida; el sistema reintenta el envío en segundo plano y la oferta es visible en Mis postulaciones (HU-12). Fin.
- FA-6 Emisión múltiple (paso 1): cada postulación se procesa por separado; un rechazo en una no detiene las demás, y al final el sistema muestra cuántas se emitieron y cuáles no, con su motivo. Fin.

**Postcondiciones:** oferta Emitida con carta en Firebase, presupuesto y cupo reservados, postulación Otorgada. La beca todavía no existe (RD-11).

### Criterios de aceptación

- CA-34.1 Emisión válida. Dada una postulación seleccionada de cobertura parcial al 50% con costo de referencia 1.200, cuando el Coordinador emite la oferta, entonces la oferta queda Emitida con monto 600 por periodo, la postulación queda Otorgada y el comprometido sube 600.
- CA-34.2 Carta completa. Dada una oferta emitida, entonces su carta PDF contiene nombre, programa, monto, duración, condiciones de permanencia y fecha límite, y está guardada en Firebase.
- CA-34.3 Sin saltar etapas. Dada una postulación En verificación, cuando se intenta emitir una oferta, entonces se rechaza.
- CA-34.4 Fuera del corte. Dada una postulación en la lista de espera que no fue propuesta, cuando se intenta emitir, entonces se rechaza.
- CA-34.5 Doble beneficio. Dado un postulante que obtuvo una beca de cobertura completa después de postular, cuando se emite una oferta de cobertura completa, entonces no se emite.
- CA-34.6 Presupuesto agotado. Dado un disponible menor que el monto, cuando se emite, entonces no se emite y la postulación sigue En evaluación.
- CA-34.7 Todo o nada. Dada una falla al guardar la carta, entonces no existe oferta, la postulación sigue En evaluación y no hay reserva.

**Bitácora:** OfertaDeBecaEmitida, PostulacionOtorgada, PostulacionRechazada (por doble beneficio). **Notificación:** "Oferta de beca para aceptar" al Postulante (RF-29), con la acción esperada y su fecha límite.

## HU-35: Responder la oferta de beca

- **RF:** RF-16
- **Prioridad:** Debe tener
- **Actor principal:** Postulante
- **Secundarios:** Sistema (crea la beca, libera la reserva); Coordinador de programa (notificado)
- **Reglas:** RN-01, RN-17, RD-11, RN-26, RN-03

Como Postulante, quiero aceptar o rechazar formalmente la oferta de beca antes de su fecha límite, para convertirme en becario del programa o liberar el cupo para otro postulante.

**Requisito OpenSpec:** El sistema MUST aceptar la respuesta a una oferta Emitida solo antes de su fecha límite (hora del servidor). Al aceptar MUST crear la beca en Otorgada y, si el programa no exige compromiso, MUST pasarla a Activa en la misma operación; al rechazar MUST cambiar la oferta a Rechazada y liberar su reserva. La postulación MUST seguir Otorgada en ambos casos.

**Precondiciones:** la oferta está Emitida y su fecha límite no ha pasado; el Postulante inició sesión y la oferta es suya.

Flujo principal (aceptar)

1. El Postulante abre la oferta desde la notificación o desde Mis postulaciones.
2. El sistema muestra la carta de otorgamiento, el monto, la duración, las condiciones de permanencia, si exige compromiso y la fecha límite.
3. El Postulante elige Aceptar oferta y confirma que conoce las condiciones.
4. El sistema verifica con la hora del servidor que la fecha límite no pasó.
5. El sistema revalida la regla B de no doble beneficio (RN-01).
6. El sistema cambia la oferta a Aceptada y crea la beca en estado Otorgada, ligada a la postulación, al programa y al periodo, con el monto aprobado por periodo, la duración y una copia de las condiciones de permanencia; registra OfertaDeBecaAceptada y BecaOtorgada.
7. El programa no exige compromiso: en la misma operación el sistema cambia la beca a Activa y registra BecaActivada.
8. El sistema habilita al usuario como Becario/a, notifica al Postulante que su beca está activa y le pide registrar sus datos de pago (HU-40), y notifica al Coordinador y al Administrador financiero que deben programarse los desembolsos (Área 4). Fin.

### Flujos alternos

- FA-1 Programa con compromiso (paso 7): la beca queda Otorgada; el sistema crea el compromiso en estado Pendiente con su fecha límite de entrega e indica al Becario que debe cargarlo (HU-37). Los desembolsos quedan bloqueados (RN-17). Continúa en el paso 8, con el aviso de compromiso pendiente.
- FA-2 Rechazar la oferta (paso 3): el Postulante elige Rechazar oferta, puede indicar un motivo y confirma. El sistema cambia la oferta a Rechazada, libera la reserva de presupuesto y cupo (HU-33 FA-4), registra OfertaDeBecaRechazada, notifica al Coordinador y propone al siguiente de la lista de espera (HU-24). No se crea beca. Fin.
- FA-3 Fecha límite vencida (paso 4): el sistema no acepta la respuesta e informa que la oferta expiró (HU-36). Fin.
- FA-4 Doble beneficio al aceptar (paso 5): el sistema no crea la beca, informa el motivo y ofrece rechazar la oferta o renunciar a la otra beca por la vía que corresponda. La oferta sigue Emitida hasta que responda o expire. Fin.
- FA-5 Respuesta repetida (paso 6): si la oferta ya fue Aceptada o Rechazada, una segunda respuesta no tiene efecto y se informa el estado. Fin.

**Postcondiciones:** aceptar → oferta Aceptada, beca Otorgada (con compromiso pendiente) o Activa, monto sigue comprometido. Rechazar → oferta Rechazada, reserva liberada, sin beca. La postulación queda Otorgada (D-10).

### Criterios de aceptación

- CA-35.1 Aceptar sin compromiso. Dada una oferta Emitida de un programa que no exige compromiso, cuando el postulante acepta antes de la fecha límite, entonces la oferta queda Aceptada y la beca existe en Activa, con los eventos BecaOtorgada y BecaActivada en ese orden.
- CA-35.2 Aceptar con compromiso. Dado un programa que exige compromiso, cuando el postulante acepta, entonces la beca queda Otorgada, el compromiso Pendiente y no se pueden programar desembolsos.
- CA-35.3 Rechazar. Dada una oferta de 600, cuando el postulante la rechaza, entonces la oferta queda Rechazada, no se crea beca, el comprometido baja 600, el cupo sube 1 y el Coordinador recibe la propuesta del siguiente de la lista de espera.
- CA-35.4 Fuera de plazo. Dada una fecha límite 2026-12-10 23:59, cuando el postulante acepta el 2026-12-11 00:05, entonces se rechaza la respuesta.
- CA-35.5 Postulación intacta. Dada una oferta rechazada, cuando se consulta la postulación, entonces sigue Otorgada.
- CA-35.6 Doble beneficio. Dado un postulante que tiene una beca de cobertura completa Activa desde ayer, cuando acepta otra oferta de cobertura completa, entonces no se crea la beca.

**Bitácora:** OfertaDeBecaAceptada, OfertaDeBecaRechazada, BecaOtorgada, BecaActivada, CompromisoRequerido. Notificaciones: al Postulante (confirmación y próximo paso), al Coordinador (respuesta) y al Administrador financiero (beca activa para programar desembolsos).

## HU-36: Expirar la oferta no respondida

- **RF:** RF-15, RF-16
- **Prioridad:** Debe tener
- **Actor principal:** Sistema (proceso programado)
- **Secundarios:** Postulante y Coordinador de programa (notificados)
- **Disparador:** llega la fecha límite de respuesta de una oferta Emitida
- **Reglas:** RN-05, RN-03, RD-11

Como Sistema, quiero dar por expirada la oferta que nadie respondió a tiempo y liberar su reserva, para que el cupo pase al siguiente de la lista de espera sin depender de que alguien lo recuerde.

**Requisito OpenSpec:** Al pasar la fecha límite de respuesta, el sistema MUST cambiar cada oferta que siga Emitida a Expirada, MUST liberar su reserva de presupuesto y cupo y MUST proponer al siguiente de la lista de espera.

**Precondiciones:** existe una oferta Emitida con fecha límite vencida.

### Flujo principal

1. El proceso programado detecta ofertas Emitidas con fecha límite vencida.
2. El sistema cambia cada una a Expirada y registra OfertaDeBecaExpirada.
3. El sistema libera la reserva de presupuesto y cupo (HU-33 FA-4).
4. El sistema notifica al Postulante que la oferta expiró.
5. El sistema notifica al Coordinador y propone al siguiente de la lista de espera (HU-24). Fin.

### Flujos alternos

- FA-1 Respuesta en el límite (paso 2): si la aceptación o el rechazo quedaron registrados antes de la fecha límite (hora del servidor), la oferta no expira. Continúa con la siguiente.
- FA-2 Lista de espera vencida o vacía (paso 5): se aplica HU-24 FA-1 o FA-3; el cupo y el presupuesto vuelven al disponible. Fin.
- FA-3 Proceso interrumpido: al reanudarse procesa solo las ofertas que siguen Emitidas, sin repetir liberaciones ni notificaciones. Retoma en el paso 1.

**Postcondiciones:** ninguna oferta con fecha límite vencida queda Emitida; su reserva está liberada y la postulación sigue Otorgada (D-10).

### Criterios de aceptación

- CA-36.1 Expiración. Dada una oferta Emitida de 600 con fecha límite 2026-12-10 23:59 sin respuesta, cuando llega 2026-12-11 00:00, entonces queda Expirada y el comprometido baja 600.
- CA-36.2 Llamado al siguiente. Dada una oferta expirada y una lista de espera vigente, entonces el Coordinador recibe la propuesta del siguiente.
- CA-36.3 Respuesta a tiempo. Dada una aceptación registrada a las 23:58 del último día, cuando corre el proceso, entonces la oferta no expira.
- CA-36.4 Sin duplicados. Dado que el proceso corre dos veces, entonces la reserva se libera una sola vez.
- CA-36.5 Expirada no es Rechazada. Dada una oferta vencida sin respuesta, entonces su estado es Expirada, no Rechazada.

**Bitácora:** OfertaDeBecaExpirada, PresupuestoLiberado (actor: Sistema). Notificaciones: al Postulante (oferta expirada) y al Coordinador (cupo liberado). Los recordatorios previos al vencimiento son del Área 6 (RF-30).

## HU-37: Cargar el compromiso firmado

- **RF:** RF-17
- **Prioridad:** Debe tener
- **Actor principal:** Becario/a
- **Secundario:** Coordinador de programa (notificado)
- **Reglas:** RN-17, RN-13, RD-01, RN-03

Como Becario/a, quiero descargar el compromiso de mi programa y cargarlo firmado antes de su fecha límite, para cumplir el requisito que habilita mis desembolsos.

**Requisito OpenSpec:** El sistema MUST permitir al Becario cargar el compromiso firmado mientras esté Pendiente o Rechazado y su beca Otorgada, MUST guardarlo en Firebase y MUST cambiar el compromiso a En revisión.

**Precondiciones:** la beca está Otorgada; el programa exige compromiso; el compromiso está Pendiente o Rechazado.

### Flujo principal

1. El Becario entra a Mi beca y ve el aviso "Compromiso pendiente" con su fecha límite de entrega.
2. El sistema ofrece descargar el compromiso del programa: documento con sus obligaciones (texto configurado en HU-27), sus datos y los de su beca.
3. El Becario firma el documento y elige Cargar compromiso firmado.
4. El sistema valida formato y tamaño (RD-01).
5. El sistema guarda el archivo en Firebase asociado a la beca, cambia el compromiso a En revisión y registra CompromisoCargado.
6. El sistema notifica al Coordinador que hay un compromiso por revisar (HU-38). Fin.

### Flujos alternos

- FA-1 Archivo inválido (paso 4): el sistema no guarda e indica formatos y tamaño permitidos. Retoma en el paso 3.
- FA-2 Compromiso rechazado (paso 1): el aviso muestra el motivo del rechazo; el Becario carga una versión nueva y la anterior se conserva. Continúa en el paso 3.
- FA-3 Fecha límite vencida sin carga: el sistema notifica al Coordinador que el compromiso no se entregó a tiempo; la beca sigue Otorgada y bloqueada para desembolsos. El Becario aún puede cargarlo hasta que el Coordinador decida. Si decide darla de baja, la revoca con la causa "compromiso no entregado" (HU-48, RD-15). Fin.
- FA-4 Compromiso ya en revisión (paso 3): el sistema no permite otra carga hasta que el Coordinador resuelva. Fin.

**Postcondiciones:** compromiso En revisión con su archivo en Firebase; los desembolsos siguen bloqueados.

### Criterios de aceptación

- CA-37.1 Carga válida. Dado un compromiso Pendiente, cuando el becario carga un PDF firmado, entonces queda En revisión, el archivo está en Firebase y el Coordinador es notificado.
- CA-37.2 Recarga tras rechazo. Dado un compromiso Rechazado, cuando el becario carga una versión nueva, entonces queda En revisión y la versión rechazada se conserva.
- CA-37.3 Bloqueo de desembolsos. Dado un compromiso En revisión, cuando el Administrador financiero intenta programar desembolsos, entonces se rechaza.
- CA-37.4 Vencimiento. Dado un compromiso Pendiente con fecha límite vencida, entonces el Coordinador recibe la alerta y la beca sigue Otorgada.
- CA-37.5 Programa sin compromiso. Dada una beca de un programa que no exige compromiso, entonces no existe acción de carga de compromiso.

**Bitácora:** CompromisoCargado, CompromisoNoEntregadoATiempo. **Notificación:** al Coordinador (por revisar o vencido).

## HU-38: Revisar el compromiso firmado

- **RF:** RF-17
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Becario/a y Administrador financiero (notificados)
- **Reglas:** RN-17, RN-02, RN-26, RN-03

Como Coordinador de programa, quiero aprobar o rechazar con motivo el compromiso firmado de un becario, para activar su beca y habilitar sus desembolsos solo con el compromiso válido.

**Requisito OpenSpec:** El sistema MUST permitir al Coordinador responsable aprobar o rechazar un compromiso En revisión; al aprobarlo MUST cambiar la beca de Otorgada a Activa y habilitar la programación de desembolsos, y al rechazarlo MUST exigir el motivo y mantener los desembolsos bloqueados.

**Precondiciones:** el compromiso está En revisión; la beca está Otorgada; el Coordinador es responsable del programa, inició sesión con verificación en dos pasos y no tiene conflicto declarado con el becario.

### Flujo principal

1. El Coordinador abre la bandeja Compromisos por revisar.
2. El sistema muestra el becario, el programa, el archivo cargado y la fecha de carga.
3. El Coordinador revisa el documento y elige Aprobar.
4. El sistema cambia el compromiso a Aprobado y registra CompromisoAprobado.
5. En la misma operación, el sistema cambia la beca de Otorgada a Activa y registra BecaActivada.
6. El sistema notifica al Becario que su beca está activa y al Administrador financiero que puede programar los desembolsos (Área 4). Fin.

### Flujos alternos

- FA-1 Rechazar (paso 3): el Coordinador elige Rechazar y escribe el motivo (por ejemplo, "falta la firma"). El sistema cambia el compromiso a Rechazado, registra CompromisoRechazado, mantiene la beca Otorgada y los desembolsos bloqueados, y notifica al Becario el motivo y la fecha límite para volver a cargarlo (HU-37 FA-2). Fin.
- FA-2 Rechazo sin motivo (FA-1): el sistema no lo registra. Retoma en FA-1.
- FA-3 Beca ya no Otorgada (paso 5): si la beca fue revocada mientras tanto, el sistema no la activa e informa su estado. Fin.

**Postcondiciones:** aprobar → compromiso Aprobado, beca Activa, desembolsos habilitados. Rechazar → compromiso Rechazado, beca Otorgada, desembolsos bloqueados.

### Criterios de aceptación

- CA-38.1 Aprobación activa la beca. Dado un compromiso En revisión de una beca Otorgada, cuando el Coordinador lo aprueba, entonces el compromiso queda Aprobado y la beca Activa.
- CA-38.2 Habilita desembolsos. Dada una beca activada por compromiso aprobado, cuando el Administrador financiero programa desembolsos, entonces se permite.
- CA-38.3 Rechazo con motivo. Dado un compromiso En revisión, cuando el Coordinador lo rechaza con el motivo "falta la firma", entonces queda Rechazado, la beca sigue Otorgada y el becario recibe el motivo.
- CA-38.4 Motivo obligatorio. Dado un rechazo sin motivo, cuando se confirma, entonces no se registra.
- CA-38.5 Sin atajos. Dado un compromiso Pendiente (no cargado), cuando el Coordinador intenta aprobarlo, entonces no se permite.

**Bitácora:** CompromisoAprobado, CompromisoRechazado, BecaActivada. Notificaciones: al Becario y al Administrador financiero.

## HU-39: Consultar el historial de becas

- **RF:** RF-18
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Dirección y Administrador financiero (también consultan)
- **Reglas:** RN-01, RN-12; confidencialidad (RNF)

Como Coordinador de programa, quiero consultar todas las postulaciones y becas que ha tenido una persona, un programa o un periodo, para verificar trayectorias y la regla de no doble beneficio.

**Requisito OpenSpec:** El sistema MUST permitir consultar el historial de postulaciones y becas por persona (identificación), por programa o por periodo académico, con el estado de cada una con el nombre del PRD, sus montos y su motivo de finalización, respetando el alcance del rol que consulta.

**Precondiciones:** el usuario inició sesión con verificación en dos pasos y tiene rol de Coordinador de programa, Dirección o Administrador financiero.

### Flujo principal

1. El usuario entra a Historial de becas y elige el criterio: persona, programa o periodo académico.
2. El usuario ingresa la identificación, o selecciona el programa o el periodo.
3. El sistema muestra, en orden cronológico, cada postulación (programa, ciclo, estado y motivo si fue No elegible, Rechazada o Retirada) y cada beca (programa, periodo, estado, monto aprobado por periodo, total desembolsado, cumplimiento académico por periodo y motivo de conclusión, suspensión o revocación).
4. En la consulta por persona, el sistema indica si la persona tiene hoy alguna beca vigente y de qué cobertura (insumo de HU-02).
5. El usuario abre el detalle de una beca o postulación para ver su línea de tiempo (Área 5, RF-28). Fin.

### Flujos alternos

- FA-1 Sin resultados (paso 3): el sistema informa que no hay postulaciones ni becas para el criterio y conserva el formulario. Fin.
- FA-2 Alcance del Coordinador (paso 3): un Coordinador ve el detalle completo de sus programas; de otros programas solo ve programa, periodo, estado y cobertura de la beca (lo necesario para el no doble beneficio). Fin.
- FA-3 Datos socioeconómicos (paso 3): el historial no muestra ingreso familiar ni composición familiar; se consultan en la postulación solo con permiso de evaluación o decisión. Fin.
- FA-4 Rol sin permiso: un Miembro del comité evaluador u otro rol sin acceso recibe acceso denegado. Fin.

**Postcondiciones:** ninguna; es una consulta.

### Criterios de aceptación

- CA-39.1 Por persona. Dada una persona con una postulación Retirada en 2025-2 y una beca Activa en 2026-1, cuando se consulta por su identificación, entonces aparecen ambas en orden cronológico con su estado y motivo.
- CA-39.2 Por programa y por periodo. Dado un programa con 12 becas en 2026-1, cuando se consulta por ese programa y ese periodo, entonces aparecen las 12.
- CA-39.3 Beca vigente señalada. Dada una persona con una beca de cobertura completa Suspendida, cuando se consulta, entonces se indica que tiene una beca vigente de cobertura completa.
- CA-39.4 Alcance. Dado un Coordinador del programa A, cuando consulta una beca del programa B, entonces no ve montos ni cumplimiento académico.
- CA-39.5 Acceso denegado. Dado un Miembro del comité evaluador, cuando intenta consultar el historial, entonces se le niega el acceso.

**Bitácora:** no aplica (consulta). **Notificación:** ninguna.

## HU-40: Registrar los datos de pago del becario

- **RF:** RF-19, RF-20 (precondición de los desembolsos)
- **Prioridad:** Debe tener
- **Actor principal:** Becario/a
- **Secundario:** Administrador financiero (notificado)
- **Reglas:** RN-03; protección de datos personales (RNF)

Como Becario/a, quiero registrar mis datos de pago cuando mi beca queda activa, para poder recibir los desembolsos que me corresponden.

**Requisito OpenSpec:** El sistema MUST permitir al Becario registrar una sola vez sus datos de pago (banco, tipo de cuenta, número de cuenta y titular) con formato válido; todo cambio posterior MUST hacerse por HU-41 con OTP.

**Precondiciones:** el Becario inició sesión; tiene una beca Otorgada o Activa; aún no tiene datos de pago registrados.

### Flujo principal

1. El Becario entra a Mi beca y ve el aviso "Registra tus datos de pago para recibir desembolsos".
2. El sistema solicita: banco, tipo de cuenta (corriente o ahorro), número de cuenta, nombre e identificación del titular.
3. El Becario completa los datos y confirma.
4. El sistema valida que todos estén completos y que el número de cuenta tenga la longitud y el formato del banco.
5. El sistema guarda los datos de forma protegida, muestra solo los últimos 4 dígitos de la cuenta y registra DatosDePagoRegistrados.
6. El sistema notifica al Administrador financiero que el becario ya tiene datos de pago. Fin.

### Flujos alternos

- FA-1 Datos incompletos o con formato inválido (paso 4): el sistema señala el campo. Retoma en el paso 3.
- FA-2 Titular distinto del becario (paso 4): el sistema pide confirmar expresamente que la cuenta pertenece a un tercero y registra esa confirmación. Continúa en el paso 5.
- FA-3 Datos ya registrados (paso 1): el sistema no ofrece registrar; ofrece Modificar datos de pago (HU-41). Fin.
- FA-4 Programa con pago directo a la universidad: si todos los desembolsos de la beca van a la universidad aliada, el sistema informa que no necesita registrar datos propios. Fin.

**Postcondiciones:** datos de pago registrados y protegidos; la beca puede tener desembolsos al becario.

### Criterios de aceptación

- CA-40.1 Registro válido. Dada una beca Activa sin datos de pago, cuando el becario registra banco, tipo de cuenta, una cuenta de 20 dígitos y titular, entonces los datos quedan guardados y se muestran como "•••• 1234".
- CA-40.2 Formato inválido. Dada una cuenta de 15 dígitos para un banco que exige 20, cuando se registra, entonces se rechaza.
- CA-40.3 Un solo registro. Dados datos ya registrados, cuando el becario intenta registrar otros por esta vía, entonces no se permite y se le ofrece la modificación con OTP.
- CA-40.4 Acceso protegido. Dados datos de pago registrados, cuando un Coordinador o un Miembro del comité consulta la beca, entonces no ve el número de cuenta.

**Bitácora:** DatosDePagoRegistrados (sin el número completo de cuenta). **Notificación:** al Administrador financiero.

Nota: el PRD exige OTP para modificar datos de pago, no para el primer registro; por eso esta HU no lo pide. Los datos bancarios de la universidad aliada para el pago directo se registran con su convenio (agregar ese campo a HU-30)

## HU-41: Modificar los datos de pago con código de un solo uso

- **RF:** Restricción técnica del cliente (OTP para "modificar los datos de pago de un becario")
- **Prioridad:** Debe tener
- **Actor principal:** Becario/a
- **Secundario:** Administrador financiero (también puede modificarlos, D-12)
- **Reglas:** RN-11, RN-03; protección de datos personales (RNF)

Como Becario/a, quiero cambiar la cuenta donde recibo los desembolsos confirmando el cambio con un código de un solo uso, para que nadie pueda desviar mis pagos.

**Requisito OpenSpec:** El sistema MUST guardar nuevos datos de pago solo después de validar un código de un solo uso enviado a quien hace el cambio; si el código no se valida, MUST conservar los datos anteriores; y MUST notificar el cambio al correo registrado del becario.

**Precondiciones:** el becario tiene datos de pago registrados (HU-40); quien modifica es el propio becario, o un Administrador financiero con sesión con verificación en dos pasos.

### Flujo principal

1. El Becario elige Modificar datos de pago.
2. El sistema muestra los datos actuales enmascarados y solicita los nuevos: banco, tipo de cuenta, número de cuenta y titular.
3. El Becario los ingresa.
4. El sistema valida que estén completos y con formato correcto antes de enviar el código.
5. El sistema envía el código de un solo uso al Becario (parámetros de OTP de las convenciones) y registra CodigoDeVerificacionEnviado.
6. El Becario ingresa el código.
7. El sistema valida el código, guarda los nuevos datos como vigentes, conserva los anteriores en el historial y registra DatosDePagoModificados (usuario, fecha y hora, últimos 4 dígitos de la cuenta anterior y de la nueva).
8. El sistema notifica el cambio al correo registrado del becario, para que pueda detectar un cambio que no hizo. Fin.

### Flujos alternos

- FA-1 Formato inválido (paso 4): el sistema no envía el código y señala el campo. Retoma en el paso 3.
- FA-2 Código incorrecto (paso 7): el sistema lo rechaza e informa los intentos restantes. Retoma en el paso 6.
- FA-3 Código vencido o intentos agotados (paso 7): el sistema invalida el código, conserva los datos anteriores y registra VerificacionFallida. El Becario puede reiniciar desde el paso 1. Fin.
- FA-4 Modificación por el Administrador financiero (paso 1): el Administrador abre la beca y elige Modificar datos de pago; el código se envía al Administrador (quien hace el cambio) y el becario igualmente recibe la notificación del paso 8. Continúa en el paso 2.
- FA-5 Desembolso en curso (paso 7): los desembolsos ya Pagados no cambian; los Programados se pagarán con los nuevos datos. Continúa en el paso 8.

**Postcondiciones:** éxito → nuevos datos vigentes, anteriores en el historial, becario notificado. Fallo → datos anteriores intactos.

### Criterios de aceptación

- CA-41.1 Cambio válido. Dados datos vigentes terminados en 1234, cuando el becario ingresa una cuenta terminada en 9876 y un código válido, entonces la vigente termina en 9876, la anterior queda en el historial y el becario recibe el correo de aviso.
- CA-41.2 Sin código no hay cambio. Dado un código incorrecto ingresado 3 veces, entonces el código se invalida y los datos vigentes siguen terminando en 1234.
- CA-41.3 Código vencido. Dado un código enviado hace 6 minutos con vigencia de 5, cuando se ingresa, entonces se rechaza.
- CA-41.4 Un código, una operación. Dado un código usado para un cambio, cuando se intenta reutilizar, entonces se rechaza.
- CA-41.5 Cambio por finanzas. Dado un Administrador financiero que modifica los datos de un becario con su propio código válido, entonces el cambio se guarda y el becario recibe el aviso.
- CA-41.6 Pagos posteriores. Dado un desembolso Programado, cuando se confirma después del cambio, entonces se registra contra los nuevos datos.

**Bitácora:** CodigoDeVerificacionEnviado, VerificacionFallida, DatosDePagoModificados. **Notificación:** al correo registrado del becario en todo cambio.

## HU-42: Programar el calendario de desembolsos

- **RF:** RF-19
- **Prioridad:** Debe tener
- **Actor principal:** Administrador financiero
- **Secundario:** Becario/a (notificado)
- **Reglas:** RN-17, RN-18, RN-12, RN-03

Como Administrador financiero, quiero programar las fechas, montos y destinatario de los desembolsos de un becario activo para el periodo, para estructurar sus pagos sin superar lo aprobado en su oferta.

**Requisito OpenSpec:** El sistema MUST permitir programar desembolsos solo para becas Activas o Renovadas (con compromiso Aprobado si el programa lo exige), MUST proponer el calendario según la modalidad elegida y MUST rechazar un calendario cuya suma supere el monto aprobado del periodo.

**Precondiciones:** el Administrador financiero inició sesión con verificación en dos pasos; la beca está Activa o Renovada; si el programa exige compromiso, está Aprobado; la beca no tiene calendario para el periodo; existen datos de pago del destinatario (HU-40 o convenio de la universidad).

### Flujo principal

1. El Administrador abre la bandeja Becas por programar del periodo actual.
2. El sistema lista las becas Activas o Renovadas sin calendario, con becario, programa, monto aprobado del periodo y datos de pago registrados (sí o no).
3. El Administrador selecciona una beca y elige Programar desembolsos.
4. El sistema solicita la modalidad: Mensual, Por semestre o Pago directo a la universidad.
5. El Administrador elige la modalidad.
6. El sistema propone el calendario: Mensual = cuotas iguales, una por mes del periodo académico; Por semestre = un pago al inicio del periodo; Pago directo a la universidad = un pago a la universidad aliada al inicio del periodo. Cada desembolso muestra fecha, monto y destinatario.
7. El Administrador ajusta fechas o montos si lo necesita y confirma.
8. El sistema valida que todas las fechas estén dentro del periodo, que cada monto sea mayor que cero y que la suma no supere el monto aprobado del periodo.
9. El sistema registra cada desembolso en estado Programado y registra CalendarioDeDesembolsosProgramado.
10. El sistema notifica al Becario su calendario. Fin.

### Flujos alternos

- FA-1 Beca no activa (paso 3): la beca está Otorgada, Suspendida o Revocada. El sistema no permite programar e informa que solo se programan becas Activas o Renovadas. Fin.
- FA-2 Compromiso no aprobado (paso 3): el programa exige compromiso y no está Aprobado. El sistema no permite programar e indica el estado del compromiso (RN-17). Fin.
- FA-3 Sin datos de pago (paso 3): la modalidad requiere pagar al becario y no tiene datos registrados. El sistema no permite programar con esa modalidad y notifica al Becario que debe registrarlos (HU-40). Fin.
- FA-4 Suma excedida (paso 8): el sistema rechaza el calendario e informa el monto máximo disponible para programar. Retoma en el paso 7.
- FA-5 Fecha fuera del periodo (paso 8): el sistema señala el desembolso. Retoma en el paso 7.
- FA-6 Agregar al calendario existente: si la beca ya tiene desembolsos en el periodo, el Administrador puede agregar otros mientras la suma de Programados y Pagados no supere el monto aprobado. Continúa en el paso 8.

**Postcondiciones:** calendario del periodo con desembolsos Programados, cuya suma no excede el monto aprobado.

### Criterios de aceptación

- CA-42.1 Mensual. Dada una beca Activa con monto aprobado de 1.200 en un periodo de 4 meses, cuando se elige Mensual, entonces se proponen 4 desembolsos de 300 al becario.
- CA-42.2 Pago directo. Dada la modalidad Pago directo a la universidad, cuando se programa, entonces el destinatario de cada desembolso es la universidad aliada del becario.
- CA-42.3 Tope. Dado un monto aprobado de 1.200, cuando se confirma un calendario que suma 1.300, entonces se rechaza y se informa el máximo 1.200.
- CA-42.4 Compromiso pendiente. Dada una beca de un programa con compromiso en estado En revisión, cuando se intenta programar, entonces se rechaza.
- CA-42.5 Solo activas. Dada una beca Suspendida, cuando se intenta programar, entonces se rechaza.
- CA-42.6 Agregar sin exceder. Dados 900 ya programados de un aprobado de 1.200, cuando se agrega un desembolso de 400, entonces se rechaza.

**Bitácora:** CalendarioDeDesembolsosProgramado, DesembolsoProgramado. **Notificación:** al Becario, su calendario (fechas, montos y destinatario).

Nota: programar no consume presupuesto nuevo: el monto del periodo ya está comprometido desde la oferta o la renovación (HU-33). Lo que esta HU controla es el tope por becario (RN-18).

## HU-43: Confirmar un desembolso pagado con código de un solo uso

- **RF:** RF-20
- **Prioridad:** Debe tener
- **Actor principal:** Administrador financiero
- **Secundario:** Becario/a (notificado)
- **Reglas:** RN-04, RN-11, RN-18, RD-13, RN-03; consistencia bajo concurrencia (RNF)

Como Administrador financiero, quiero registrar que un desembolso programado fue pagado, confirmándolo con un código de un solo uso, para que el presupuesto del programa refleje el pago real y la operación quede protegida.

**Requisito OpenSpec:** El sistema MUST cambiar un desembolso de Programado a Pagado solo con un código de un solo uso válido, si la beca está Activa o Renovada en ese instante y si el monto no supera el programado; y en la misma operación MUST trasladar el monto de comprometido a desembolsado en el programa.

**Precondiciones:** el Administrador inició sesión con verificación en dos pasos; el desembolso está Programado; la beca está Activa o Renovada.

### Flujo principal

1. El Administrador abre la lista de desembolsos Programados (filtrable por fecha y programa).
2. El sistema muestra cada uno con becario, programa, monto programado, fecha y destinatario (becario o universidad).
3. El Administrador selecciona uno y elige Confirmar pago.
4. El sistema solicita: fecha de pago, monto pagado, método (transferencia u otro canal de la Fundación), número de referencia y destinatario.
5. El Administrador registra los datos.
6. El sistema valida que estén completos, que la fecha no sea futura y que el monto no supere el programado.
7. El sistema verifica que la beca siga Activa o Renovada.
8. El sistema envía el código de un solo uso al Administrador.
9. El Administrador ingresa el código.
10. El sistema valida el código y, en una sola operación con la beca bloqueada: vuelve a comprobar que la beca está Activa o Renovada y el desembolso Programado, cambia el desembolso a Pagado y traslada el monto de comprometido a desembolsado.
11. El sistema registra DesembolsoPagado (usuario, fecha y hora, monto, referencia y destinatario) y notifica al Becario el pago realizado.
12. El sistema muestra la confirmación. Fin.

### Flujos alternos

- FA-1 Datos incompletos (paso 6): el sistema señala los campos. Retoma en el paso 5.
- FA-2 Monto mayor al programado (paso 6): el sistema rechaza y muestra el monto programado. Retoma en el paso 5.
- FA-3 Pago parcial (paso 6): el monto pagado es menor al programado; el sistema pide confirmar que la diferencia quedará como un desembolso nuevo Programado con la misma fecha. Continúa en el paso 7.
- FA-4 Beca suspendida o revocada (paso 7 o 10): la beca dejó de estar Activa o Renovada, incluso mientras se ingresaba el código. El sistema no confirma, informa el estado y el motivo, y el desembolso queda como corresponda (Detenido o Cancelado). Fin.
- FA-5 Código incorrecto (paso 10): el sistema lo rechaza e informa los intentos restantes. Retoma en el paso 9.
- FA-6 Código vencido o intentos agotados (paso 10): el sistema invalida el código, deja el desembolso Programado y registra VerificacionFallida. El Administrador puede reiniciar desde el paso 3. Fin.
- FA-7 Ya confirmado por otra persona (paso 10): el desembolso dejó de estar Programado; el sistema no lo confirma de nuevo. Fin.

**Postcondiciones:** éxito → desembolso Pagado, presupuesto actualizado, evento en bitácora, becario notificado. Fallo → desembolso Programado y presupuesto sin cambios.

### Criterios de aceptación

- CA-43.1 Confirmación exitosa. Dado un desembolso Programado de 300 con beca Activa, cuando el Administrador registra datos completos e ingresa un código válido, entonces queda Pagado, el comprometido del programa baja 300 y el desembolsado sube 300.
- CA-43.2 Monto excedido. Dado un desembolso programado de 300, cuando se confirma con 350, entonces se rechaza y sigue Programado.
- CA-43.3 Revocación concurrente. Dada una beca que pasa a Revocada mientras el Administrador ingresa el código, cuando valida el código, entonces el pago no se confirma y se informa el estado de la beca.
- CA-43.4 Código vencido. Dado un código vencido o con intentos agotados, cuando se ingresa, entonces se rechaza, el desembolso sigue Programado y queda un evento de verificación fallida.
- CA-43.5 Doble confirmación. Dados dos Administradores que confirman el mismo desembolso a la vez, entonces solo una confirmación tiene efecto.
- CA-43.6 Pago parcial. Dado un programado de 300, cuando se confirma un pago de 200, entonces queda un Pagado de 200 y un Programado nuevo de 100.
- CA-43.7 Bitácora inmutable. Dada una confirmación registrada, cuando cualquier usuario intenta editarla o borrarla, entonces no se permite.

**Bitácora:** CodigoDeVerificacionEnviado, VerificacionFallida, DesembolsoPagado. **Notificación:** "Desembolso realizado" al Becario (RF-29).

## HU-44: Registrar un desembolso fallido o devuelto y reprogramarlo

- **RF:** RF-20
- **Prioridad:** Debe tener
- **Actor principal:** Administrador financiero
- **Secundario:** Becario/a (notificado)
- **Reglas:** RD-14, RN-18, RN-12, RN-03

Como Administrador financiero, quiero marcar un desembolso como fallido o devuelto y resolverlo con un pago reprogramado, para que la contabilidad del programa refleje el dinero que realmente llegó.

**Requisito OpenSpec:** El sistema MUST permitir marcar Fallido un desembolso Programado y Devuelto uno Pagado; al marcar Devuelto MUST trasladar el monto de desembolsado a comprometido; y MUST resolver cada fallido o devuelto con un desembolso nuevo Programado que lo referencia, o con su cancelación si la beca ya no está vigente.

**Precondiciones:** el Administrador inició sesión con verificación en dos pasos; el desembolso está Programado (para fallido) o Pagado (para devuelto).

Flujo principal (devuelto)

1. El Administrador abre un desembolso Pagado y elige Registrar devolución.
2. El sistema solicita fecha de la devolución, monto devuelto, motivo (por ejemplo, cuenta inexistente o titular distinto) y referencia bancaria.
3. El Administrador completa y confirma.
4. El sistema valida que el monto devuelto no supere el pagado.
5. El sistema cambia el desembolso a Devuelto, traslada el monto devuelto de desembolsado a comprometido y registra DesembolsoDevuelto.
6. El sistema notifica al Becario el motivo y le pide verificar o corregir sus datos de pago (HU-41).
7. El Administrador elige Reprogramar, indica la nueva fecha (y destinatario si cambió) y confirma.
8. El sistema crea un desembolso nuevo Programado por el monto devuelto, que referencia al original, valida el tope del periodo (RN-18) y registra DesembolsoReprogramado. Fin.

### Flujos alternos

- FA-1 Transferencia fallida (paso 1): el pago de un desembolso Programado no llegó a salir. El Administrador elige Registrar falla e indica motivo y fecha; el sistema lo cambia a Fallido sin tocar desembolsado ni comprometido, registra DesembolsoFallido y notifica al Becario. Continúa en el paso 7.
- FA-2 Sin motivo (paso 3): el sistema exige el motivo. Retoma en el paso 2.
- FA-3 Beca suspendida (paso 7): el sistema crea el desembolso nuevo en estado Detenido; se programará si la beca se reactiva (HU-47). Fin.
- FA-4 Beca revocada o concluida (paso 7): no se reprograma; el sistema cancela el pendiente, libera el monto del comprometido (HU-33 FA-4) y registra DesembolsoCancelado. Fin.
- FA-5 Pendiente sin resolver: un Fallido o Devuelto sin reprogramación ni cancelación aparece en la bandeja "Desembolsos por resolver" del Administrador y no cuenta como pagado en ningún reporte. Fin.

**Postcondiciones:** el original queda Fallido o Devuelto como registro histórico; existe un desembolso nuevo que lo resuelve o una cancelación; el presupuesto refleja el dinero efectivamente entregado.

### Criterios de aceptación

- CA-44.1 Devolución. Dado un desembolso Pagado de 300, cuando se registra su devolución, entonces queda Devuelto, el desembolsado baja 300, el comprometido sube 300 y el becario recibe el aviso.
- CA-44.2 Falla. Dado un desembolso Programado de 300, cuando se registra una falla, entonces queda Fallido y el desembolsado no cambia.
- CA-44.3 Reprogramación. Dado un desembolso Devuelto de 300 con beca Activa, cuando se reprograma para el 2026-12-15, entonces existe un desembolso Programado de 300 que referencia al original, y el original sigue Devuelto.
- CA-44.4 Sin volver atrás. Dado un desembolso Fallido, cuando se intenta cambiarlo a Programado o a Pagado, entonces se rechaza (RD-14).
- CA-44.5 Beca revocada. Dado un desembolso Devuelto de una beca Revocada, cuando se resuelve, entonces se cancela y el monto vuelve al disponible del programa.
- CA-44.6 No cuenta como pagado. Dado un desembolso Fallido sin resolver, cuando se consulta el reporte financiero, entonces no suma en desembolsado.

**Bitácora:** DesembolsoFallido, DesembolsoDevuelto, DesembolsoReprogramado, DesembolsoCancelado. **Notificación:** al Becario, con el motivo y la acción esperada (verificar datos de pago).

## HU-45: Suspender una beca

- **RF:** RF-21
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Becario/a y Administrador financiero (notificados)
- **Reglas:** RN-19, RN-26, RN-02, RN-12, RN-03

Como Coordinador de programa, quiero suspender temporalmente una beca con su motivo, una fecha de revisión y lo que el becario debe resolver, para detener sus desembolsos sin cancelar la beca.

**Requisito OpenSpec:** El sistema MUST permitir suspender solo becas Activas o Renovadas, MUST exigir motivo, lo que el becario debe resolver para reanudar y una fecha de revisión o la marca de suspensión indefinida, MUST cambiar a Detenido todos sus desembolsos Programados sin liberar el presupuesto comprometido, y MUST notificar al becario.

**Precondiciones:** la beca está Activa o Renovada; el Coordinador es responsable del programa, inició sesión con verificación en dos pasos y no tiene conflicto declarado con el becario.

### Flujo principal

1. El Coordinador abre la beca y elige Suspender beca.
2. El sistema muestra la beca y sus desembolsos Programados.
3. El sistema solicita: tipo de suspensión (por incumplimiento o revisión de expediente, o pausa solicitada, ver Área 5), motivo, lo que el becario debe resolver para reanudar, y una fecha de revisión o la marca suspensión indefinida.
4. El Coordinador completa y confirma.
5. El sistema valida que motivo y acción esperada no estén vacíos y que la fecha de revisión sea futura o esté marcada la suspensión indefinida.
6. En una sola operación con la beca bloqueada, el sistema cambia la beca de Activa (o Renovada) a Suspendida, crea la suspensión Vigente y cambia cada desembolso Programado a Detenido. El comprometido no cambia.
7. El sistema registra BecaSuspendida (motivo, acción esperada, fecha de revisión) y DesembolsoDetenido por cada desembolso.
8. El sistema notifica al Becario el motivo, lo que debe resolver para reanudar y la fecha de revisión; y al Administrador financiero los desembolsos detenidos. Fin.

### Flujos alternos

- FA-1 Beca no activa (paso 1): si la beca está Otorgada, Suspendida, Concluida o Revocada, el sistema no ofrece la acción e informa el estado. Fin.
- FA-2 Datos faltantes (paso 5): el sistema señala motivo, acción esperada o fecha. Retoma en el paso 4.
- FA-3 Confirmación de pago en curso (paso 6): si un Administrador confirma un desembolso al mismo tiempo, el bloqueo de la beca ordena las dos operaciones: si la suspensión entra primero, el pago se rechaza (HU-43 FA-4); si el pago entra primero, ese desembolso queda Pagado y los demás pasan a Detenido. Continúa en el paso 7.
- FA-4 Suspensión por consecuencia de incumplimiento: cuando la evaluación de permanencia propone suspender (Área 5) y el Coordinador lo confirma, esta HU se ejecuta con el motivo precargado. Continúa en el paso 4.

**Postcondiciones:** beca Suspendida con suspensión Vigente; desembolsos pendientes Detenidos; presupuesto comprometido intacto.

### Criterios de aceptación

- CA-45.1 Suspensión válida. Dada una beca Activa con 2 desembolsos Programados, cuando el Coordinador la suspende con motivo, acción esperada y revisión 2027-01-15, entonces la beca queda Suspendida, ambos desembolsos Detenidos y el becario recibe el motivo, la acción esperada y la fecha.
- CA-45.2 Presupuesto intacto. Dado un comprometido de 20.000 en el programa, cuando se suspende una beca con 600 pendientes, entonces el comprometido sigue en 20.000.
- CA-45.3 Indefinida. Dada la marca suspensión indefinida sin fecha, cuando se confirma, entonces se acepta.
- CA-45.4 Sin fecha ni marca. Dada una suspensión sin fecha de revisión ni marca de indefinida, cuando se confirma, entonces se rechaza.
- CA-45.5 Solo desde Activa. Dada una beca Otorgada, cuando se intenta suspender, entonces se rechaza.
- CA-45.6 Concurrencia. Dada una suspensión registrada antes de validar el código de un pago de esa beca, entonces el pago no se confirma.

**Bitácora:** BecaSuspendida, DesembolsoDetenido. Notificaciones: "Suspensión" al Becario (qué ocurrió y qué debe hacer, RF-29) y al Administrador financiero.

Nota (RD-16): una beca Renovada se suspende igual que una Activa. Al reactivarse vuelve a Activa (HU-47), porque el PRD solo permite Suspendida → Activa; el historial conserva que fue renovada.

## HU-46: Alertar la fecha de revisión de una suspensión

- **RF:** RF-21
- **Prioridad:** Debe tener
- **Actor principal:** Sistema (proceso programado diario)
- **Secundario:** Coordinador de programa (notificado)
- **Disparador:** llega la fecha de revisión de una suspensión Vigente
- **Reglas:** RN-19, RN-03

Como Sistema, quiero avisar al Coordinador el día en que vence la fecha de revisión de una beca suspendida, para que decida si la reactiva o la revoca y ningún caso quede olvidado con fondos retenidos.

**Requisito OpenSpec:** El sistema MUST notificar al Coordinador responsable cada suspensión Vigente cuya fecha de revisión llegó, con un enlace directo a la beca, y MUST repetir el aviso mientras la suspensión siga Vigente y vencida; MUST NOT alertar suspensiones indefinidas ni resueltas.

**Precondiciones:** existe una suspensión Vigente con fecha de revisión.

### Flujo principal

1. Cada día, el proceso programado busca suspensiones Vigentes cuya fecha de revisión es hoy o ya pasó.
2. Por cada una, el sistema genera una alerta en el panel del Coordinador responsable y le envía un correo, con becario, programa, motivo, días suspendida y enlace a la beca.
3. El sistema registra RevisionDeSuspensionVencida.
4. El Coordinador abre el enlace y decide reactivar (HU-47) o revocar (HU-48). Fin.

### Flujos alternos

- FA-1 Suspensión indefinida (paso 1): no se alerta. Continúa con la siguiente.
- FA-2 Ya resuelta (paso 1): si la beca ya fue reactivada o revocada, la suspensión está Resuelta y no se alerta. Continúa con la siguiente.
- FA-3 Sin decisión (paso 4): si la suspensión sigue Vigente al día siguiente, la alerta se repite cada 7 días (configurable) y, a partir de la tercera, también se informa a la Dirección. Fin.
- FA-4 Posponer la revisión: el Coordinador puede fijar una nueva fecha de revisión con justificación (FechaDeRevisionModificada); la beca sigue Suspendida. Fin.
- FA-5 Pausa solicitada: si la suspensión es de tipo pausa solicitada, la fecha de revisión es el fin de la pausa y la alerta pide verificar el estatus académico para reactivar (Área 5). Continúa en el paso 2.

**Postcondiciones:** el Coordinador fue avisado de cada revisión vencida; la beca no cambia de estado por esta HU.

### Criterios de aceptación

- CA-46.1 Aviso el día exacto. Dada una suspensión con revisión 2027-01-15, cuando corre el proceso el 2027-01-15, entonces el Coordinador recibe la alerta con enlace a la beca.
- CA-46.2 Indefinida. Dada una suspensión indefinida, entonces nunca se genera esta alerta.
- CA-46.3 Resuelta. Dada una beca reactivada antes de su fecha de revisión, entonces no se alerta.
- CA-46.4 Repetición y escalamiento. Dada una revisión vencida sin decisión durante 14 días, entonces el Coordinador recibió 3 alertas y la Dirección fue informada.
- CA-46.5 Sin cambio de estado. Dada una revisión vencida, entonces la beca sigue Suspendida hasta que alguien decida.

**Bitácora:** RevisionDeSuspensionVencida, FechaDeRevisionModificada. Notificaciones: al Coordinador (y a la Dirección al escalar).

## HU-47: Reactivar una beca suspendida

- **RF:** RF-21 (y RF-27: "reactivar la beca tras una pausa requiere verificar de nuevo el estatus académico")
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Becario/a y Administrador financiero (notificados)
- **Reglas:** RN-19, RN-26, RN-02, RN-03

Como Coordinador de programa, quiero reactivar una beca suspendida cuando el becario resolvió la causa, verificando su estatus académico, para reanudar sus desembolsos.

**Requisito OpenSpec:** El sistema MUST permitir pasar una beca de Suspendida a Activa solo con la verificación del estatus académico vigente del becario y una justificación; al reactivar MUST resolver la suspensión y devolver a Programado los desembolsos Detenidos del periodo vigente.

**Precondiciones:** la beca está Suspendida con una suspensión Vigente; el Coordinador es responsable del programa, inició sesión con verificación en dos pasos y no tiene conflicto declarado con el becario.

### Flujo principal

1. El Coordinador abre la beca suspendida (desde la alerta de HU-46 o desde la lista de becas).
2. El sistema muestra el motivo, lo que el becario debía resolver, la fecha de revisión, los desembolsos Detenidos y el último reporte académico y la constancia de matrícula vigente (Área 5); si la universidad tiene intercambio de datos, el Coordinador puede consultar la matrícula vigente directamente a su API (HU-52 FA-6).
3. El Coordinador elige Reactivar beca.
4. El sistema pide confirmar que el estatus académico está verificado (matrícula vigente en el periodo actual) y una justificación.
5. El Coordinador confirma y escribe la justificación.
6. En una sola operación, el sistema cambia la beca de Suspendida a Activa, la suspensión a Resuelta y cada desembolso Detenido del periodo vigente a Programado.
7. El sistema registra BecaReactivada y DesembolsoReanudado por cada desembolso.
8. El sistema notifica al Becario la reactivación y al Administrador financiero los desembolsos reanudados. Fin.

### Flujos alternos

- FA-1 Sin matrícula vigente (paso 4): no hay constancia de matrícula ni reporte del periodo actual. El sistema no permite reactivar y pide primero el reporte académico (Área 5). La beca sigue Suspendida. Fin.
- FA-2 Sin justificación (paso 5): el sistema no reactiva. Retoma en el paso 4.
- FA-3 Fechas vencidas (paso 6): un desembolso Detenido cuya fecha ya pasó se vuelve Programado con fecha de hoy, para que el Administrador ajuste la fecha. Continúa en el paso 7.
- FA-4 Desembolsos de un periodo ya cerrado (paso 6): los Detenidos de un periodo anterior no se reanudan; se cancelan y su monto vuelve al disponible (HU-33 FA-4). Continúa en el paso 7.
- FA-5 Revocar en lugar de reactivar (paso 3): el Coordinador elige Revocar beca y continúa en HU-48. Fin.

**Postcondiciones:** beca Activa, suspensión Resuelta, desembolsos del periodo vigente Programados.

### Criterios de aceptación

- CA-47.1 Reactivación. Dada una beca Suspendida con 2 desembolsos Detenidos del periodo vigente y matrícula vigente, cuando el Coordinador reactiva con justificación, entonces la beca queda Activa, la suspensión Resuelta y los 2 desembolsos Programados.
- CA-47.2 Estatus académico requerido. Dada una beca Suspendida sin matrícula vigente registrada, cuando se intenta reactivar, entonces se rechaza.
- CA-47.3 Solo desde Suspendida. Dada una beca Revocada, cuando se intenta reactivar, entonces se rechaza (RN-19).
- CA-47.4 Periodo cerrado. Dado un desembolso Detenido de 300 de un periodo ya terminado, cuando se reactiva la beca, entonces ese desembolso queda Cancelado y el disponible sube 300.
- CA-47.5 Trazabilidad. Dada una reactivación, entonces la bitácora registra Coordinador, fecha y hora, justificación y la suspensión que resolvió.

**Bitácora:** BecaReactivada, DesembolsoReanudado, DesembolsoCancelado. Notificaciones: al Becario y al Administrador financiero.

## HU-48: Revocar una beca con código de un solo uso

- **RF:** RF-22
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Becario/a, Administrador financiero y Dirección (notificados)
- **Reglas:** RN-11, RN-19, RN-26, RN-02, RN-12, RN-03; consistencia bajo concurrencia (RNF)

Como Coordinador de programa, quiero revocar definitivamente una beca por retiro de la universidad, información falsa o incumplimiento grave, confirmando con un código de un solo uso, para retirar el beneficio y devolver al programa el presupuesto y el cupo no usados.

**Requisito OpenSpec:** El sistema MUST revocar una beca solo desde un estado activo (Otorgada, Activa, Suspendida o Renovada, según RD-15), con motivo documentado y código de un solo uso válido; en la misma operación MUST cancelar sus desembolsos Programados y Detenidos, liberar el presupuesto no desembolsado y el cupo, y conservar los montos ya desembolsados; y MUST NOT permitir ningún cambio de estado posterior.

**Precondiciones:** la beca está Otorgada, Activa, Suspendida o Renovada; el Coordinador es responsable del programa, inició sesión con verificación en dos pasos y no tiene conflicto declarado con el becario.

### Flujo principal

1. El Coordinador abre la beca y elige Revocar beca.
2. El sistema muestra la situación financiera: monto aprobado, desembolsado, desembolsos pendientes y monto que se liberará.
3. El sistema solicita la causa (retiro de la universidad, información falsa, incumplimiento grave u otra) y el motivo detallado.
4. El Coordinador completa y confirma su intención, con la advertencia de que la revocación es definitiva.
5. El sistema envía el código de un solo uso al Coordinador.
6. El Coordinador ingresa el código.
7. El sistema valida el código y, en una sola operación con la beca bloqueada: cambia la beca a Revocada; cambia sus desembolsos Programados y Detenidos a Cancelados; libera el monto no desembolsado y el cupo (HU-33 FA-4); resuelve la suspensión Vigente si la había; y cierra el compromiso pendiente si la beca estaba Otorgada.
8. El sistema conserva los desembolsos Pagados como desembolsados (no se reclaman automáticamente) y registra BecaRevocada (causa, motivo, montos liberados) y DesembolsoCancelado por cada uno.
9. El sistema notifica al Becario la revocación y su motivo; al Administrador financiero los desembolsos cancelados; y a la Dirección la revocación.
10. Si la lista de espera del ciclo de origen sigue vigente, el sistema propone al siguiente (HU-24). Fin.

### Flujos alternos

- FA-1 Sin motivo (paso 4): el sistema no continúa y exige causa y motivo. Retoma en el paso 3.
- FA-2 Código incorrecto (paso 7): el sistema lo rechaza e informa los intentos restantes. Retoma en el paso 6.
- FA-3 Código vencido o intentos agotados (paso 7): el sistema invalida el código, la beca no cambia y registra VerificacionFallida. El Coordinador puede reiniciar desde el paso 1. Fin.
- FA-4 Confirmación de pago en curso (paso 7): el bloqueo de la beca ordena las operaciones: si el pago entra primero, ese desembolso queda Pagado y no se cancela; si la revocación entra primero, el pago se rechaza (HU-43 FA-4). Continúa en el paso 8.
- FA-5 Beca Concluida o Revocada (paso 1): el sistema no ofrece la acción; esas becas no cambian de estado (RN-19). Fin.
- FA-6 Beca Otorgada (paso 1): por ejemplo, compromiso nunca entregado o información falsa antes del primer pago. Se permite por RD-15 con el mismo flujo: como aún no hay desembolsos, se libera el monto completo del primer periodo y el cupo, y el compromiso pendiente queda cerrado. Continúa en el paso 2.

**Postcondiciones:** beca Revocada definitivamente; desembolsos pendientes Cancelados; presupuesto no desembolsado y cupo devueltos al programa; pagos previos intactos en el historial.

### Criterios de aceptación

- CA-48.1 Revocación. Dada una beca Activa con 1.200 aprobados, 600 pagados y 2 desembolsos Programados de 300, cuando el Coordinador revoca con motivo y código válido, entonces la beca queda Revocada, los 2 desembolsos Cancelados, el comprometido baja 600, el cupo sube 1 y los 600 pagados siguen como desembolsados.
- CA-48.2 Desde Suspendida. Dada una beca Suspendida, cuando se revoca con código válido, entonces queda Revocada y la suspensión Resuelta.
- CA-48.3 Sin código no hay revocación. Dados 3 códigos incorrectos, entonces la beca sigue en su estado anterior y queda un evento de verificación fallida.
- CA-48.4 Irreversible. Dada una beca Revocada, cuando cualquier usuario intenta reactivarla o renovarla, entonces se rechaza.
- CA-48.5 Concurrencia. Dada una confirmación de pago y una revocación simultáneas sobre la misma beca, entonces el resultado es uno de los dos órdenes posibles, nunca un pago confirmado de una beca ya revocada.
- CA-48.6 Motivo obligatorio. Dada una revocación sin motivo, cuando se confirma, entonces no se envía el código.
- CA-48.7 Desde Otorgada. Dada una beca Otorgada de 600 con el compromiso Pendiente y vencido, cuando el Coordinador la revoca con la causa "compromiso no entregado" y código válido, entonces queda Revocada, el comprometido baja 600, el cupo sube 1 y el compromiso queda cerrado.

**Bitácora:** CodigoDeVerificacionEnviado, VerificacionFallida, BecaRevocada, DesembolsoCancelado, PresupuestoLiberado. Notificaciones: al Becario, al Administrador financiero y a la Dirección.

## HU-49: Consultar mi calendario y el estado de mis desembolsos

- **RF:** RF-19, RF-20 (necesidad del Becario en el PRD: "ver el estado de sus desembolsos")
- **Prioridad:** Debería tener
- **Actor principal:** Becario/a
- **Reglas:** protección de datos personales (RNF)

Como Becario/a, quiero ver el calendario de mis desembolsos y el estado de cada pago, para saber cuándo recibiré el dinero y si algo requiere mi atención.

**Requisito OpenSpec:** El sistema MUST mostrar al Becario, por periodo, cada desembolso de su beca con fecha, monto, destinatario y estado, el total pagado frente al monto aprobado, y la acción que se espera de él cuando un pago falló o fue devuelto; y MUST NOT mostrarle desembolsos de otros becarios.

**Precondiciones:** el Becario inició sesión y tiene al menos una beca.

### Flujo principal

1. El Becario entra a Mi beca › Desembolsos.
2. El sistema muestra el periodo actual: monto aprobado, total pagado y pendiente.
3. El sistema lista cada desembolso con fecha, monto, destinatario (yo o mi universidad), estado (Programado, Pagado, Fallido, Devuelto, Detenido o Cancelado) y, si está Pagado, la fecha de pago y la referencia.
4. El Becario puede elegir otro periodo para ver su historial. Fin.

### Flujos alternos

- FA-1 Sin calendario (paso 3): el sistema informa que los desembolsos aún no se han programado y, si faltan sus datos de pago o el compromiso, se lo indica con la acción correspondiente (HU-40, HU-37). Fin.
- FA-2 Pago fallido o devuelto (paso 3): el sistema resalta el desembolso, muestra el motivo y la acción esperada (verificar datos de pago, HU-41). Fin.
- FA-3 Beca suspendida (paso 2): el sistema muestra que los desembolsos están Detenidos, el motivo y lo que debe resolver. Fin.
- FA-4 Acceso ajeno: si se solicita el calendario de otra beca, el sistema niega el acceso. Fin.

**Postcondiciones:** ninguna; es una consulta.

### Criterios de aceptación

- CA-49.1 Calendario. Dada una beca con aprobado 1.200, un desembolso Pagado de 300 y tres Programados de 300, cuando el becario consulta, entonces ve pagado 300, pendiente 900 y los cuatro desembolsos con su estado.
- CA-49.2 Devuelto con acción. Dado un desembolso Devuelto por cuenta inexistente, cuando el becario consulta, entonces ve el motivo y la acción de verificar sus datos de pago.
- CA-49.3 Suspendida. Dada una beca Suspendida, cuando consulta, entonces ve sus desembolsos Detenidos y lo que debe resolver.
- CA-49.4 Solo lo propio. Dado un becario autenticado, cuando solicita los desembolsos de otra beca, entonces se le niega el acceso.

**Bitácora:** no aplica (consulta). **Notificación:** ninguna.

## HU-50: Generar el reporte de estado financiero por programa

- **RF:** RF-23
- **Prioridad:** Debería tener
- **Actor principal:** Administrador financiero
- **Secundarios:** Dirección y Coordinador de programa (consultan); Donante (receptor del archivo, no entra a la plataforma)
- **Reglas:** RN-04, RN-05, RN-12, RN-03; datos sensibles agregados (RN-22); procesamiento en segundo plano y consultas sin afectar lo transaccional (RNF)

Como Administrador financiero, quiero generar por programa el presupuesto comprometido, desembolsado y disponible, considerando becas pendientes, suspendidas y revocadas, y exportarlo, para reportar a la Dirección y a los donantes la ejecución real de los fondos.

**Requisito OpenSpec:** El sistema MUST generar por programa y periodo el presupuesto total, comprometido, desembolsado y disponible con las fórmulas de las convenciones del Área 3, desglosado por estado de beca y de desembolso, y MUST permitir exportarlo en CSV y PDF sin datos personales individuales.

**Precondiciones:** el usuario inició sesión con verificación en dos pasos y tiene rol de Administrador financiero, Dirección, o es Coordinador responsable del programa.

### Flujo principal

1. El Administrador entra a Reportes financieros y elige Estado financiero por programa.
2. El sistema solicita el programa (uno o todos), el periodo académico y, opcionalmente, el donante.
3. El Administrador elige los criterios y solicita el reporte.
4. El sistema calcula, por programa: presupuesto total y aportes por donante; comprometido desglosado (ofertas emitidas, becas Otorgadas, Activas, Suspendidas y Renovadas sin desembolsar, renovaciones pendientes); desembolsado (pagados menos devueltos); disponible; cantidad de becas por estado; montos liberados por revocación y desembolsos Fallidos o Devueltos sin resolver.
5. El sistema muestra el reporte con la fecha y hora de corte.
6. El Administrador elige Exportar y el formato (CSV o PDF).
7. El sistema genera el archivo sin nombres, identificaciones ni datos socioeconómicos de becarios, lo deja disponible para descarga y registra ReporteFinancieroExportado. Fin.

### Flujos alternos

- FA-1 Sin datos (paso 4): no hay aportes ni becas para los criterios; el sistema lo informa y conserva los filtros. Retoma en el paso 3.
- FA-2 Reporte grande (paso 4): si incluye todos los programas o varios periodos, el sistema lo genera en segundo plano, informa "Generando reporte" y notifica al usuario cuando el archivo está listo, sin afectar las operaciones de los demás usuarios. Continúa en el paso 5.
- FA-3 Filtrado por donante (paso 4): el reporte muestra solo los programas que financia ese donante y su aporte frente a lo desembolsado del programa. Continúa en el paso 5.
- FA-4 Formato no elegido (paso 6): el sistema pide elegir CSV o PDF. Retoma en el paso 6.
- FA-5 Coordinador: solo puede generar el reporte de sus programas. Fin.

**Postcondiciones:** reporte consultado o archivo exportado con fecha de corte; la exportación queda en la bitácora.

### Criterios de aceptación

- CA-50.1 Cálculo. Dado un programa con total 50.000, comprometido 20.000 y desembolsado 12.000, cuando se genera el reporte, entonces muestra disponible 18.000 y el desglose del comprometido.
- CA-50.2 Estados considerados. Dadas una beca Suspendida con 600 sin pagar y una Revocada que liberó 600, entonces el reporte cuenta los 600 de la suspendida como comprometidos y los 600 de la revocada como liberados.
- CA-50.3 Devueltos. Dado un desembolso Devuelto de 300, entonces no suma en desembolsado y aparece como pendiente de resolver.
- CA-50.4 Exportación. Dado un reporte generado, cuando se exporta en CSV y en PDF, entonces ambos archivos contienen las mismas cifras y ningún nombre ni identificación de becario.
- CA-50.5 Segundo plano. Dado un reporte de todos los programas y periodos, cuando se solicita, entonces se genera en segundo plano y el usuario recibe aviso al terminar.

**Bitácora:** ReporteFinancieroExportado (usuario, criterios, formato, fecha de corte). **Notificación:** al usuario cuando un reporte en segundo plano está listo.

Nota: el envío al donante lo hace el equipo de la Fundación con el archivo exportado (el portal de donantes está fuera de alcance). El reporte de impacto con becarios y resultados académicos es RF-33 (Área 6).

## HU-51: Entregar el reporte académico del periodo

- **RF:** RF-24
- **Prioridad:** Debe tener
- **Actor principal:** Becario/a
- **Secundarios:** Sistema (HU-54); Coordinador de programa (notificado si hay entrega tardía)
- **Reglas:** RN-14, RN-13, RD-01, RD-17, RN-03

Como Becario/a, quiero entregar el reporte académico de cada periodo con mi promedio, materias aprobadas y reprobadas, estado de matrícula y las condiciones que pide mi programa, para demostrar que sigo cumpliendo las condiciones de permanencia.

**Requisito OpenSpec:** El sistema MUST registrar el reporte académico de un periodo solo con todos los datos estructurados obligatorios (promedio, materias aprobadas, materias reprobadas, estado de matrícula), las condiciones obligatorias del programa y las constancias en Firebase; si se entrega después de la fecha límite MUST aceptarlo con la marca Entrega tardía y alertar al Coordinador.

**Precondiciones:** el Becario inició sesión; tiene una beca Activa, Renovada o Suspendida que cubrió el periodo; no hay un reporte de ese periodo ya recibido de la universidad (HU-52).

### Flujo principal

1. El Becario entra a Mi beca › Reporte académico y elige el periodo que terminó.
2. El sistema muestra la fecha límite de entrega y el formulario: promedio del periodo (en la escala de su universidad), materias aprobadas, materias reprobadas, estado de matrícula para el siguiente periodo (inscrito, no inscrito o retirado), constancia de notas y constancia de inscripción; más cada condición de permanencia del programa con su tipo (por ejemplo, horas de servicio: número; informe de voluntariado: archivo).
3. El Becario completa los campos y adjunta los archivos.
4. El sistema valida cada campo según su tipo y rango (promedio dentro de la escala, cantidades enteras no negativas), que estén todas las condiciones obligatorias y el formato de los archivos (RD-01).
5. El sistema guarda las constancias en Firebase, registra el reporte en estado Recibido con origen Becario y registra ReporteAcademicoRecibido.
6. El sistema ejecuta la evaluación de permanencia (HU-54) y confirma la entrega al Becario. Fin.

### Flujos alternos

- FA-1 Entrega tardía (paso 5): la fecha límite ya pasó. El sistema acepta el reporte, lo marca Entrega tardía, registra ReporteAcademicoTardio y alerta al Coordinador. Continúa en el paso 6.
- FA-2 Campo inválido o condición faltante (paso 4): el sistema señala cada campo con el rango o el tipo esperado y no guarda. Retoma en el paso 3.
- FA-3 Reporte ya enviado por la universidad (paso 1): el sistema muestra el reporte certificado por la universidad y no pide uno nuevo; el Becario solo carga las condiciones propias del programa que la universidad no informa (por ejemplo, horas de servicio). Continúa en el paso 3 con esos campos.
- FA-4 Corregir un reporte (paso 1): antes de que sea Evaluado, el Becario puede reemplazarlo; la versión anterior se conserva. Después de evaluado, la corrección la pide por mensajería al Coordinador. Fin.

**Postcondiciones:** reporte Recibido del periodo, con constancias en Firebase, marca de entrega tardía si aplica, y evaluación de permanencia en curso.

### Criterios de aceptación

- CA-51.1 Entrega a tiempo. Dada una fecha límite 2027-02-15, cuando el becario entrega el 2027-02-10 promedio 16,5/20, 6 aprobadas, 0 reprobadas, inscrito, y sus constancias, entonces el reporte queda Recibido sin marca de tardía.
- CA-51.2 Entrega tardía. Dada la fecha límite 2027-02-15, cuando el becario entrega el 2027-02-18, entonces el reporte se acepta con la marca Entrega tardía y el Coordinador recibe la alerta.
- CA-51.3 Rango. Dada una escala 0–20, cuando se ingresa promedio 21, entonces se rechaza.
- CA-51.4 Condición del programa. Dado un programa que exige 40 horas de servicio como condición obligatoria, cuando el becario no las informa, entonces el reporte no se guarda.
- CA-51.5 Constancias en Firebase. Dado un reporte recibido, entonces sus constancias están en el servicio de archivos de la Fundación asociadas a la beca y al periodo.

**Bitácora:** ReporteAcademicoRecibido, ReporteAcademicoTardio. **Notificación:** confirmación al Becario; alerta al Coordinador si es tardía.

## HU-52: Recibir el reporte académico desde la universidad aliada

- **RF:** RF-24 ("si hay un convenio formal de intercambio de datos con la universidad, la información puede venir directamente de ella")
- **Prioridad:** Debe tener
- **Actor principal:** Enlace de universidad aliada (sistema externo, API simulada)
- **Secundarios:** Sistema (consulta y normaliza); Coordinador de programa (alertas)
- **Reglas:** RD-17, RN-14, RN-03

Como Enlace de universidad aliada, quiero certificar a la Fundación el rendimiento académico y la matrícula de los becarios de mi universidad, para que su seguimiento no dependa de que cada becario lo cargue.

**Requisito OpenSpec:** Para cada universidad con convenio de intercambio de datos, el sistema MUST obtener por su API el reporte académico de los becarios al terminar el periodo, MUST normalizarlo a un formato y una escala comunes sin importar el formato de cada universidad, MUST registrarlo con origen Universidad y MUST tratarlo como el dato prevaleciente frente al declarado por el becario.

**Precondiciones:** la universidad aliada tiene convenio Vigente con intercambio de datos activado y su conexión configurada (dirección de la API, credenciales en variables de entorno, formato y escala de notas); el periodo académico terminó.

### Flujo principal

1. Al terminar el periodo, el proceso programado identifica las universidades con intercambio de datos y sus becarios con beca que cubrió ese periodo.
2. El sistema consulta la API de cada universidad con la identificación de cada becario y el periodo.
3. La universidad responde con promedio, materias aprobadas, materias reprobadas y estado de matrícula, en su propio formato y escala.
4. El sistema traduce la respuesta al formato común de la Fundación con el adaptador de esa universidad (por ejemplo, promedio 8,4/10 se registra como 16,8/20).
5. El sistema valida los datos normalizados (rangos y campos obligatorios).
6. El sistema registra el reporte en estado Recibido con origen Universidad y registra ReporteAcademicoCertificadoPorUniversidad.
7. El sistema notifica al Becario que su universidad certificó el reporte y que solo debe completar las condiciones propias del programa que la universidad no informa (HU-51 FA-3).
8. Con el reporte completo, el sistema ejecuta la evaluación de permanencia (HU-54). Fin.

### Flujos alternos

- FA-1 API no disponible (paso 2): el sistema reintenta en segundo plano (3 intentos espaciados, configurable); si sigue fallando, alerta al Coordinador y a la Dirección y el becario conserva la vía de HU-51. Fin.
- FA-2 Becario no encontrado (paso 3): la universidad no reconoce la identificación; el sistema marca al becario como "sin certificación de la universidad" y alerta al Coordinador. Continúa con el siguiente.
- FA-3 Datos inválidos (paso 5): la respuesta trae valores fuera de rango o incompletos; el sistema no registra el reporte, guarda la respuesta para revisión y alerta al Coordinador. Continúa con el siguiente.
- FA-4 Difiere de lo declarado por el becario (paso 6): si el becario ya había entregado un reporte (HU-51), el de la universidad prevalece, el del becario se conserva y el caso se marca "Discrepancia de reporte" para el Coordinador (RD-17). Continúa en el paso 7.
- FA-5 Retiro o matrícula no vigente (paso 3): si la universidad informa que el becario se retiró, el sistema lo registra y alerta al Coordinador como posible causa de revocación (RF-22). Continúa en el paso 6.
- FA-6 Consulta de matrícula puntual: para reactivar una beca (HU-47), el Coordinador puede pedir a la API solo la matrícula vigente del becario; se aplica el mismo adaptador. Fin.

**Postcondiciones:** reporte certificado por la universidad, normalizado y registrado, o alerta al Coordinador con la causa.

### Criterios de aceptación

- CA-52.1 Certificación. Dada una universidad con intercambio de datos y un becario con beca en 2026-2, cuando termina 2026-2, entonces existe un reporte de ese periodo con origen Universidad.
- CA-52.2 Normalización. Dadas dos universidades que responden promedio 8,4 en escala 0–10 y 16,8 en escala 0–20, entonces ambas quedan registradas como 16,8 en la escala común.
- CA-52.3 Prevalece la universidad. Dado un reporte del becario con promedio 17 y uno de la universidad con 15, entonces el reporte vigente es el de 15 y el caso queda marcado para el Coordinador.
- CA-52.4 API caída. Dada una API que falla en los 3 intentos, entonces el Coordinador y la Dirección reciben la alerta y el becario puede entregar su reporte por HU-51.
- CA-52.5 Sin credenciales en el código. Dada la configuración de una universidad, entonces sus credenciales se leen de variables de entorno y no aparecen en el repositorio.
- CA-52.6 Retiro informado. Dada una respuesta con estado "retirado", entonces el Coordinador recibe la alerta de posible revocación.

**Bitácora:** ReporteAcademicoCertificadoPorUniversidad, ConsultaAUniversidadFallida, DiscrepanciaDeReporteDetectada. Notificaciones: al Becario (reporte certificado) y al Coordinador (alertas).

Nota de diseño (para design.md): la API de cada universidad se simula en Postman. El dominio define un puerto "proveedor de estatus académico" y cada universidad tiene un adaptador que traduce su formato (patrón Adapter, con una fábrica que elige el adaptador según la universidad). Es el "patrón para manejar las diferentes API de las universidades" de las notas de clase.

## HU-53: Alertar el reporte académico no entregado

- **RF:** RF-24
- **Prioridad:** Debe tener
- **Actor principal:** Sistema (proceso programado diario)
- **Secundarios:** Coordinador de programa y Becario/a (notificados)
- **Disparador:** vence la fecha límite del reporte académico de un periodo
- **Reglas:** RN-14, RN-03

Como Sistema, quiero alertar al Coordinador y al becario cuando vence la fecha límite y no hay reporte académico del periodo, para que ningún seguimiento dependa de que alguien lo recuerde.

**Requisito OpenSpec:** Al vencer la fecha límite del reporte académico, el sistema MUST identificar cada beca que cubrió el periodo y no tiene reporte (ni del becario ni de la universidad) y MUST notificar al becario y al Coordinador responsable, repitiendo el aviso hasta que el reporte llegue o el Coordinador decida.

**Precondiciones:** venció la fecha límite del reporte académico del periodo.

### Flujo principal

1. El proceso programado detecta que venció la fecha límite del periodo.
2. El sistema identifica las becas Activas, Renovadas o Suspendidas que cubrieron el periodo y no tienen reporte Recibido.
3. Por cada una, el sistema registra ReporteAcademicoNoEntregado y notifica al Becario que su reporte está vencido y qué debe hacer (HU-51).
4. El sistema envía al Coordinador un resumen con los becarios sin reporte, días de atraso y enlace a cada beca. Fin.

### Flujos alternos

- FA-1 Sigue sin reporte: cada 7 días (configurable) el sistema repite el aviso al Becario y al Coordinador; la tercera vez propone al Coordinador aplicar la consecuencia del programa por incumplimiento (HU-55). Fin.
- FA-2 Beca en pausa (paso 2): una beca Suspendida de tipo pausa solicitada que no cursó el periodo no se alerta. Continúa con la siguiente.
- FA-3 Reporte llega después (cualquier paso): al recibirse (HU-51 con marca tardía o HU-52), las alertas de esa beca se detienen. Fin.
- FA-4 Proceso interrumpido: al reanudarse no repite notificaciones ya enviadas para el mismo día. Fin.

**Postcondiciones:** cada beca sin reporte vencido está señalada y sus responsables avisados.

### Criterios de aceptación

- CA-53.1 Alerta. Dada una beca Activa que cubrió 2026-2 sin reporte, cuando vence la fecha límite, entonces el becario y el Coordinador reciben la alerta.
- CA-53.2 Con reporte no alerta. Dada una beca con reporte de la universidad, cuando vence la fecha límite, entonces no hay alerta.
- CA-53.3 Repetición. Dada una beca sin reporte 14 días después del vencimiento, entonces se enviaron 3 avisos y el Coordinador recibió la propuesta de consecuencia.
- CA-53.4 Pausa. Dada una beca en pausa durante todo el periodo, entonces no se alerta.

**Bitácora:** ReporteAcademicoNoEntregado. Notificaciones: al Becario (acción esperada) y al Coordinador (resumen). Los recordatorios antes del vencimiento son del Área 6 (RF-30).

## HU-54: Evaluar el cumplimiento de las condiciones de permanencia

- **RF:** RF-25
- **Prioridad:** Debe tener
- **Actor principal:** Sistema
- **Secundarios:** Becario/a y Coordinador de programa (notificados)
- **Disparador:** un reporte académico queda completo (HU-51 o HU-52)
- **Reglas:** RD-19, RN-03

Como Sistema, quiero comparar el reporte académico con todas las condiciones de permanencia del programa y proponer la consecuencia que corresponde, para que ningún incumplimiento pase inadvertido y el becario sepa exactamente qué no cumplió.

**Requisito OpenSpec:** Con cada reporte académico completo, el sistema MUST evaluar cada condición de permanencia configurada en el programa, MUST registrar el resultado Cumple o No cumple con la lista de condiciones incumplidas, y cuando no cumple MUST determinar la consecuencia más severa configurada: aplicar automáticamente el llamado de atención o proponer al Coordinador la suspensión o la revocación.

**Precondiciones:** existe un reporte académico Recibido y completo del periodo; el programa tiene condiciones de permanencia (HU-27).

### Flujo principal

1. El sistema toma el reporte vigente del periodo (el de la universidad si existe, RD-17) y las condiciones de permanencia del programa.
2. El sistema evalúa cada condición según su tipo: número frente a su mínimo o máximo (por ejemplo, promedio ≥ 15/20, materias reprobadas ≤ 1), sí o no, archivo presente, texto presente.
3. Todas las condiciones se cumplen.
4. El sistema registra la evaluación de permanencia Cumple, cambia el reporte a Evaluado y registra PermanenciaCumplida.
5. El sistema informa al Becario que cumple las condiciones del periodo. Fin.

### Flujos alternos

- FA-1 No cumple (paso 3): el sistema registra No cumple con cada condición incumplida (valor esperado y valor obtenido) y toma la consecuencia más severa configurada entre ellas (revocación > suspensión > llamado de atención). Registra PermanenciaIncumplida. Continúa en FA-2 o FA-3.
- FA-2 Consecuencia: llamado de atención: el sistema lo aplica automáticamente: registra LlamadoDeAtencionRegistrado sin cambiar el estado de la beca y notifica al Becario la condición incumplida y qué debe lograr el próximo periodo. Fin.
- FA-3 Consecuencia: suspensión o revocación: el sistema no cambia la beca; registra la propuesta, notifica al Coordinador para decidir (HU-55) e informa al Becario la condición incumplida y que su caso está en revisión. Fin.
- FA-4 Reporte con discrepancia (paso 1): si el caso está marcado "Discrepancia de reporte" (HU-52 FA-4), la evaluación usa el reporte de la universidad y advierte al Coordinador. Continúa en el paso 2.
- FA-5 Reporte corregido: si el reporte se reemplaza antes de aplicarse la consecuencia, la evaluación se repite y la anterior se conserva en el historial. Fin.

**Postcondiciones:** evaluación de permanencia registrada para el periodo; llamado de atención aplicado o propuesta pendiente para el Coordinador.

### Criterios de aceptación

- CA-54.1 Cumple. Dadas las condiciones promedio ≥ 15 y reprobadas ≤ 1, y un reporte con 16,5 y 0 reprobadas, entonces el resultado es Cumple.
- CA-54.2 Todas las condiciones. Dado un programa que exige promedio ≥ 15 y 40 horas de servicio, y un reporte con 16 y 20 horas, entonces el resultado es No cumple por horas de servicio, aunque el promedio cumpla.
- CA-54.3 Consecuencia más severa. Dadas dos condiciones incumplidas con consecuencias "llamado de atención" y "suspensión", entonces se propone la suspensión.
- CA-54.4 Llamado automático. Dada una sola condición incumplida con consecuencia "llamado de atención", entonces queda registrado, el becario es notificado y la beca no cambia de estado.
- CA-54.5 Sin cambio automático grave. Dada una propuesta de revocación, entonces la beca sigue en su estado hasta que el Coordinador decida.
- CA-54.6 Claridad para el becario. Dado un No cumple, cuando el becario consulta, entonces ve cada condición incumplida con el valor esperado, el obtenido y el siguiente paso.

**Bitácora:** PermanenciaCumplida, PermanenciaIncumplida, LlamadoDeAtencionRegistrado. Notificaciones: al Becario (resultado y siguiente paso) y al Coordinador (propuestas).

## HU-55: Aplicar la consecuencia por incumplimiento

- **RF:** RF-25
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundario:** Becario/a (notificado)
- **Reglas:** RD-19, RN-19, RN-02, RN-03

Como Coordinador de programa, quiero confirmar, ajustar o descartar con justificación la consecuencia que propone el sistema por un incumplimiento, para que la decisión sobre el becario sea humana, justificada y siga la política del programa.

**Requisito OpenSpec:** El sistema MUST mostrar al Coordinador cada propuesta de suspensión o revocación por incumplimiento y MUST registrar su decisión con justificación; confirmar una suspensión MUST ejecutar HU-45 y confirmar una revocación MUST ejecutar HU-48 (con su código de un solo uso).

**Precondiciones:** existe una propuesta de consecuencia pendiente (HU-54 FA-3 o HU-53 FA-1); el Coordinador es responsable del programa, inició sesión con verificación en dos pasos y no tiene conflicto declarado con el becario.

### Flujo principal

1. El Coordinador abre la bandeja Incumplimientos por decidir.
2. El sistema muestra cada caso: becario, periodo, condiciones incumplidas (esperado y obtenido), consecuencia propuesta, historial de llamados de atención y suspensiones anteriores, y el reporte académico.
3. El Coordinador elige Confirmar consecuencia y escribe la justificación.
4. Si la consecuencia es suspensión, el sistema continúa en HU-45 con el tipo por incumplimiento, el motivo precargado y la acción esperada sugerida (por ejemplo, "presentar plan de recuperación académica").
5. Si la consecuencia es revocación, el sistema continúa en HU-48 con la causa "incumplimiento grave" precargada.
6. El sistema registra ConsecuenciaConfirmada ligada a la evaluación de permanencia. Fin.

### Flujos alternos

- FA-1 Ajustar la consecuencia (paso 3): el Coordinador elige una consecuencia distinta (más leve o más severa) dentro de las del programa y la justifica; el sistema registra ConsecuenciaAjustada y ejecuta la elegida (llamado de atención, HU-45 o HU-48). Fin.
- FA-2 Descartar (paso 3): por ejemplo, el reporte tenía un error que ya se corrigió. El Coordinador descarta con justificación; el sistema registra ConsecuenciaDescartada y notifica al Becario. Fin.
- FA-3 Sin justificación (paso 3): el sistema no registra ninguna decisión. Retoma en el paso 3.
- FA-4 La beca cambió de estado (paso 4 o 5): si mientras tanto la beca se concluyó o revocó, el sistema cierra la propuesta como no aplicable. Fin.

**Postcondiciones:** la propuesta queda decidida con justificación; la beca quedó igual (llamado o descarte), Suspendida o Revocada.

### Criterios de aceptación

- CA-55.1 Confirmar suspensión. Dada una propuesta de suspensión, cuando el Coordinador la confirma con justificación, entonces la beca queda Suspendida con tipo por incumplimiento y el becario recibe el motivo y la acción esperada.
- CA-55.2 Confirmar revocación. Dada una propuesta de revocación, cuando el Coordinador la confirma, entonces se pide el código de un solo uso y, con código válido, la beca queda Revocada.
- CA-55.3 Ajuste. Dada una propuesta de revocación, cuando el Coordinador la cambia por suspensión con justificación, entonces la beca queda Suspendida y la bitácora registra la consecuencia propuesta y la elegida.
- CA-55.4 Descarte. Dada una propuesta, cuando el Coordinador la descarta con justificación, entonces la beca no cambia y el becario es notificado.
- CA-55.5 Justificación obligatoria. Dada una decisión sin justificación, entonces no se registra.

**Bitácora:** ConsecuenciaConfirmada, ConsecuenciaAjustada, ConsecuenciaDescartada (con la propuesta original y la justificación). **Notificación:** al Becario, la decisión y qué debe hacer.

## HU-56: Solicitar la renovación de la beca

- **RF:** RF-26
- **Prioridad:** Debe tener
- **Actor principal:** Becario/a
- **Secundarios:** Sistema (HU-33); Coordinador de programa (notificado)
- **Reglas:** RN-20, RN-05, RN-14, RD-16, RD-18, RN-03

Como Becario/a, quiero solicitar dentro de la ventana de renovación que mi beca continúe el siguiente periodo académico, para seguir recibiendo el beneficio.

**Requisito OpenSpec:** El sistema MUST aceptar una solicitud de renovación solo dentro de la ventana de renovación, para becas Activas o Renovadas cuyos periodos cubiertos sean menos que la duración del programa; al registrarla MUST reservar el monto del siguiente periodo como presupuesto comprometido (HU-33).

**Precondiciones:** el Becario inició sesión; la beca está Activa o Renovada; la ventana de renovación del periodo está abierta (días antes del fin del periodo configurados en HU-27); la beca tiene periodos de duración disponibles; no hay otra solicitud para el siguiente periodo.

### Flujo principal

1. El Becario ve en Mi beca el aviso "Ventana de renovación abierta hasta {fecha}" y elige Solicitar renovación.
2. El sistema muestra el siguiente periodo, el monto estimado (según la cobertura y el costo de matrícula de referencia de ese periodo), los periodos que le quedan y las condiciones de renovación (promedio mínimo para renovar).
3. El Becario confirma la solicitud.
4. El sistema verifica con la hora del servidor que la ventana sigue abierta y que la beca cumple las precondiciones.
5. El sistema solicita la reserva del monto del siguiente periodo (HU-33).
6. El sistema registra la solicitud en estado Pendiente de evaluación, ligada a la beca y al periodo siguiente, y registra RenovacionSolicitada.
7. El sistema confirma al Becario y notifica al Coordinador que hay una solicitud por evaluar (HU-57). Fin.

### Flujos alternos

- FA-1 Ventana cerrada o no abierta (paso 4): el sistema no registra la solicitud e informa las fechas de la ventana. Fin.
- FA-2 Duración cumplida (paso 1): el sistema no ofrece renovar e informa que la beca termina con este periodo (HU-58). Fin.
- FA-3 Beca suspendida (paso 1): el sistema no ofrece renovar e indica que primero debe resolverse la suspensión (HU-47); si la suspensión se resuelve dentro de la ventana, puede solicitarla. Fin.
- FA-4 Presupuesto insuficiente (paso 5): HU-33 rechaza la reserva. El sistema registra igual la solicitud, marcada "sin presupuesto reservado", y lo advierte al Coordinador; la aprobación volverá a intentar la reserva (HU-57). Continúa en el paso 7.
- FA-5 Falta el costo de matrícula del siguiente periodo (paso 2): el sistema registra la solicitud con el monto pendiente de calcular, sin reserva, y alerta a la Dirección (HU-31 FA-3). Continúa en el paso 7.
- FA-6 Solicitud duplicada (paso 4): si ya existe una solicitud para el siguiente periodo, el sistema muestra la existente. Fin.

**Postcondiciones:** solicitud Pendiente de evaluación y, si hubo presupuesto, monto del siguiente periodo comprometido.

### Criterios de aceptación

- CA-56.1 Solicitud válida. Dada una beca Activa de 4 periodos que cubrió 1, con ventana abierta y costo del siguiente periodo 1.350 al 50%, cuando el becario solicita, entonces queda una solicitud Pendiente de evaluación y el comprometido del programa sube 675.
- CA-56.2 Fuera de ventana. Dada una ventana que cerró el 2026-12-15, cuando el becario solicita el 2026-12-16, entonces se rechaza.
- CA-56.3 Duración cumplida. Dada una beca de 4 periodos que ya cubrió 4, entonces no se ofrece la renovación.
- CA-56.4 Desde Renovada. Dada una beca Renovada con periodos disponibles, cuando solicita dentro de la ventana, entonces se registra la solicitud.
- CA-56.5 Sin presupuesto. Dado un programa sin disponible, cuando el becario solicita, entonces la solicitud se registra marcada "sin presupuesto reservado" y el Coordinador es advertido.

**Bitácora:** RenovacionSolicitada, PresupuestoReservado o ReservaDePresupuestoRechazada. Notificaciones: al Becario (confirmación) y al Coordinador (por evaluar). El recordatorio de que la ventana está por cerrar es del Área 6 (RF-30).

## HU-57: Evaluar la solicitud de renovación

- **RF:** RF-26
- **Prioridad:** Debe tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Sistema (HU-33); Becario/a y Administrador financiero (notificados)
- **Reglas:** RN-20, RN-05, RN-24, RD-16, RD-18, RN-02, RN-03

Como Coordinador de programa, quiero aprobar o rechazar cada solicitud de renovación según el cumplimiento académico del becario y el presupuesto del programa, para extender la beca solo a quien cumple y con fondos asegurados.

**Requisito OpenSpec:** El sistema MUST aprobar una renovación solo si la evaluación de permanencia del periodo es Cumple, el promedio alcanza el mínimo de renovación del programa y el monto del siguiente periodo está reservado; al aprobar MUST cambiar la beca a Renovada para el nuevo periodo, y al rechazar MUST exigir motivo, liberar la reserva y concluir la beca.

**Precondiciones:** la solicitud está Pendiente de evaluación; existe la evaluación de permanencia del periodo que termina (HU-54); no hay una consecuencia por incumplimiento pendiente (HU-55); el Coordinador es responsable del programa, inició sesión con verificación en dos pasos y no tiene conflicto declarado con el becario.

### Flujo principal

1. El Coordinador abre la bandeja Renovaciones por evaluar.
2. El sistema muestra cada solicitud con: becario, periodo siguiente, monto, si está reservado, resultado de permanencia, promedio frente al mínimo de renovación, historial de la beca y disponible del programa.
3. El Coordinador selecciona una solicitud que cumple y elige Aprobar renovación.
4. El sistema verifica las condiciones del requisito (cumplimiento, promedio y reserva).
5. El sistema cambia la solicitud a Aprobada y la beca a Renovada (desde Activa o desde Renovada), suma un periodo cubierto y fija el monto aprobado del nuevo periodo; registra RenovacionAprobada y BecaRenovada.
6. El sistema notifica al Becario la renovación y al Administrador financiero que puede programar los desembolsos del nuevo periodo (HU-42). Fin.

### Flujos alternos

- FA-1 Rechazar por incumplimiento académico (paso 3): la permanencia es No cumple o el promedio no alcanza el mínimo de renovación. El Coordinador elige Rechazar renovación y escribe el motivo. El sistema cambia la solicitud a Rechazada, libera la reserva (HU-33 FA-4), registra RenovacionRechazada y notifica al Becario el motivo. La beca pasa a Concluida al terminar el periodo en curso o de inmediato si ya terminó (HU-58). Fin.
- FA-2 Sin presupuesto reservado (paso 4): el sistema intenta de nuevo la reserva (HU-33). Si la obtiene, continúa en el paso 5. Si no, informa al Coordinador el disponible; el Coordinador rechaza con el motivo "sin presupuesto disponible en el programa" (FA-1, sin afectar el registro académico del becario). Fin.
- FA-3 Aprobar sin cumplimiento (paso 4): el sistema no lo permite: la renovación depende del cumplimiento académico (RF-26). Si el Coordinador considera que hay un error, primero corrige el reporte o descarta la consecuencia (HU-55). Fin.
- FA-4 Reporte aún no evaluado (paso 2): la solicitud aparece como "en espera del reporte académico"; el sistema no permite decidir. Mientras tanto, el cambio de periodo no interrumpe la beca (RF-38). Fin.
- FA-5 Rechazo sin motivo (FA-1): el sistema no registra el rechazo. Retoma en FA-1.

**Postcondiciones:** aprobar → beca Renovada con un periodo más y monto comprometido. Rechazar → solicitud Rechazada, reserva liberada, beca encaminada a Concluida.

### Criterios de aceptación

- CA-57.1 Aprobación. Dada una solicitud con permanencia Cumple, promedio 16 frente a un mínimo de 15 y 675 reservados, cuando el Coordinador aprueba, entonces la beca queda Renovada, con un periodo cubierto más y monto aprobado de 675 para el nuevo periodo.
- CA-57.2 Rechazo académico. Dada una solicitud con promedio 13 frente a un mínimo de 15, cuando el Coordinador la rechaza con motivo, entonces la solicitud queda Rechazada, el comprometido baja 675 y la beca queda Concluida al terminar el periodo.
- CA-57.3 Sin cumplimiento no se aprueba. Dada una permanencia No cumple, cuando el Coordinador intenta aprobar, entonces se rechaza la acción.
- CA-57.4 Presupuesto. Dada una solicitud sin reserva y un disponible menor al monto, cuando se intenta aprobar, entonces no se aprueba y se informa el disponible.
- CA-57.5 Renovación sucesiva. Dada una beca Renovada con una nueva solicitud que cumple, cuando se aprueba, entonces sigue Renovada con un periodo cubierto más.
- CA-57.6 Sin interrupción. Dada una solicitud pendiente cuando cambia el periodo actual, entonces la beca conserva su estado hasta la decisión.

**Bitácora:** RenovacionAprobada, BecaRenovada, RenovacionRechazada. Notificaciones: al Becario (resultado y motivo) y al Administrador financiero (programar desembolsos).

## HU-58: Concluir las becas sin renovación o con la duración cumplida

- **RF:** RF-26 ("si el becario no solicita la renovación a tiempo, la beca se da por concluida en ese programa, salvo excepción definida por el programa") y reglas de estado del PRD
- **Prioridad:** Debe tener
- **Actor principal:** Sistema (proceso programado; según las notas de clase, tarea periódica)
- **Secundarios:** Becario/a, Coordinador de programa y Administrador financiero (notificados)
- **Disparadores:** cierre de la ventana de renovación y fin del periodo académico
- **Reglas:** RN-20, RN-24, RN-19, RD-16, RD-18, RN-03

Como Sistema, quiero concluir al terminar el periodo las becas que no pidieron renovación, cuya renovación fue rechazada o que cumplieron su duración, para liberar su presupuesto y su cupo sin depender de que alguien lo recuerde.

**Requisito OpenSpec:** Al cerrar la ventana de renovación, el sistema MUST señalar las becas Activas o Renovadas sin solicitud; al terminar el periodo MUST cambiar a Concluida cada beca Activa o Renovada que no pidió renovación (sin excepción autorizada), cuya renovación fue rechazada o que completó su duración, cancelando sus desembolsos pendientes y liberando lo no desembolsado y el cupo.

**Precondiciones:** se cerró la ventana de renovación (paso 1) o terminó el periodo académico (paso 4).

### Flujo principal

1. Al cerrar la ventana de renovación, el proceso identifica las becas Activas o Renovadas con periodos disponibles y sin solicitud.
2. El sistema las marca "sin solicitud de renovación" y registra RenovacionNoSolicitada.
3. El sistema notifica a cada Becario que su beca concluirá al terminar el periodo, y al Coordinador la lista.
4. Al terminar el periodo, el proceso identifica las becas Activas o Renovadas que: están marcadas sin solicitud, tienen la renovación Rechazada o completaron su duración.
5. Por cada una, el sistema cambia la beca a Concluida, cancela sus desembolsos Programados o Detenidos, libera lo no desembolsado y el cupo (HU-33 FA-4) y registra BecaConcluida con su causa.
6. El sistema notifica al Becario la conclusión y su causa, y al Coordinador y al Administrador financiero el resumen. Fin.

### Flujos alternos

- FA-1 Excepción del programa (paso 2): si el programa define una excepción a la conclusión automática (HU-27), el sistema avisa al Coordinador, que puede autorizar con justificación una solicitud tardía dentro de un plazo; si la autoriza, el becario solicita por HU-56 y la marca se retira (SolicitudTardiaAutorizada). Fin.
- FA-2 Solicitud pendiente al terminar el periodo (paso 4): si la renovación está Pendiente de evaluación, la beca no se concluye (RF-38); se concluirá si se rechaza (HU-57 FA-1). Continúa con la siguiente.
- FA-3 Beca suspendida (paso 4): el PRD no permite Suspendida → Concluida; la beca no se concluye y el sistema pide al Coordinador resolverla (reactivar o revocar). Continúa con la siguiente.
- FA-4 Desembolsos pendientes del periodo (paso 5): si quedan desembolsos Programados del periodo que terminó, el sistema alerta al Administrador financiero antes de cancelarlos, con un plazo de gracia configurable (5 días por defecto) para confirmarlos. Continúa en el paso 5 al vencer el plazo.
- FA-5 Proceso interrumpido: al reanudarse procesa solo las becas que siguen sin concluir, sin repetir liberaciones ni notificaciones. Fin.

**Postcondiciones:** ninguna beca que deba concluir sigue Activa o Renovada después del fin del periodo (salvo FA-2 y FA-3); su presupuesto no desembolsado y su cupo están liberados; Concluida es definitiva.

### Criterios de aceptación

- CA-58.1 Sin solicitud. Dada una beca Activa sin solicitud de renovación al cerrar la ventana, entonces queda marcada y el becario es avisado; y al terminar el periodo queda Concluida.
- CA-58.2 Duración cumplida. Dada una beca Renovada de 4 periodos que cubrió el cuarto, cuando termina el periodo, entonces queda Concluida.
- CA-58.3 Renovación rechazada. Dada una renovación Rechazada, cuando termina el periodo, entonces la beca queda Concluida y su cupo se libera.
- CA-58.4 Pendiente no interrumpe. Dada una solicitud Pendiente de evaluación, cuando termina el periodo, entonces la beca no cambia de estado.
- CA-58.5 Suspendida. Dada una beca Suspendida sin solicitud, cuando termina el periodo, entonces no pasa a Concluida y el Coordinador recibe la alerta.
- CA-58.6 Definitiva. Dada una beca Concluida, cuando cualquier usuario intenta reactivarla o renovarla, entonces se rechaza; para continuar debe postular de nuevo.

**Bitácora:** RenovacionNoSolicitada, SolicitudTardiaAutorizada, BecaConcluida (causa: sin solicitud, renovación rechazada o duración cumplida). Notificaciones: al Becario, al Coordinador y al Administrador financiero.

## HU-59: Solicitar una pausa de la beca

- **RF:** RF-27
- **Prioridad:** Debería tener
- **Actor principal:** Becario/a
- **Secundario:** Coordinador de programa (notificado)
- **Reglas:** RN-21, RN-13, RD-01, RN-03

Como Becario/a, quiero solicitar una pausa temporal de mi beca por licencia médica o retiro temporal autorizado por mi universidad, para no perder el beneficio mientras no puedo estudiar.

**Requisito OpenSpec:** El sistema MUST aceptar una solicitud de pausa solo de una beca Activa o Renovada, con motivo, fechas de inicio y fin cuya duración no exceda la duración máxima de pausa del programa y un justificante guardado en Firebase.

**Precondiciones:** el Becario inició sesión; la beca está Activa o Renovada; no tiene otra solicitud de pausa Pendiente.

### Flujo principal

1. El Becario entra a Mi beca y elige Solicitar pausa.
2. El sistema muestra la duración máxima de pausa del programa y solicita: motivo (licencia médica, retiro temporal autorizado por la universidad u otro), fecha de inicio, fecha de fin y justificante (constancia médica o autorización de la universidad).
3. El Becario completa la solicitud y la envía.
4. El sistema valida que el inicio no esté en el pasado, que el fin sea posterior al inicio, que la duración no exceda la máxima del programa y el formato del justificante.
5. El sistema guarda el justificante en Firebase, registra la solicitud Pendiente y registra PausaSolicitada.
6. El sistema notifica al Coordinador que hay una solicitud de pausa por evaluar (HU-60) y confirma al Becario. Fin.

### Flujos alternos

- FA-1 Duración mayor a la permitida (paso 4): el sistema no registra e informa la duración máxima. Retoma en el paso 3.
- FA-2 Sin justificante o archivo inválido (paso 4): el sistema no registra e indica qué debe adjuntar. Retoma en el paso 3.
- FA-3 Beca no activa (paso 1): una beca Suspendida, Otorgada, Concluida o Revocada no admite solicitud de pausa; el sistema informa el estado. Fin.
- FA-4 Retirar la solicitud: mientras esté Pendiente, el Becario puede retirarla; queda registrado. Fin.
- FA-5 Pausa con fecha de inicio próxima (paso 4): si la fecha de inicio es en menos de 3 días (configurable), el sistema advierte al Coordinador que la decisión es urgente. Continúa en el paso 5.

**Postcondiciones:** solicitud de pausa Pendiente con su justificante; la beca no cambia hasta la aprobación.

### Criterios de aceptación

- CA-59.1 Solicitud válida. Dado un máximo de 6 meses, cuando el becario solicita una pausa del 2027-03-01 al 2027-06-30 por licencia médica con su constancia, entonces queda Pendiente y el Coordinador es notificado.
- CA-59.2 Excede el máximo. Dado un máximo de 6 meses, cuando se solicita una pausa de 8 meses, entonces se rechaza e informa el máximo.
- CA-59.3 Justificante obligatorio. Dada una solicitud sin justificante, entonces no se registra.
- CA-59.4 Sin cambio de estado. Dada una solicitud Pendiente, entonces la beca sigue Activa y sus desembolsos Programados.
- CA-59.5 Justificante en Firebase. Dada una solicitud registrada, entonces su justificante está en el servicio de archivos de la Fundación asociado a la beca.

**Bitácora:** PausaSolicitada, SolicitudDePausaRetirada. Notificaciones: al Coordinador y confirmación al Becario.

## HU-60: Evaluar la solicitud de pausa

- **RF:** RF-27
- **Prioridad:** Debería tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Sistema (aplica la pausa en su fecha); Becario/a y Administrador financiero (notificados)
- **Reglas:** RN-21, RN-19, RN-02, RN-03

Como Coordinador de programa, quiero aprobar o rechazar una solicitud de pausa, para detener los desembolsos solo en casos justificados y sin que la beca se dé por concluida.

**Requisito OpenSpec:** El sistema MUST permitir al Coordinador aprobar o rechazar con motivo una solicitud de pausa Pendiente; al aprobarla MUST suspender la beca en la fecha de inicio con el tipo pausa solicitada y fecha de revisión igual a la fecha de fin (HU-45), sin concluirla ni revocarla.

**Precondiciones:** la solicitud está Pendiente; la beca sigue Activa o Renovada; el Coordinador es responsable del programa, inició sesión con verificación en dos pasos y no tiene conflicto declarado con el becario.

### Flujo principal

1. El Coordinador abre la bandeja Pausas por evaluar.
2. El sistema muestra motivo, fechas, duración frente al máximo, justificante y desembolsos programados que quedarían detenidos.
3. El Coordinador revisa el justificante y elige Aprobar pausa.
4. El sistema cambia la solicitud a Aprobada y registra PausaAprobada.
5. En la fecha de inicio (de inmediato si es hoy), el sistema ejecuta la suspensión (HU-45) con tipo pausa solicitada, motivo de la solicitud, acción esperada "presentar constancia de reincorporación y matrícula al terminar la pausa" y fecha de revisión igual a la fecha de fin.
6. El sistema notifica al Becario la aprobación y lo que debe presentar al regresar, y al Administrador financiero los desembolsos que se detendrán.
7. Al llegar la fecha de fin, la alerta de revisión (HU-46 FA-5) lleva al Coordinador a reactivar la beca verificando el estatus académico (HU-47). Fin.

### Flujos alternos

- FA-1 Rechazar (paso 3): el Coordinador elige Rechazar pausa y escribe el motivo; el sistema cambia la solicitud a Rechazada, registra PausaRechazada y notifica al Becario. La beca no cambia. Fin.
- FA-2 Rechazo sin motivo (FA-1): el sistema no lo registra. Retoma en FA-1.
- FA-3 La beca cambió antes del inicio (paso 5): si la beca fue suspendida por otra causa, revocada o concluida antes de la fecha de inicio, el sistema no aplica la pausa e informa al Coordinador. Fin.
- FA-4 Extender la pausa: el Becario puede pedir una extensión con una nueva solicitud; la suma de ambas no puede superar la duración máxima del programa. Fin.
- FA-5 No regresa al terminar la pausa (paso 7): si no hay matrícula vigente, la beca sigue Suspendida y el Coordinador decide entre ampliar la revisión o revocar (HU-48). Fin.

**Postcondiciones:** aprobada → beca Suspendida de tipo pausa solicitada desde la fecha de inicio, con desembolsos Detenidos y presupuesto comprometido intacto. Rechazada → sin cambios en la beca.

### Criterios de aceptación

- CA-60.1 Aprobación con inicio inmediato. Dada una solicitud Pendiente con inicio hoy y fin 2027-06-30, cuando el Coordinador la aprueba, entonces la beca queda Suspendida con tipo pausa solicitada, fecha de revisión 2027-06-30 y sus desembolsos Detenidos.
- CA-60.2 Aprobación con inicio futuro. Dada una solicitud con inicio 2027-03-01, cuando se aprueba el 2027-02-20, entonces la beca sigue Activa hasta el 2027-03-01 y ese día queda Suspendida.
- CA-60.3 No concluye la beca. Dada una pausa aprobada, entonces la beca no pasa a Concluida ni a Revocada y su presupuesto comprometido no cambia.
- CA-60.4 Rechazo. Dada una solicitud, cuando se rechaza con motivo, entonces la beca no cambia y el becario recibe el motivo.
- CA-60.5 Regreso. Dada una pausa que terminó, cuando el Coordinador reactiva con matrícula vigente, entonces la beca queda Activa y sus desembolsos del periodo vigente Programados.

**Bitácora:** PausaAprobada, PausaRechazada, BecaSuspendida (tipo pausa). Notificaciones: al Becario y al Administrador financiero.

## HU-61: Consultar la línea de tiempo de la beca

- **RF:** RF-28 ("el becario y el equipo de la Fundación deben poder ver una línea de tiempo completa de la beca")
- **Prioridad:** Debe tener
- **Actor principal:** Becario/a
- **Secundarios:** Coordinador de programa, Administrador financiero y Dirección (también la consultan)
- **Reglas:** RN-03; confidencialidad (RNF)

Como Becario/a, quiero ver en orden cronológico todo lo que le ha pasado a mi beca, para dar seguimiento a su ciclo de vida completo.

**Requisito OpenSpec:** El sistema MUST mostrar para cada beca una línea de tiempo cronológica con su otorgamiento, la carta y el compromiso, cada desembolso, cada reporte académico y su evaluación, cada renovación, suspensión, pausa y reactivación, y su conclusión o revocación, construida a partir de la bitácora; y MUST mostrar a cada rol solo los detalles que le corresponden.

**Precondiciones:** el usuario inició sesión; es el becario de la beca, o un rol de la Fundación con acceso a ese programa.

### Flujo principal

1. El Becario entra a Mi beca › Historial.
2. El sistema muestra la línea de tiempo, del más antiguo al más reciente: postulación otorgada, carta emitida y aceptada, compromiso y su aprobación, activación, desembolsos (programados, pagados, devueltos), reportes académicos y resultados de permanencia, llamados de atención, suspensiones y pausas con su resolución, renovaciones por periodo y conclusión o revocación con su motivo.
3. Cada evento muestra fecha y hora, qué ocurrió y, si aplica, el documento asociado (carta, compromiso, constancias).
4. El Becario filtra por tipo de evento o por periodo y abre el detalle de un evento. Fin.

### Flujos alternos

- FA-1 Consulta de la Fundación (paso 1): el Coordinador, el Administrador financiero o la Dirección abren la beca desde el historial de becas (HU-39); ven además quién tomó cada decisión y su justificación. Continúa en el paso 2.
- FA-2 Varias becas (paso 1): si la persona tuvo varias becas, el sistema la lista y deja elegir una. Continúa en el paso 2.
- FA-3 Beca recién otorgada (paso 2): si solo hay eventos de otorgamiento, el sistema los muestra e indica el próximo paso esperado (compromiso o datos de pago). Fin.
- FA-4 Acceso ajeno: un becario que pide la línea de tiempo de otra beca, o un Coordinador de otro programa, recibe acceso denegado. Fin.

**Postcondiciones:** ninguna; es una consulta.

### Criterios de aceptación

- CA-61.1 Orden cronológico. Dada una beca otorgada en 2026-1, con dos desembolsos, un reporte académico y una renovación a 2026-2, cuando el becario consulta, entonces ve esos eventos en orden de fecha.
- CA-61.2 Completa. Dada una beca con una suspensión y su reactivación, entonces ambas aparecen con su motivo y su fecha.
- CA-61.3 Detalle por rol. Dada una suspensión, cuando la consulta el becario ve el motivo y la acción esperada; cuando la consulta el Coordinador ve además quién la decidió y su justificación.
- CA-61.4 Solo lo propio. Dado un becario, cuando solicita la línea de tiempo de otra beca, entonces se le niega el acceso.

**Bitácora:** no aplica (consulta; la línea de tiempo se construye con los eventos de la bitácora). **Notificación:** ninguna.

## HU-62: Notificar automáticamente los hitos del proceso

- **RF:** RF-29
- **Prioridad:** Debería tener
- **Actor principal:** Sistema
- **Secundarios:** Postulante, Becario/a y personal de la Fundación (destinatarios)
- **Disparador:** cualquier evento del catálogo de notificaciones
- **Reglas:** RD-20, RN-03; procesamiento en segundo plano y tiempo real (RNF)

Como Sistema, quiero avisar automáticamente a postulantes, becarios y personal cada hito del proceso indicando qué ocurrió y qué se espera de ellos, para que nadie dependa de revisar la plataforma para enterarse.

**Requisito OpenSpec:** Por cada evento del catálogo, el sistema MUST enviar al destinatario un correo y una notificación en la plataforma que indiquen qué ocurrió y qué acción se espera; MUST procesar los envíos en segundo plano sin bloquear a otros usuarios, aun cuando sean miles; y una falla de envío MUST NOT revertir el evento que la originó.

**Precondiciones:** ocurrió un evento del catálogo; el destinatario tiene correo registrado.

### Flujo principal

1. Una HU de las áreas 1 a 5 registra un evento del catálogo (por ejemplo, OfertaDeBecaEmitida).
2. El sistema crea la notificación Pendiente con: destinatario, qué ocurrió, acción esperada con su fecha límite si existe y enlace a la pantalla correspondiente.
3. El sistema la encola para envío en segundo plano y la operación del usuario termina sin esperar el envío.
4. El sistema envía el correo con la plantilla del evento y la marca Enviada.
5. Si el destinatario está conectado, la notificación aparece al instante en su centro de notificaciones, sin recargar la página.
6. Cuando el destinatario la abre, queda Leída. Fin.

### Flujos alternos

- FA-1 Falla del correo (paso 4): la notificación queda Fallida, el sistema reintenta (3 veces, configurable), registra el error y sigue visible en la plataforma. El evento original no cambia (RD-20). Fin.
- FA-2 Envío masivo (paso 3): un evento de ciclo (por ejemplo, el cierre con miles de postulaciones) genera miles de notificaciones; se procesan por lotes en segundo plano y las operaciones de los demás usuarios no se ralentizan. Continúa en el paso 4.
- FA-3 Canal adicional del programa (paso 4): si el programa tiene otro canal activado (por ejemplo, SMS), también se envía por él. Continúa en el paso 5.
- FA-4 Sin correo válido (paso 2): la notificación queda solo en la plataforma y el sistema avisa al Coordinador del caso. Fin.
- FA-5 Evento duplicado (paso 2): si el mismo evento llega dos veces, se envía una sola notificación. Fin.

**Postcondiciones:** cada evento del catálogo tiene su notificación Enviada, Fallida (con reintentos) o Leída.

### Criterios de aceptación

- CA-62.1 Contenido. Dado un DocumentoRechazado, entonces el postulante recibe un correo que dice qué documento, el motivo, la acción esperada (reemplazarlo) y la fecha límite.
- CA-62.2 Segundo plano. Dado un cierre de ciclo que genera 5.000 notificaciones, entonces el cierre termina sin esperar los envíos y las pantallas de otros usuarios responden con normalidad.
- CA-62.3 Falla sin reversión. Dado un correo que rebota, entonces el documento sigue Rechazado y la notificación queda Fallida con su reintento.
- CA-62.4 Tiempo real. Dado un becario conectado, cuando se registra DesembolsoPagado, entonces la notificación aparece en su pantalla sin recargar.
- CA-62.5 Sin duplicados. Dado un evento procesado dos veces, entonces el destinatario recibe una sola notificación.

**Bitácora:** NotificacionEnviada, NotificacionFallida (registro técnico; la decisión de negocio ya está en la bitácora por la HU de origen). **Notificación:** es la propia HU.

Nota de diseño (para design.md): cola de mensajes o tareas en segundo plano para los envíos y WebSocket para el centro de notificaciones (notas de clase). El catálogo es el contrato entre los servicios que publican eventos y el servicio de comunicaciones (patrón Observer).

## HU-63: Enviar recordatorios antes de un vencimiento

- **RF:** RF-30
- **Prioridad:** Debería tener
- **Actor principal:** Sistema (proceso programado diario)
- **Secundarios:** Postulante y Becario/a (destinatarios); Coordinador de programa (configura los días)
- **Reglas:** RN-14, RD-21, RD-20

Como Sistema, quiero recordar a postulantes y becarios sus plazos próximos con la antelación que configuró el programa, para que cumplan antes de que venzan y no solo después.

**Requisito OpenSpec:** El sistema MUST enviar un recordatorio por cada plazo pendiente en cada día de antelación configurado por el programa (por defecto 7 y 2 días antes), MUST NOT enviarlo si la tarea ya se cumplió, y MUST incluir qué vence, cuándo y cómo cumplirlo.

### Plazos cubiertos

| Plazo | Destinatario | Se omite si |
| --- | --- | --- |
| Cierre del ciclo con postulación en preparación | Postulante | Ya la envió |
| Fecha límite de subsanación con documento rechazado | Postulante | Ya lo reemplazó |
| Fecha límite de respuesta a la oferta | Postulante | Ya respondió |
| Fecha límite del compromiso | Becario | Ya lo cargó |
| Fecha límite del reporte académico | Becario | Ya hay reporte (del becario o de la universidad) |
| Cierre de la ventana de renovación | Becario | Ya solicitó, o su duración está cumplida |

**Precondiciones:** el programa tiene configurados los días de antelación (HU-27) o usa los valores por defecto.

### Flujo principal

1. Cada día, el proceso programado busca los plazos que vencen exactamente dentro de alguno de los días de antelación configurados.
2. Por cada plazo, el sistema verifica que la tarea siga pendiente.
3. El sistema genera el recordatorio con qué vence, la fecha y hora límite, el tiempo restante y el enlace para cumplirlo.
4. El sistema lo entrega por los canales de HU-62 y registra RecordatorioEnviado. Fin.

### Flujos alternos

- FA-1 Tarea ya cumplida (paso 2): no se envía nada (RD-21). Continúa con el siguiente.
- FA-2 Configuración por programa: el Coordinador cambia los días de antelación de su programa (por ejemplo, 10, 5 y 1); aplica a partir del día siguiente. Fin.
- FA-3 Plazo corto (paso 1): si el plazo se creó con menos días que la antelación más larga, solo se envían los recordatorios que todavía caen en el futuro. Continúa en el paso 2.
- FA-4 Proceso interrumpido: al reanudarse no repite recordatorios ya enviados ese día. Fin.

**Postcondiciones:** cada persona con una tarea pendiente recibió sus recordatorios configurados; nadie recibió recordatorios de tareas cumplidas.

### Criterios de aceptación

- CA-63.1 Antelación configurada. Dados recordatorios a 7 y 2 días y una oferta que vence el 2026-12-10, cuando el postulante no ha respondido, entonces recibe recordatorios el 2026-12-03 y el 2026-12-08.
- CA-63.2 Tarea cumplida. Dada una oferta respondida el 2026-12-05, entonces no se envía el recordatorio del 2026-12-08.
- CA-63.3 Configurable. Dado un programa configurado con 10, 5 y 1 días, entonces sus recordatorios se envían con esa antelación.
- CA-63.4 Contenido. Dado un recordatorio de reporte académico, entonces indica qué vence, la fecha límite y el enlace para entregarlo.
- CA-63.5 Reporte de la universidad. Dado un becario cuyo reporte ya envió la universidad, entonces no recibe el recordatorio del reporte.

**Bitácora:** RecordatorioEnviado. **Notificación:** es la propia HU.

Nota: las alertas después de vencer (reporte no entregado, oferta expirada, revisión de suspensión) están en sus propias HU (HU-53, HU-36, HU-46).

## HU-64: Notificar al comité sus asignaciones y plazos

- **RF:** RF-31
- **Prioridad:** Podría tener
- **Actor principal:** Sistema
- **Secundario:** Miembro del comité evaluador (destinatario)
- **Disparadores:** una asignación de evaluador (HU-16) y la cercanía de la fecha límite de revisión
- **Reglas:** RD-21, RD-20

Como Sistema, quiero avisar a cada miembro del comité cuando recibe postulaciones asignadas y recordarle antes del cierre de la revisión si le quedan pendientes, para que las evaluaciones lleguen a tiempo y el ciclo no se atrase.

**Requisito OpenSpec:** El sistema MUST notificar al evaluador cada nueva asignación con la cantidad de postulaciones y la fecha límite de revisión, y MUST recordarle con la antelación configurada (por defecto 72 y 24 horas) solo si tiene evaluaciones Asignadas o En borrador.

**Precondiciones:** existen asignaciones de evaluadores en un ciclo con fecha límite de revisión (HU-16).

### Flujo principal

1. Al registrarse una o varias asignaciones (HU-16), el sistema agrupa por evaluador y le envía un resumen: programa, ciclo, cantidad de postulaciones asignadas, fecha límite de revisión y enlace a su bandeja (sin datos socioeconómicos en el correo).
2. A 72 horas del cierre, el proceso programado identifica a los evaluadores con evaluaciones Asignadas o En borrador y les envía un recordatorio con la cantidad pendiente.
3. A 24 horas del cierre, repite la verificación y envía un recordatorio de urgencia a quienes siguen con pendientes, con copia informativa al Coordinador.
4. El sistema registra RecordatorioAlComiteEnviado. Fin.

### Flujos alternos

- FA-1 Evaluaciones completas (pasos 2 y 3): si el evaluador ya envió todas, no se le envía nada. Continúa con el siguiente.
- FA-2 Reasignación (paso 1): el evaluador sustituto de una reasignación (HU-16 FA-3) recibe su propio aviso con la fecha límite. Fin.
- FA-3 Evaluación adicional por discrepancia: el aviso usa la fecha límite propia de esa evaluación (HU-22). Fin.
- FA-4 Antelación configurada: el Coordinador puede cambiar las horas de antelación de su programa. Fin.

**Postcondiciones:** cada evaluador conoce sus asignaciones y recibió los recordatorios que le correspondían.

### Criterios de aceptación

- CA-64.1 Aviso de asignación. Dadas 8 postulaciones asignadas a un evaluador, entonces recibe un solo correo con la cantidad 8 y la fecha límite.
- CA-64.2 Recordatorio con pendientes. Dado un evaluador con 3 evaluaciones En borrador a 72 horas del cierre, entonces recibe el recordatorio con la cantidad 3.
- CA-64.3 Sin pendientes. Dado un evaluador con todas sus evaluaciones Enviadas, entonces no recibe recordatorios.
- CA-64.4 Urgencia. Dado un evaluador con pendientes a 24 horas del cierre, entonces recibe el recordatorio de urgencia y el Coordinador una copia.

**Bitácora:** RecordatorioAlComiteEnviado. **Notificación:** es la propia HU.

## HU-65: Hacer una consulta a la Fundación

- **RF:** RF-32
- **Prioridad:** Debería tener
- **Actor principal:** Postulante o Becario/a
- **Secundario:** Coordinador de programa (destinatario)
- **Reglas:** RN-03; actualizaciones en tiempo real (RNF)

Como Postulante o Becario/a, quiero hacer una consulta sobre mi postulación o mi beca y ver la respuesta casi al instante, para resolver mis dudas sin depender del correo.

**Requisito OpenSpec:** El sistema MUST asociar cada consulta a una postulación o beca específica de quien la crea, MUST registrarla en estado Abierta, MUST mostrar los mensajes nuevos a ambas partes sin recargar la página, y MUST NOT permitir escribir en una consulta Cerrada.

**Precondiciones:** el usuario inició sesión y tiene al menos una postulación o beca.

### Flujo principal

1. El usuario abre su postulación o su beca y elige Nueva consulta.
2. El sistema solicita asunto y mensaje (y permite adjuntar un archivo, que se guarda en Firebase).
3. El usuario escribe y envía.
4. El sistema crea la consulta en estado Abierta, ligada a esa postulación o beca y a su programa, y registra ConsultaAbierta.
5. El mensaje aparece de inmediato en la conversación del usuario y en la bandeja de consultas del Coordinador del programa, sin recargar la página.
6. Cuando el Coordinador responde (HU-66), la respuesta aparece al instante en la pantalla del usuario y le llega una notificación. Fin.

### Flujos alternos

- FA-1 Responder de nuevo: en una consulta Respondida, el usuario puede escribir otro mensaje; la consulta vuelve a Abierta. Continúa en el paso 5.
- FA-2 Cerrar la consulta: el usuario la marca como resuelta; queda Cerrada. Fin.
- FA-3 Consulta cerrada: no se muestra la caja de texto; el sistema ofrece Nueva consulta sobre la misma postulación o beca. Fin.
- FA-4 Sin conexión (paso 3): el mensaje queda como "enviando" y se envía al recuperarse la conexión, sin perder lo escrito. Continúa en el paso 4.
- FA-5 Mensaje vacío (paso 3): el sistema no lo envía. Retoma en el paso 3.

**Postcondiciones:** consulta Abierta ligada a la postulación o beca, con su historial de mensajes.

### Criterios de aceptación

- CA-65.1 Asociación. Dada una consulta creada desde la beca 2026-1 del programa A, entonces queda ligada a esa beca y aparece en la bandeja del Coordinador del programa A.
- CA-65.2 Tiempo real. Dadas dos pantallas abiertas (becario y Coordinador), cuando el becario envía un mensaje, entonces el Coordinador lo ve sin recargar.
- CA-65.3 Reabrir. Dada una consulta Respondida, cuando el becario escribe otro mensaje, entonces vuelve a Abierta.
- CA-65.4 Cerrada. Dada una consulta Cerrada, cuando el usuario intenta escribir, entonces no se permite.
- CA-65.5 Solo lo propio. Dado un usuario, cuando intenta abrir una consulta sobre una postulación ajena, entonces se le niega el acceso.

**Bitácora:** ConsultaAbierta, ConsultaCerrada. **Notificación:** al Coordinador (nueva consulta) y al usuario (respuesta).

## HU-66: Responder y dar seguimiento a las consultas

- **RF:** RF-32
- **Prioridad:** Debería tener
- **Actor principal:** Coordinador de programa
- **Secundarios:** Postulante o Becario/a (destinatario); Dirección (consulta indicadores)
- **Reglas:** RN-12, RN-03; actualizaciones en tiempo real (RNF)

Como Coordinador de programa, quiero ver las consultas de mis programas por estado, responderlas y cerrarlas, para que ninguna duda de un postulante o becario quede sin atender.

**Requisito OpenSpec:** El sistema MUST mostrar al Coordinador las consultas de sus programas filtrables por estado, MUST cambiar una consulta a Respondida al registrar su respuesta y a Cerrada cuando se marca resuelta, y MUST mostrar la respuesta al usuario sin que recargue la página.

**Precondiciones:** el Coordinador inició sesión con verificación en dos pasos y es responsable del programa de la consulta.

### Flujo principal

1. El Coordinador abre la bandeja Consultas.
2. El sistema lista las consultas de sus programas con su estado (Abierta, Respondida, Cerrada), postulación o beca asociada, último mensaje y tiempo sin respuesta; las Abiertas primero. Una consulta nueva aparece sin recargar.
3. El Coordinador abre una consulta y ve su conversación y un acceso al expediente asociado.
4. El Coordinador escribe la respuesta y la envía.
5. El sistema la agrega a la conversación, cambia la consulta a Respondida, registra ConsultaRespondida y la muestra al usuario al instante, con notificación.
6. Si la duda quedó resuelta, el Coordinador marca Cerrar consulta; queda Cerrada y se registra ConsultaCerrada. Fin.

### Flujos alternos

- FA-1 Consulta sin respuesta por mucho tiempo (paso 2): si una consulta lleva más de 2 días hábiles Abierta (configurable), el sistema la resalta y avisa al Coordinador. Fin.
- FA-2 Consulta de otro programa: el sistema no muestra consultas de programas de los que no es responsable. Fin.
- FA-3 Reasignar a otro rol (paso 3): si la consulta es sobre pagos, el Coordinador puede pedir la respuesta al Administrador financiero; la consulta sigue asociada al mismo expediente. Continúa en el paso 4.
- FA-4 Respuesta vacía (paso 4): no se envía. Retoma en el paso 4.

**Postcondiciones:** consulta Respondida o Cerrada, con su historial completo.

### Criterios de aceptación

- CA-66.1 Responder. Dada una consulta Abierta, cuando el Coordinador responde, entonces queda Respondida y el usuario ve la respuesta sin recargar.
- CA-66.2 Cerrar. Dada una consulta Respondida, cuando el Coordinador la cierra, entonces queda Cerrada.
- CA-66.3 Filtro por estado. Dadas 3 consultas Abiertas y 5 Cerradas, cuando el Coordinador filtra Abiertas, entonces ve 3.
- CA-66.4 Alcance. Dado un Coordinador del programa A, entonces no ve consultas del programa B.
- CA-66.5 Sin respuesta. Dada una consulta Abierta hace 3 días hábiles, entonces aparece resaltada y el Coordinador recibe aviso.

**Bitácora:** ConsultaRespondida, ConsultaCerrada. **Notificación:** al usuario (respuesta).

## HU-67: Dar o retirar el consentimiento de presentación al donante

- **RF:** RF-33 ("salvo que el becario haya aceptado explícitamente ser presentado de forma individual a su donante")
- **Prioridad:** Debe tener (parte de RF-33)
- **Actor principal:** Becario/a
- **Reglas:** RN-22, RN-03; protección de datos personales (RNF)

Como Becario/a, quiero decidir si acepto ser presentado de forma individual al donante que financia mi beca y poder retirar esa decisión, para controlar qué se comparte de mí.

**Requisito OpenSpec:** El sistema MUST considerar a todo becario sin consentimiento hasta que lo otorgue de forma explícita, MUST registrar cada otorgamiento y retiro con fecha y hora y los datos que autoriza, y MUST aplicar un retiro a todo reporte generado después.

**Precondiciones:** el Becario inició sesión y tiene una beca vigente.

### Flujo principal

1. El Becario entra a Mi beca › Privacidad y ve qué donante(s) financian su programa.
2. El sistema explica qué se compartiría si acepta: nombre, universidad, carrera, promedio y un testimonio opcional; y que nunca se comparten ingreso familiar, composición familiar ni identificación.
3. El Becario marca Acepto ser presentado de forma individual (y opcionalmente escribe su testimonio) y confirma.
4. El sistema registra el consentimiento Otorgado con fecha, hora, beca y datos autorizados, y registra ConsentimientoOtorgado. Fin.

### Flujos alternos

- FA-1 Retirar el consentimiento: el Becario elige Retirar consentimiento; el sistema lo cambia a Retirado, registra ConsentimientoRetirado y desde ese momento ningún reporte nuevo incluye sus datos individuales. Los reportes ya enviados no se modifican. Fin.
- FA-2 Sin decisión: si el Becario nunca entra, no hay consentimiento y solo aparece en datos agregados. Fin.
- FA-3 Beca concluida o revocada: el consentimiento deja de aplicarse a reportes de periodos posteriores. Fin.

**Postcondiciones:** consentimiento Otorgado o Retirado, con su historial completo.

### Criterios de aceptación

- CA-67.1 Por defecto, sin consentimiento. Dado un becario que nunca decidió, cuando se genera un reporte de impacto, entonces no aparece de forma individual.
- CA-67.2 Otorgar. Dado un becario que acepta, entonces queda el consentimiento Otorgado con fecha, hora y datos autorizados.
- CA-67.3 Retirar. Dado un consentimiento retirado el 2027-03-01, cuando se genera un reporte el 2027-03-05, entonces el becario no aparece de forma individual.
- CA-67.4 Datos nunca compartidos. Dado un consentimiento otorgado, entonces el reporte individual no incluye ingreso familiar, composición familiar ni identificación.

**Bitácora:** ConsentimientoOtorgado, ConsentimientoRetirado. **Notificación:** confirmación al Becario.

## HU-68: Generar y compartir el reporte de impacto para un donante

- **RF:** RF-33
- **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Secundario:** Donante o patrocinador (receptor; no entra a la plataforma)
- **Reglas:** RN-22, RN-23, RN-12, RN-03

Como Dirección de la Fundación, quiero generar en minutos el reporte de impacto de los aportes de un donante y enviárselo, para mostrarle cómo se usan sus fondos sin exponer datos sensibles de los becarios.

**Requisito OpenSpec:** El sistema MUST generar por donante (o por programa) y periodo un reporte con número de becarios, perfil general, ejecución presupuestaria y resultados académicos solo agregados; MUST incluir datos individuales únicamente de becarios con consentimiento Otorgado (HU-67); y MUST permitir exportarlo en PDF y enviarlo al contacto registrado del donante.

**Precondiciones:** la Dirección inició sesión con verificación en dos pasos; el donante tiene aportes registrados (HU-29).

### Flujo principal

1. La Dirección entra a Reportes › Impacto para donante y elige el donante, uno o todos los programas que financia y el periodo académico.
2. El sistema calcula, por programa: número de becarios; perfil general (distribución por universidad y carrera); aporte del donante frente a lo comprometido y desembolsado; promedio académico agregado; tasas de renovación, conclusión y revocación.
3. El sistema excluye todos los datos personales y socioeconómicos individuales (ingreso y composición familiar, identificación).
4. El sistema agrega una sección de perfiles individuales solo con los becarios que tienen consentimiento Otorgado, con los datos que autorizaron.
5. El sistema muestra la vista previa con la fecha de corte.
6. La Dirección elige Exportar y enviar.
7. El sistema genera el PDF, lo guarda en Firebase, lo envía al correo del contacto registrado del donante y registra ReporteDeImpactoEnviado (usuario, donante, periodo, archivo). Fin.

### Flujos alternos

- FA-1 Grupo pequeño (paso 2): si una carrera o universidad tiene menos de 5 becarios (configurable), el sistema la agrupa en "Otras" para que no se pueda identificar a nadie por descarte. Continúa en el paso 3.
- FA-2 Ningún consentimiento (paso 4): el reporte sale solo con la sección agregada e indica que no hay perfiles individuales. Continúa en el paso 5.
- FA-3 Sin datos (paso 2): el donante no tiene aportes ni becarios en el periodo; el sistema lo informa y conserva los filtros. Retoma en el paso 1.
- FA-4 Donante sin correo válido (paso 7): el sistema genera el PDF y permite descargarlo, pero no lo envía, e indica actualizar el contacto (HU-29). Fin.
- FA-5 Reporte periódico: la Dirección programa el envío automático por donante al cierre de cada periodo; el sistema lo genera en segundo plano con las mismas reglas. Fin.

**Postcondiciones:** reporte de impacto generado, guardado y enviado o descargado, sin datos sensibles individuales.

### Criterios de aceptación

- CA-68.1 Agregado. Dado un donante que financia 2 programas con 30 becarios en 2026-2, entonces el reporte muestra 30 becarios, su distribución por universidad y carrera, el promedio agregado y la ejecución de su aporte.
- CA-68.2 Sin datos sensibles. Dado cualquier reporte de impacto, entonces no contiene ingreso familiar, composición familiar ni identificación de ningún becario.
- CA-68.3 Consentimiento. Dados 30 becarios de los que 4 otorgaron consentimiento, entonces la sección individual tiene exactamente esos 4.
- CA-68.4 Grupo pequeño. Dada una carrera con 2 becarios, entonces aparece agrupada en "Otras".
- CA-68.5 Envío. Dado un donante con correo registrado, cuando se exporta y envía, entonces recibe el PDF y la bitácora registra el envío.
- CA-68.6 Rapidez. Dado un donante con 3 programas, entonces el reporte se genera sin trabajo manual y en menos de 2 minutos (objetivo del PRD: "en minutos, no en días").

**Bitácora:** ReporteDeImpactoGenerado, ReporteDeImpactoEnviado. **Notificación:** correo al donante con el PDF.

## HU-69: Consultar el reporte consolidado institucional

- **RF:** RF-34
- **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Reglas:** RN-23, RN-12

Como Dirección de la Fundación, quiero ver una vista general de todos los programas con postulantes, becarios activos y presupuesto gestionado y desembolsado, por periodo, universidad y carrera, para evaluar la gestión global de la Fundación.

**Requisito OpenSpec:** El sistema MUST mostrar el total de postulantes, becarios activos, presupuesto gestionado y presupuesto desembolsado de todos los programas, filtrable y agrupable por periodo académico, universidad, carrera y programa; y MUST resolver esta consulta sin afectar el rendimiento de postulaciones, evaluaciones ni desembolsos, aun cuando crezca el volumen de datos.

**Precondiciones:** la Dirección inició sesión con verificación en dos pasos.

### Flujo principal

1. La Dirección entra a Reportes › Consolidado institucional.
2. El sistema muestra los totales del periodo actual: postulaciones por estado, becarios con beca Activa o Renovada, presupuesto gestionado (suma de aportes) y desembolsado, con la fecha y hora de actualización de los datos.
3. La Dirección filtra o agrupa por periodo académico, universidad, carrera y programa.
4. El sistema recalcula la vista con esos criterios y permite exportarla en CSV o PDF. Fin.

### Flujos alternos

- FA-1 Consulta grande (paso 3): si abarca varios periodos y todos los programas, el sistema la resuelve igual sobre los datos de consulta; si una exportación tarda, se genera en segundo plano y se notifica al terminar. Fin.
- FA-2 Sin datos para los filtros (paso 4): el sistema muestra los totales en cero y conserva los filtros. Fin.
- FA-3 Otro rol: un Coordinador o un Administrador financiero no acceden a esta vista institucional (ven los reportes de sus programas). Fin.

**Postcondiciones:** ninguna; es una consulta.

### Criterios de aceptación

- CA-69.1 Totales. Dados 12 programas en 2026-2, entonces la vista muestra el total de postulaciones por estado, becarios activos, presupuesto gestionado y desembolsado de los 12.
- CA-69.2 Por carrera. Dado el filtro carrera = Ingeniería Informática, entonces los totales corresponden solo a esa carrera en todas las universidades.
- CA-69.3 Sin afectar operaciones. Dada una consulta de todos los periodos mientras se envían postulaciones, entonces el tiempo de respuesta del envío de postulaciones no se degrada.
- CA-69.4 Fecha de actualización. Dada la vista, entonces indica la fecha y hora de los datos que muestra.
- CA-69.5 Acceso. Dado un Coordinador, cuando intenta abrir esta vista, entonces se le niega el acceso.

**Bitácora:** no aplica (consulta); las exportaciones registran ReporteInstitucionalExportado. **Notificación:** solo si una exportación se genera en segundo plano.

Nota de diseño (para design.md): modelo de consulta separado que se actualiza por eventos (CQRS, notas de clase), para no competir con la base transaccional.

## HU-70: Registrar la bitácora de auditoría

- **RF:** RF-35 (y RNF de trazabilidad: "sin posibilidad de edición retroactiva silenciosa") · Prioridad: Debe tener
- **Actor principal:** Sistema
- **Secundarios:** todos los usuarios cuyas acciones se registran
- **Disparador:** cualquier decisión o cambio de estado de las áreas 1 a 7
- **Reglas:** RN-03, RD-22

Como Sistema, quiero registrar de forma permanente quién tomó cada decisión sobre un postulante o becario, cuándo y por qué, para que la Fundación tenga trazabilidad completa y nadie pueda alterar el historial sin que se note.

**Requisito OpenSpec:** Por cada evento de decisión o cambio de estado definido en las HU, el sistema MUST agregar un registro con fecha y hora del servidor, actor, rol, acción, entidad afectada, estado anterior y nuevo, y justificación cuando la HU la exige; MUST NOT permitir editar ni borrar registros a ningún rol; y MUST NOT confirmar una decisión cuyo registro no pudo guardarse.

Qué se registra: todos los eventos de bitácora que declara cada HU (los nombres en código de las líneas Bitácora), en especial: aprobaciones y rechazos, otorgamientos, suspensiones, revocaciones, renovaciones, conclusiones, anulaciones, desempates, desembolsos y sus incidencias, cambios de datos de pago, declaraciones de conflicto de interés, verificaciones con código de un solo uso (exitosas y fallidas) y cambios de roles.

**Precondiciones:** ninguna; es transversal.

### Flujo principal

1. Una HU ejecuta una decisión o un cambio de estado.
2. En la misma operación, el sistema arma el registro: identificador, fecha y hora del servidor, actor (usuario autenticado, o Sistema con el nombre del proceso programado), rol, acción (nombre del evento), entidad afectada (tipo e identificador), estado anterior y nuevo, justificación y datos relevantes (sin datos sensibles completos, por ejemplo solo los últimos 4 dígitos de una cuenta).
3. El sistema agrega el registro con el resumen criptográfico del registro anterior, de modo que cualquier alteración posterior rompe la cadena.
4. El sistema confirma la decisión y el registro juntos. Fin.

### Flujos alternos

- FA-1 No se pudo guardar el registro (paso 3): la decisión no se confirma y el usuario recibe un error para reintentar. Fin.
- FA-2 Intento de editar o borrar: cualquier intento, por pantalla o por API y de cualquier rol (incluida la Dirección), se rechaza y se registra como IntentoDeAlteracionDeBitacora. Fin.
- FA-3 Verificación de integridad: un proceso diario recorre la cadena; si un resumen no coincide, alerta a la Dirección con el registro afectado. Fin.

**Postcondiciones:** cada decisión confirmada tiene exactamente un registro permanente en la bitácora.

### Criterios de aceptación

- CA-70.1 Registro completo. Dada la revocación de una beca, entonces existe un registro con fecha y hora, Coordinador, rol, acción BecaRevocada, beca afectada, estados Activa → Revocada y la causa.
- CA-70.2 Acciones del sistema. Dada una oferta que expira, entonces el registro tiene como actor Sistema y el nombre del proceso.
- CA-70.3 Inmutable. Dado un registro, cuando un usuario con rol de Dirección intenta editarlo o borrarlo, entonces se rechaza y queda un IntentoDeAlteracionDeBitacora.
- CA-70.4 Todo o nada. Dada una falla al guardar el registro de una suspensión, entonces la beca no queda Suspendida.
- CA-70.5 Alteración detectada. Dado un registro modificado directamente en la base de datos, cuando corre la verificación de integridad, entonces la Dirección recibe la alerta.

**Bitácora:** es la propia HU (IntentoDeAlteracionDeBitacora, IntegridadDeBitacoraComprometida). **Notificación:** a la Dirección solo ante alteraciones.

Nota de diseño (para design.md): el registro se implementa como aspecto transversal (AOP, semana 11 del curso) sobre los casos de uso que deciden, en la misma transacción que el cambio. Es el "log o bitácora" que las notas de clase piden como requerimiento técnico.

## HU-71: Consultar la bitácora de auditoría

- **RF:** RF-35
- **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación
- **Secundarios:** Coordinador de programa (solo sus programas)
- **Reglas:** RN-03, RN-12; confidencialidad (RNF)

Como Dirección de la Fundación, quiero consultar quién tomó cada decisión sobre una postulación, una beca o un periodo, cuándo y por qué, para responder ante revisiones y garantizar la transparencia.

**Requisito OpenSpec:** El sistema MUST permitir buscar en la bitácora por postulación, beca, persona, actor, tipo de acción y rango de fechas, mostrando cada registro completo en orden cronológico, en modo de solo lectura y respetando el alcance del rol.

**Precondiciones:** el usuario inició sesión con verificación en dos pasos y tiene rol de Dirección, o es Coordinador responsable del programa consultado.

### Flujo principal

1. La Dirección entra a Bitácora de auditoría.
2. El sistema ofrece filtros: postulación o beca, persona (identificación), actor, tipo de acción, programa y rango de fechas.
3. La Dirección aplica los filtros.
4. El sistema muestra los registros en orden cronológico: fecha y hora, actor y rol, acción, entidad, estado anterior y nuevo y justificación; sin opciones de edición.
5. La Dirección abre un registro para ver su detalle o exporta el resultado en CSV o PDF (BitacoraExportada). Fin.

### Flujos alternos

- FA-1 Sin resultados (paso 4): el sistema lo informa y conserva los filtros. Fin.
- FA-2 Coordinador (paso 2): solo ve los registros de sus programas. Fin.
- FA-3 Otro rol: Administrador financiero, Miembro del comité, Postulante y Becario no acceden a la bitácora (el becario ve su propia línea de tiempo, HU-61). Fin.

**Postcondiciones:** ninguna sobre los registros; las exportaciones quedan registradas.

### Criterios de aceptación

- CA-71.1 Por beca. Dada una beca con otorgamiento, dos desembolsos y una suspensión, cuando la Dirección filtra por esa beca, entonces ve esos registros en orden con actor, fecha y justificación.
- CA-71.2 Por actor. Dado el filtro actor = un Coordinador, entonces se ven solo sus decisiones.
- CA-71.3 Solo lectura. Dada la vista de la bitácora, entonces no existe ninguna acción de edición o borrado.
- CA-71.4 Alcance. Dado un Coordinador del programa A, entonces no ve registros del programa B.
- CA-71.5 Acceso. Dado un Administrador financiero, cuando intenta abrir la bitácora, entonces se le niega el acceso.

**Bitácora:** BitacoraExportada. **Notificación:** ninguna.

## HU-72: Exportar información para auditorías externas

- **RF:** RF-36
- **Prioridad:** Podría tener
- **Actor principal:** Administrador financiero
- **Secundario:** Dirección (también puede exportar)
- **Reglas:** RN-03, RN-12, RN-13; procesamiento en segundo plano (RNF)

Como Administrador financiero, quiero exportar en un solo paquete la información de uso de fondos de un programa y periodo, para atender a entes reguladores o auditorías externas como organización sin fines de lucro.

**Requisito OpenSpec:** El sistema MUST generar, para el programa y el periodo elegidos, un archivo comprimido con el resumen financiero (presupuesto total, comprometido, desembolsado y disponible), la lista de desembolsos, los aportes de donantes y los documentos de soporte (comprobantes, cartas de otorgamiento, convenios y decisiones del comité), generado en segundo plano y registrado en la bitácora.

**Precondiciones:** el usuario inició sesión con verificación en dos pasos y tiene rol de Administrador financiero o Dirección.

### Flujo principal

1. El Administrador entra a Auditoría › Exportar para auditoría externa y elige programa (uno o todos) y periodo académico o rango de fechas.
2. El sistema muestra qué incluirá y la cantidad estimada de documentos.
3. El Administrador confirma.
4. El sistema genera en segundo plano el archivo comprimido con: resumen financiero (CSV y PDF); lista de desembolsos con fecha, monto, destinatario (enmascarado) y referencia; aportes por donante; y desde Firebase, los comprobantes de desembolso, cartas de otorgamiento, convenios con universidades y actas de ranking y casos límite del comité.
5. El sistema guarda el archivo en Firebase, notifica al Administrador que está listo con un enlace de descarga temporal y registra ExportacionParaAuditoriaGenerada. Fin.

### Flujos alternos

- FA-1 Sin datos (paso 2): no hay desembolsos ni aportes en el periodo; el sistema no genera el archivo e informa "No existen registros para los filtros seleccionados". Fin.
- FA-2 Documento no disponible (paso 4): si un archivo no se puede recuperar de Firebase, el paquete se genera igual con una lista de documentos faltantes y el Administrador recibe el aviso. Continúa en el paso 5.
- FA-3 Datos personales (paso 4): el paquete no incluye datos socioeconómicos de postulantes; las cuentas bancarias aparecen solo con sus últimos 4 dígitos. Continúa en el paso 5.
- FA-4 Enlace vencido: el enlace de descarga expira en 7 días (configurable); el Administrador puede regenerar la exportación. Fin.

**Postcondiciones:** paquete de auditoría generado, guardado y registrado.

### Criterios de aceptación

- CA-72.1 Contenido. Dado un programa con 20 desembolsos en 2026-2, cuando se exporta, entonces el archivo contiene el resumen financiero, la lista de 20 desembolsos y sus comprobantes, las cartas de otorgamiento, los convenios y las actas del comité.
- CA-72.2 Segundo plano. Dada una exportación de todos los programas, entonces se genera sin bloquear la plataforma y el Administrador recibe el aviso al terminar.
- CA-72.3 Sin datos. Dado un periodo sin movimientos, entonces no se genera archivo y se informa el motivo.
- CA-72.4 Datos protegidos. Dado el paquete generado, entonces no contiene ingresos familiares ni números de cuenta completos.
- CA-72.5 Trazabilidad. Dada una exportación, entonces la bitácora registra quién la generó, cuándo y con qué filtros.

**Bitácora:** ExportacionParaAuditoriaGenerada. **Notificación:** al Administrador, archivo listo.

## HU-73: Crear mi cuenta e iniciar sesión

- **RF:** RF-01 (precondición del perfil) y RF-37
- **Prioridad:** Debe tener
- **Actor principal:** Postulante (y Becario/a para iniciar sesión)
- **Reglas:** RD-23, RN-03; protección de datos personales y accesibilidad (RNF)

Como Postulante, quiero crear mi cuenta con mi correo y una contraseña e iniciar sesión, para registrar mi perfil y postular a las becas de la Fundación.

**Requisito OpenSpec:** El sistema MUST crear cuentas de postulante solo con un correo no registrado que se verifique por un enlace enviado a ese correo y una contraseña que cumpla la política de seguridad; MUST permitir iniciar sesión solo a cuentas verificadas y activas, y MUST bloquear temporalmente la cuenta tras intentos fallidos repetidos.

**Precondiciones:** ninguna.

### Flujo principal

1. El Postulante elige Crear cuenta.
2. El sistema solicita nombre, correo y contraseña (mínimo 10 caracteres, con letras y números) y la aceptación del tratamiento de datos personales.
3. El Postulante completa y envía.
4. El sistema valida que el correo no esté registrado y que la contraseña cumpla la política.
5. El sistema crea la cuenta pendiente de verificación con el rol Postulante, envía el enlace de verificación al correo y registra CuentaCreada.
6. El Postulante abre el enlace; el sistema activa la cuenta y registra CorreoVerificado.
7. El Postulante inicia sesión con correo y contraseña; el sistema lo lleva a registrar su perfil (HU-01). Fin.

### Flujos alternos

- FA-1 Correo ya registrado (paso 4): el sistema informa que ya existe una cuenta con ese correo y ofrece recuperar la contraseña, sin revelar datos de la cuenta. Fin.
- FA-2 Contraseña débil (paso 4): el sistema indica la política. Retoma en el paso 3.
- FA-3 Enlace vencido (paso 6): el enlace vence a las 24 horas; el sistema ofrece reenviarlo. Fin.
- FA-4 Intentos fallidos (paso 7): tras 5 intentos fallidos (configurable) la cuenta queda Bloqueada 15 minutos y se notifica al correo. Fin.
- FA-5 Recuperar contraseña: el usuario pide un enlace de recuperación a su correo y define una contraseña nueva; se registra ContrasenaRestablecida. Fin.
- FA-6 Becario: la misma cuenta recibe el rol Becario/a al aceptar una oferta (HU-35); no se crea otra cuenta. Fin.

**Postcondiciones:** cuenta Activa con rol Postulante, lista para registrar el perfil.

### Criterios de aceptación

- CA-73.1 Creación. Dado un correo nuevo y una contraseña válida, cuando el postulante crea la cuenta y verifica el correo, entonces puede iniciar sesión.
- CA-73.2 Sin verificar. Dada una cuenta sin verificar, cuando intenta iniciar sesión, entonces se le pide verificar el correo.
- CA-73.3 Correo duplicado. Dado un correo ya registrado, cuando se intenta crear otra cuenta, entonces se rechaza sin revelar datos.
- CA-73.4 Bloqueo. Dados 5 intentos fallidos, entonces la cuenta queda bloqueada 15 minutos y el titular recibe aviso.
- CA-73.5 Una sola cuenta. Dado un postulante que acepta una oferta, entonces su misma cuenta tiene los roles Postulante y Becario/a.

**Bitácora:** CuentaCreada, CorreoVerificado, CuentaBloqueada, ContrasenaRestablecida. **Notificación:** enlaces de verificación y recuperación, y aviso de bloqueo.

Nota de diseño (para design.md): la gestión de usuarios y contraseñas se delega al proveedor de identidad (Keycloak, recomendado en las notas de clase), para no construirla desde cero.

## HU-74: Iniciar sesión con verificación en dos pasos

- **RF:** Restricción técnica del cliente ("cualquier persona con acceso a información financiera o de decisión —coordinadores, finanzas, dirección, comité— debe verificar su identidad con un segundo factor") y RF-37
- **Prioridad:** Debe tener
- **Actor principal:** Personal con acceso financiero o de decisión (Coordinador de programa, Miembro del comité evaluador interno o externo, Administrador financiero, Dirección)
- **Reglas:** RN-12, RD-23, RN-03

Como Coordinador de programa, Miembro del comité evaluador, Administrador financiero o Dirección, quiero verificar mi identidad con un segundo factor además de mi contraseña al iniciar sesión, para que nadie pueda tomar decisiones o ver información financiera usando solo mi contraseña.

**Requisito OpenSpec:** El sistema MUST exigir, en cada inicio de sesión de un usuario con rol de Coordinador, Miembro del comité, Administrador financiero o Dirección, un segundo factor válido después de la contraseña, y MUST negar toda operación de esos roles a una sesión que no completó esa verificación.

**Precondiciones:** el usuario tiene cuenta activa con uno de esos roles (HU-75).

### Flujo principal

1. El usuario ingresa correo y contraseña.
2. El sistema valida las credenciales y, por su rol, pide el segundo factor.
3. El usuario ingresa el código de su aplicación autenticadora.
4. El sistema valida que el código sea correcto y vigente.
5. El sistema abre la sesión marcada como verificada en dos pasos y registra SesionIniciadaConDosPasos. Fin.

### Flujos alternos

- FA-1 Primer ingreso (paso 2): si el usuario aún no configuró su segundo factor, el sistema le muestra el código para vincular su aplicación autenticadora y le pide confirmar un código antes de continuar; registra SegundoFactorConfigurado. Continúa en el paso 5.
- FA-2 Código incorrecto o vencido (paso 4): el sistema lo rechaza y pide otro; tras 5 intentos fallidos bloquea el inicio de sesión 15 minutos y registra VerificacionEnDosPasosFallida. Fin.
- FA-3 Acceso directo sin segundo factor: si alguien intenta entrar a una pantalla o servicio de esos roles con una sesión sin verificar (por ejemplo, con la URL), el sistema lo rechaza y lo lleva a la verificación. Fin.
- FA-4 Pérdida del dispositivo: la Dirección restablece el segundo factor del usuario (HU-75); en su siguiente ingreso se aplica FA-1. Fin.
- FA-5 Postulante o Becario: no se les pide segundo factor (HU-73). Fin.

**Postcondiciones:** sesión verificada en dos pasos, o acceso denegado.

### Criterios de aceptación

- CA-74.1 Exigido por rol. Dado un Administrador financiero con contraseña correcta, cuando no ingresa el segundo factor, entonces no accede a ninguna pantalla financiera.
- CA-74.2 Comité externo. Dado un Miembro del comité externo a la Fundación, cuando inicia sesión, entonces también se le exige el segundo factor.
- CA-74.3 Código inválido. Dados 5 códigos incorrectos, entonces el inicio de sesión queda bloqueado 15 minutos y se registra el evento.
- CA-74.4 Servidor. Dada una sesión sin segundo factor, cuando se llama directamente a una operación de revocación, entonces el servidor la rechaza.
- CA-74.5 Postulante. Dado un Postulante, cuando inicia sesión, entonces no se le pide segundo factor.

**Bitácora:** SesionIniciadaConDosPasos, SegundoFactorConfigurado, VerificacionEnDosPasosFallida. **Notificación:** aviso al usuario ante bloqueo.

Nota: el código de un solo uso de las operaciones sensibles (HU-41, HU-43, HU-48) es adicional a esta verificación: se pide en el momento de la operación, aunque la sesión ya esté verificada.

## HU-75: Gestionar usuarios internos y evaluadores externos

- **RF:** RF-37
- **Prioridad:** Debe tener
- **Actor principal:** Dirección
- **Secundarios:** Coordinador de programa (propone evaluadores externos), usuario invitado
- **Reglas:** RN-12, RD-23, RD-24, RN-03

Como Dirección, quiero dar de alta, cambiar el tipo de usuario y desactivar al personal interno y a los evaluadores externos, indicando a qué programas tiene acceso cada uno, para que cada persona trabaje solo con lo que le corresponde.

**Requisito OpenSpec:** El sistema MUST permitir solo a la Dirección crear, modificar y desactivar usuarios internos y evaluadores externos con un tipo de usuario y un alcance (todos los programas o una lista de programas); MUST registrar cada cambio en la bitácora; y MUST NOT borrar un usuario con historial, solo desactivarlo.

**Precondiciones:** la Dirección inició sesión con verificación en dos pasos (HU-74); existe al menos un tipo de usuario (HU-76).

### Flujo principal

1. La Dirección abre Usuarios y elige Nuevo usuario.
2. Ingresa nombre, correo, tipo de usuario (Coordinador de programa, Miembro del comité evaluador, Administrador financiero o Dirección) y alcance: todos los programas o los programas que indique.
3. El sistema valida que el correo no pertenezca a otro usuario y que el tipo de usuario no combine permisos incompatibles (RD-24).
4. El sistema crea el usuario Activo, envía la invitación para fijar la contraseña y registra UsuarioInternoCreado.
5. En su primer ingreso, el usuario fija la contraseña y configura el segundo factor (HU-74 FA-1). Fin.

### Flujos alternos

- FA-1 Correo ya registrado (paso 3): si el correo es de un Postulante o Becario, el sistema lo informa y no crea la cuenta interna; la misma persona no puede ser postulante y personal de la Fundación a la vez. Fin.
- FA-2 Evaluador externo (paso 2): la Dirección marca Externo e indica la institución; el alcance solo puede ser el comité de uno o más programas. El usuario no ve datos financieros ni de otros programas. Continúa en el paso 3.
- FA-3 Cambiar tipo o alcance: la Dirección edita el usuario; el cambio aplica desde la siguiente operación que haga, sin esperar a que cierre sesión, y se registra PermisosDeUsuarioCambiados con el valor anterior y el nuevo. Fin.
- FA-4 Desactivar: la Dirección desactiva al usuario con un motivo; el sistema cierra sus sesiones abiertas y registra UsuarioDesactivado. Si es evaluador con evaluaciones Asignadas o En borrador, el sistema las anula y avisa al Coordinador para reasignarlas (HU-14 FA-3, HU-16 FA-3). Fin.
- FA-5 Última Dirección (FA-3 o FA-4): el sistema no permite desactivar ni cambiar de tipo al único usuario Activo de Dirección. Fin.
- FA-6 Restablecer segundo factor: la Dirección restablece el segundo factor de un usuario que perdió su dispositivo; se registra SegundoFactorRestablecido. Fin.
- FA-7 Reactivar: la Dirección reactiva a un usuario Desactivado; conserva su historial. Fin.

**Postcondiciones:** usuario Activo, modificado o Desactivado; su historial (evaluaciones, decisiones, bitácora) se conserva siempre.

### Criterios de aceptación

- CA-75.1 Alta. Dado un correo nuevo, cuando la Dirección crea un Administrador financiero con alcance "todos los programas", entonces el usuario queda Activo y recibe la invitación.
- CA-75.2 Correo duplicado. Dado un correo de un Becario, cuando la Dirección intenta crear con él un usuario interno, entonces el sistema lo rechaza.
- CA-75.3 Externo limitado. Dado un evaluador externo con alcance en el programa A, cuando intenta abrir una postulación del programa B o un reporte financiero, entonces el servidor lo rechaza.
- CA-75.4 Cambio inmediato. Dado un Coordinador al que se le quita el programa A, cuando en la misma sesión intenta verificar una postulación de A, entonces el sistema lo rechaza.
- CA-75.5 Desactivación. Dado un evaluador con una evaluación En borrador, cuando la Dirección lo desactiva, entonces sus sesiones se cierran, la evaluación queda Anulada y el Coordinador recibe el aviso.
- CA-75.6 Sin borrado. Dado un usuario con decisiones registradas, cuando se intenta eliminarlo, entonces el sistema solo ofrece desactivarlo.
- CA-75.7 Última Dirección. Dado un único usuario Activo de Dirección, cuando se intenta desactivarlo, entonces el sistema lo impide.

**Bitácora:** UsuarioInternoCreado, PermisosDeUsuarioCambiados, UsuarioDesactivado, UsuarioReactivado, SegundoFactorRestablecido. **Notificación:** invitación al usuario nuevo; aviso al usuario cuando cambian sus permisos o se desactiva.

Nota de diseño: las cuentas viven en Keycloak; la plataforma guarda el tipo de usuario y el alcance por programa. El borrado físico no existe.

## HU-76: Gestionar tipos de usuario y permisos

- **RF:** RF-37
- **Prioridad:** Debe tener
- **Actor principal:** Dirección
- **Reglas:** RN-12, RD-24, RN-03

Como Dirección, quiero definir qué operaciones puede hacer cada tipo de usuario, para ajustar las responsabilidades del personal sin depender de un cambio en el sistema.

**Requisito OpenSpec:** El sistema MUST mantener un catálogo de tipos de usuario, cada uno con un conjunto de permisos tomado de una lista fija de operaciones; MUST impedir que un mismo tipo combine permisos incompatibles (RD-24); y MUST aplicar cualquier cambio de permisos a todos los usuarios de ese tipo desde su siguiente operación.

**Precondiciones:** la Dirección inició sesión con verificación en dos pasos.

### Flujo principal

1. La Dirección abre Tipos de usuario. El sistema muestra los tipos base (Coordinador de programa, Miembro del comité evaluador, Administrador financiero, Dirección) con sus permisos.
2. La Dirección elige un tipo y marca o desmarca permisos de la lista (por ejemplo: verificar postulaciones, asignar evaluadores, evaluar, emitir ranking, aprobar programas, registrar aportes, confirmar desembolsos, revocar becas, ver datos socioeconómicos, exportar reportes, gestionar usuarios).
3. El sistema valida que no queden permisos incompatibles juntos.
4. El sistema muestra cuántos usuarios se verán afectados y pide confirmar.
5. La Dirección confirma; el sistema guarda los permisos y registra PermisosDeTipoCambiados con la lista anterior y la nueva. Fin.

### Flujos alternos

- FA-1 Permisos incompatibles (paso 3): por ejemplo, evaluar postulaciones junto con emitir ranking, o registrar desembolsos junto con confirmar desembolsos. También editar rúbricas junto con registrar desembolsos (el ejemplo de RD-24). El sistema indica cuáles chocan y no guarda. Vuelve al paso 2.
- FA-2 Nuevo tipo: la Dirección crea un tipo con nombre único y elige sus permisos; continúa en el paso 3.
- FA-3 Tipo en uso: un tipo con usuarios Activos no se puede eliminar; el sistema pide reasignarlos primero (HU-75 FA-3). Fin.
- FA-4 Permisos de Dirección: el sistema no permite quitar al tipo Dirección los permisos gestionar usuarios y gestionar tipos de usuario, para no dejar la plataforma sin administración. Fin.
- FA-5 Roles externos fijos: Postulante y Becario no son editables; sus permisos son siempre sobre sus propios datos (HU-77). Fin.

**Postcondiciones:** catálogo de tipos de usuario actualizado y aplicado.

### Criterios de aceptación

- CA-76.1 Cambio aplicado. Dado el tipo Coordinador sin el permiso exportar reportes, cuando la Dirección lo agrega, entonces todos los Coordinadores pueden exportar desde su siguiente operación.
- CA-76.2 Incompatibles. Dado un tipo con evaluar postulaciones, cuando la Dirección le agrega emitir ranking, entonces el sistema lo rechaza indicando el choque.
- CA-76.3 Tipo en uso. Dado un tipo con usuarios Activos, cuando la Dirección intenta eliminarlo, entonces el sistema lo impide.
- CA-76.4 Dirección protegida. Dado el tipo Dirección, cuando se intenta quitarle gestionar usuarios, entonces el sistema lo impide.
- CA-76.5 Bitácora. Dado un cambio de permisos, entonces la bitácora guarda quién lo hizo, cuándo, y la lista anterior y la nueva.

**Bitácora:** TipoDeUsuarioCreado, PermisosDeTipoCambiados. **Notificación:** ninguna.

Nota de diseño: la lista de operaciones es fija y la define el sistema; cada servicio verifica el permiso de la operación, no el nombre del tipo de usuario. Las incompatibilidades (RD-24) se guardan como configuración.

## HU-77: Controlar el acceso a cada operación y dato

- **RF:** RF-37 y RNF de seguridad (datos socioeconómicos y financieros)
- **Prioridad:** Debe tener
- **Actor principal:** Sistema
- **Secundarios:** todos los usuarios
- **Reglas:** RD-23, RD-25, RN-25, RN-12, RN-03

Como Dirección, quiero que cada operación y cada dato se entreguen solo a quien tiene el permiso y el alcance necesarios, para proteger la información de los postulantes y de los fondos aunque alguien intente entrar por otra vía.

**Requisito OpenSpec:** El sistema MUST verificar en el servidor, en cada operación, la identidad del usuario, su permiso para esa operación, su alcance sobre el programa y, para Postulantes y Becarios, que el dato sea propio; MUST rechazar la operación si falta cualquiera de esas condiciones; y MUST registrar los intentos rechazados sobre datos sensibles.

**Precondiciones:** el usuario tiene una sesión válida (HU-73, HU-74).

### Flujo principal

1. El usuario solicita una operación o un dato (por ejemplo, abrir un expediente).
2. El sistema valida la sesión y, si el rol lo exige, que se completó la verificación en dos pasos.
3. El sistema verifica que el tipo de usuario tenga el permiso de esa operación (HU-76).
4. El sistema verifica el alcance: el programa del dato está dentro del alcance del usuario (HU-75), o el dato pertenece al propio Postulante o Becario.
5. El sistema entrega solo los campos que ese permiso puede ver: los datos socioeconómicos y los documentos del expediente solo a quien tenga ver datos socioeconómicos y alcance en el programa (RD-25).
6. El sistema ejecuta la operación. Fin.

### Flujos alternos

- FA-1 Sesión vencida o inválida (paso 2): el sistema rechaza la operación y pide iniciar sesión. Fin.
- FA-2 Sin permiso (paso 3): el sistema responde "No tiene permiso para esta operación", no revela si el dato existe y registra AccesoDenegado. Fin.
- FA-3 Fuera de alcance o dato ajeno (paso 4): por ejemplo, un Becario cambia el identificador de otra beca en la URL. El sistema responde como en FA-2 y registra AccesoDenegado. Fin.
- FA-4 Intentos repetidos: si un usuario acumula 10 accesos denegados en 10 minutos, el sistema avisa a la Dirección. Fin.
- FA-5 Conflicto de interés: si el usuario tiene un conflicto declarado con el postulante (HU-17, HU-79), el sistema trata la postulación como fuera de su alcance. Continúa en FA-3.

**Postcondiciones:** la operación se ejecuta solo con identidad, permiso y alcance válidos.

### Criterios de aceptación

- CA-77.1 Dato ajeno. Dado un Becario, cuando pide por URL el calendario de desembolsos de otra beca, entonces el servidor lo rechaza y registra el intento.
- CA-77.2 Sin permiso. Dado un Miembro del comité, cuando llama directamente al servicio de confirmar desembolsos, entonces el servidor lo rechaza aunque la pantalla no muestre el botón.
- CA-77.3 Campos sensibles. Dado un usuario de reportería sin ver datos socioeconómicos, cuando consulta una postulación, entonces no recibe los datos socioeconómicos ni los documentos.
- CA-77.4 Sin revelar existencia. Dado un identificador inexistente y uno de otro programa, cuando un Coordinador los pide, entonces recibe la misma respuesta en ambos casos.
- CA-77.5 Alerta. Dados 10 accesos denegados de un usuario en 10 minutos, entonces la Dirección recibe un aviso.
- CA-77.6 Conflicto. Dado un Coordinador con conflicto declarado con un postulante, cuando abre su postulación, entonces el sistema la rechaza.
- CA-77.7 Puntajes de otros evaluadores (RF-37). Dado un Evaluador asignado a una postulación, cuando consulta la postulación o llama al servicio de evaluaciones, entonces solo recibe su propia evaluación y no los puntajes de los demás.
- CA-77.8 Finanzas y rúbricas (RF-37). Dado un Administrador financiero, cuando intenta crear o modificar una rúbrica por la interfaz o por el servicio, entonces el servidor lo rechaza.

**Bitácora:** AccesoDenegado (solo sobre datos sensibles u operaciones restringidas). **Notificación:** aviso a la Dirección ante intentos repetidos.

Nota de diseño: el token JWT emitido por Keycloak lleva identidad y tipo de usuario; permisos y alcance se consultan en cada servicio. La interfaz oculta botones, pero la protección real es la del servidor.

## HU-78: Gestionar el calendario académico

- **RF:** RF-38
- **Prioridad:** Debe tener
- **Actor principal:** Dirección
- **Secundarios:** Sistema (cambio automático de periodo actual), Coordinador de programa (consulta)
- **Reglas:** RN-24, RN-03, RD-16, RD-18

Como Dirección, quiero definir la secuencia de periodos académicos (por ejemplo, 2026-1 y 2026-2) y cuál es el periodo actual, para ligar a ellos los programas, los ciclos, los reportes académicos y las renovaciones.

**Requisito OpenSpec:** El sistema MUST mantener una secuencia de periodos académicos con código único y fechas que no se solapan; MUST tener exactamente un periodo Actual; MUST mantener consultables los periodos Anteriores; y MUST NOT interrumpir las renovaciones, reportes ni desembolsos del periodo anterior que sigan en curso cuando cambia el periodo actual.

**Precondiciones:** la Dirección inició sesión con verificación en dos pasos.

### Flujo principal

1. La Dirección abre Calendario académico y elige Nuevo periodo.
2. Ingresa el código con formato AAAA-N (por ejemplo, 2026-2), la fecha de inicio y la fecha de fin.
3. El sistema valida que el código no exista, que el inicio sea anterior al fin y que las fechas no se solapen con otro periodo.
4. El sistema guarda el periodo como Futuro y registra PeriodoAcademicoCreado.
5. Al llegar la fecha de inicio, el sistema pasa ese periodo a Actual, el anterior a Anterior, y registra PeriodoActualCambiado. Fin.

### Flujos alternos

- FA-1 Datos inválidos (paso 3): código repetido, fechas invertidas o solapadas. El sistema indica el error y no guarda. Vuelve al paso 2.
- FA-2 Cambio anticipado: la Dirección marca un periodo Futuro como Actual antes de su fecha, con justificación; el sistema pide confirmar y aplica el paso 5. Fin.
- FA-3 Editar periodo: solo se pueden editar las fechas de un periodo Futuro, o la fecha de fin del Actual si no se solapa con el siguiente. Un periodo Anterior no se edita. Fin.
- FA-4 Eliminar periodo: solo se puede eliminar un periodo Futuro sin programas, ciclos ni becas ligados. Fin.
- FA-5 Trabajo en curso al cambiar (paso 5): las solicitudes de renovación Pendientes de evaluación, los reportes académicos por evaluar y los desembolsos Programados del periodo anterior siguen su curso con normalidad; el sistema no los cancela ni los mueve de periodo. Fin.
- FA-6 Sin periodo siguiente: 30 días antes del fin del periodo Actual, si no existe un periodo Futuro, el sistema avisa a la Dirección. Fin.

**Postcondiciones:** calendario con un único periodo Actual; periodos anteriores consultables.

### Criterios de aceptación

- CA-78.1 Crear. Dados los periodos 2026-1 (Actual), cuando la Dirección crea 2026-2 con fechas válidas, entonces queda Futuro.
- CA-78.2 Solapamiento. Dado 2026-1 hasta el 31/07, cuando se crea 2026-2 desde el 15/07, entonces el sistema lo rechaza.
- CA-78.3 Un solo actual. Dado el cambio de periodo, entonces en todo momento existe exactamente un periodo Actual.
- CA-78.4 Renovación en curso. Dada una solicitud de renovación de 2026-1 Pendiente de evaluación, cuando 2026-2 pasa a Actual, entonces la solicitud sigue pendiente y puede aprobarse.
- CA-78.5 Consulta histórica. Dado 2025-2 Anterior, cuando un Coordinador filtra reportes por ese periodo, entonces obtiene sus datos.
- CA-78.6 Sin eliminar en uso. Dado un periodo con un programa ligado, cuando se intenta eliminar, entonces el sistema lo impide.

**Bitácora:** PeriodoAcademicoCreado, PeriodoAcademicoModificado, PeriodoActualCambiado. **Notificación:** aviso a la Dirección si falta el periodo siguiente.

Nota de diseño: el cambio automático de periodo es un trabajo programado (Hangfire). Programas, ciclos y reportes académicos guardan el periodo al que pertenecen.

## HU-79: Declarar un conflicto de interés como Coordinador o Dirección

- **RF:** RF-39 y regla transversal de conflicto de interés
- **Prioridad:** Debería tener
- **Actor principal:** Coordinador de programa o Dirección
- **Secundarios:** Dirección (reasigna la responsabilidad)
- **Reglas:** RN-02, RD-23, RN-03

Como Coordinador de programa o Dirección, quiero declarar un conflicto de interés con un postulante específico, para quedar fuera de toda decisión sobre su postulación o su beca y que quede constancia de ello.

**Requisito OpenSpec:** El sistema MUST permitir a un Coordinador o a la Dirección declarar un conflicto de interés con un postulante con causa y explicación; desde ese momento MUST impedirle ver el expediente y tomar decisiones sobre la postulación o la beca de esa persona; y MUST asignar esas decisiones a otro responsable. La declaración MUST NOT poder retirarse.

**Precondiciones:** el usuario inició sesión con verificación en dos pasos y el postulante tiene una postulación o una beca en un programa de su alcance.

### Flujo principal

1. El Coordinador busca al postulante (por nombre o cédula, sin abrir el expediente) y elige Declarar conflicto de interés.
2. Selecciona la causa (parentesco, relación académica, relación laboral, relación personal u otra) y escribe una explicación breve.
3. El sistema pide confirmar que la acción no se puede deshacer.
4. El Coordinador confirma; el sistema registra ConflictoDeInteresDeclarado con la persona, el postulante, la causa, la fecha y la hora.
5. El sistema quita la postulación y la beca de ese postulante de las bandejas del Coordinador y le bloquea el acceso al expediente (HU-77 FA-5).
6. El sistema avisa a la Dirección para que asigne otro Coordinador responsable de las decisiones sobre ese postulante. Fin.

### Flujos alternos

- FA-1 Conflicto en una decisión en curso (paso 4): si el Coordinador tenía una verificación, una propuesta de suspensión o una solicitud de renovación de ese postulante a medio hacer, el sistema descarta lo no confirmado; lo ya confirmado se mantiene y queda marcado en la bitácora como anterior a la declaración. Continúa en el paso 5.
- FA-2 Declara la Dirección: si quien declara es un usuario de Dirección, otro usuario de Dirección toma las decisiones que le correspondan (por ejemplo, la revocación). Si no hay otro usuario de Dirección Activo, el sistema lo informa y la decisión queda pendiente. Fin.
- FA-3 Sin otro Coordinador: si el programa no tiene otro Coordinador, la Dirección asume esas decisiones. Fin.
- FA-4 Declaración duplicada: si ya existe una declaración de esa persona con ese postulante, el sistema lo informa y no crea otra. Fin.
- FA-5 Evaluador: si quien declara es Miembro del comité, se aplica HU-17. Fin.

**Postcondiciones:** conflicto registrado de forma permanente; el usuario queda excluido de todas las decisiones sobre ese postulante, en el ciclo actual y en los siguientes.

### Criterios de aceptación

- CA-79.1 Exclusión. Dado un Coordinador que declaró conflicto con un postulante, cuando intenta verificar su postulación o proponer la suspensión de su beca, entonces el servidor lo rechaza.
- CA-79.2 Reasignación. Dada una declaración confirmada, entonces la Dirección recibe el aviso para asignar otro responsable.
- CA-79.3 Irreversible. Dado un conflicto declarado, cuando el Coordinador intenta retirarlo, entonces el sistema no ofrece esa opción.
- CA-79.4 Bitácora. Dada una declaración, entonces la bitácora guarda quién, con quién, la causa, la explicación y la hora.
- CA-79.5 Ciclos siguientes. Dado un conflicto declarado en 2026-1, cuando el postulante vuelve a postular en 2026-2 a un programa del mismo Coordinador, entonces el Coordinador sigue excluido.

**Bitácora:** ConflictoDeInteresDeclarado, ResponsableReasignado. **Notificación:** aviso a la Dirección.

Nota: el conflicto es entre personas, no entre una persona y una postulación; por eso sigue vigente en los ciclos siguientes.

## HU-80: Consultar el panel de indicadores

- **RF:** RF-40 y RNF de actualizaciones en tiempo real
- **Prioridad:** Podría tener
- **Actor principal:** Dirección
- **Secundarios:** Sistema (actualiza los indicadores con los eventos)
- **Reglas:** RD-15, RD-25

Como Dirección, quiero ver un panel con los indicadores clave que se actualice solo a medida que ocurren los hechos, para seguir la gestión de la Fundación sin recargar la página ni frenar el trabajo diario del equipo.

**Requisito OpenSpec:** El sistema MUST mostrar a la Dirección los indicadores postulantes activos por ciclo, tasa de aprobación, presupuesto ejecutado versus disponible y becarios en riesgo de incumplimiento; MUST actualizarlos con cada evento relevante sin que el usuario recargue la página; y MUST calcularlos desde un modelo de lectura separado de las operaciones transaccionales.

**Precondiciones:** la Dirección inició sesión con verificación en dos pasos.

### Flujo principal

1. La Dirección abre Panel de indicadores.
2. El sistema muestra, para el periodo Actual y todos los programas: postulantes activos por ciclo (postulaciones Recibidas, En verificación o En evaluación); tasa de aprobación (Otorgadas entre las postulaciones con decisión final: Otorgada, Rechazada o No elegible); presupuesto ejecutado vs. disponible (desembolsado, comprometido y disponible por programa); y becarios en riesgo de incumplimiento (becas en estado activo, RD-15, con permanencia No cumple o con un compromiso o reporte académico vencido).
3. La Dirección filtra por periodo, programa o universidad.
4. Cuando ocurre un evento (nueva postulación, desembolso pagado, cambio de estado de una beca), el panel se actualiza solo en pocos segundos. Fin.

### Flujos alternos

- FA-1 Ver detalle: la Dirección hace clic en un indicador y ve la lista que lo compone (por ejemplo, los becarios en riesgo). Solo ve los datos socioeconómicos si tiene ese permiso (RD-25). Fin.
- FA-2 Conexión en tiempo real perdida: el panel muestra "Datos actualizados a las HH:MM" y reintenta la conexión; al reconectar, carga los datos al día. Fin.
- FA-3 Sin datos: si el filtro no tiene datos, el panel muestra el indicador en cero con el texto "Sin datos para este filtro". Fin.
- FA-4 Sin permiso: un usuario sin el permiso ver panel de indicadores recibe acceso denegado (HU-77). Fin.

**Postcondiciones:** ninguna sobre los datos; el panel es solo de lectura.

### Criterios de aceptación

- CA-80.1 Indicadores. Dado el periodo Actual, cuando la Dirección abre el panel, entonces ve los cuatro indicadores con sus valores.
- CA-80.2 Tiempo real. Dado el panel abierto, cuando se confirma un desembolso como Pagado, entonces el presupuesto ejecutado cambia sin recargar la página.
- CA-80.3 Tasa. Dadas 10 decisiones finales con 4 Otorgadas, entonces la tasa de aprobación mostrada es 40 %.
- CA-80.4 Riesgo. Dado un becario Activo con permanencia No cumple, entonces aparece en becarios en riesgo; uno con beca Concluida no aparece.
- CA-80.5 Aislamiento. Dado el panel abierto por la Dirección en un momento de alta carga, entonces las operaciones de postulación y desembolso no se ven afectadas, porque el panel lee de su propio modelo de lectura.
- CA-80.6 Reconexión. Dada una caída de la conexión en tiempo real, entonces el panel muestra la hora de la última actualización y se pone al día al reconectar.

**Bitácora:** ninguna (solo lectura). **Notificación:** ninguna.

Nota de diseño: modelo de lectura CQRS alimentado por los eventos de dominio y enviado al navegador por WebSocket; puede compartir el modelo de lectura con el reporte consolidado institucional (RF-34)
