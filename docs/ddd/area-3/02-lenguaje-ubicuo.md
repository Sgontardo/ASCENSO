# 02 · Lenguaje ubicuo (glosario)

*Una palabra, un significado: el mismo en la conversación, el documento, el código y la base de datos.* Los estados se escriben exactamente como en el documento oficial; en C# se quitan espacios y tildes (`En configuración` → `EnConfiguracion`).

## Programa y presupuesto

| Término del negocio | Definición | En el código (clase / miembro) | En la BD (tabla) |
|---|---|---|---|
| Programa de beca (o fondo) | Iniciativa de financiamiento con presupuesto, criterios de elegibilidad y cupo propios (PRD). Nombre único en su periodo académico de inicio. | `ProgramaDeBeca` | `programa_de_beca` |
| Estado del programa | `En configuración` (recién registrado o devuelto), `Pendiente de aprobación` (enviado por el Coordinador), `Vigente` (aprobado por la Dirección; admite ciclos). | `EstadoPrograma` (enum) | columna `estado` |
| Coordinador responsable | Único Coordinador de programa que puede configurar el programa, emitir sus ofertas y revisar sus compromisos. Lo asigna la Dirección. | `ProgramaDeBeca.CoordinadorId` | `coordinador_id` |
| Tipo de cobertura | Cobertura total (100 % del costo de matrícula de referencia), cobertura parcial (porcentaje entero de 1 a 99) o monto fijo por periodo. | `Cobertura` (`CoberturaTotal`, `CoberturaParcial`, `CoberturaMontoFijo`) | columnas `cobertura_tipo`, `cobertura_porcentaje`, `cobertura_monto` |
| Cupo | Cantidad máxima de becarios del programa. Entero mayor que cero. En un programa Vigente solo aumenta. | `Cupo` (VO) | `cupo` |
| Duración | Número de periodos académicos que dura la beca. | `DuracionEnPeriodos` (VO) | `duracion_periodos` |
| Permite acumulación | Si el programa admite que el becario tenga otra beca vigente en el mismo periodo (RF-01). Nunca permite dos de cobertura completa (RN-01). | `ProgramaDeBeca.PermiteAcumulacion` | `permite_acumulacion` |
| Exige compromiso | Si el becario debe entregar el compromiso firmado antes de los desembolsos (RF-17). | `ProgramaDeBeca.ExigeCompromiso` | `exige_compromiso` |
| Aporte | Monto que un donante entrega a un programa para un periodo académico, con fecha y referencia del acuerdo. Inmutable (RD-10). | `Aporte` (entidad hija) | `aporte` |
| Ajuste de aporte | Registro nuevo, positivo o negativo, con justificación, que corrige un aporte sin modificarlo (HU-29 FA-4). | `AjusteDeAporte` (entidad hija) | `ajuste_de_aporte` |
| Presupuesto total | Suma de aportes y ajustes. **Nunca se escribe a mano** (RD-09). | `ProgramaDeBeca.PresupuestoTotal` (calculado, sin setter) | — (se calcula) |
| Comprometido | Lo reservado y aún no desembolsado: ofertas emitidas, becas sin desembolsar y renovaciones pendientes (RN-05). | `ProgramaDeBeca.Comprometido` (calculado) | — |
| Desembolsado | Lo pagado, según lo confirmado por el Área 4. | `ProgramaDeBeca.Desembolsado` (calculado) | — |
| Disponible | Presupuesto total − comprometido − desembolsado. Nunca es negativo (CA-33.6). | `ProgramaDeBeca.Disponible` (calculado) | — |
| Cupo disponible | Cupo − ofertas emitidas − becas que ocupan cupo. | `ProgramaDeBeca.CupoDisponible` (calculado) | — |
| Reserva de presupuesto | Monto (y, si es una oferta, un cupo) apartado para una operación de origen: una oferta, una beca o una renovación. | `ReservaDePresupuesto` (entidad hija), `OrigenDeReserva` | `reserva_de_presupuesto` |
| Resultado de reserva | Respuesta de la reserva: aceptada, o rechazada con el monto pedido y el disponible, o "sin cupo disponible". | `ResultadoDeReserva` (VO) | — |
| Liberar | Devolver al disponible lo no desembolsado de una reserva, y el cupo si lo ocupaba (oferta rechazada o expirada, renovación rechazada, beca revocada o concluida). | `ProgramaDeBeca.Liberar` | — |

## Configuración del programa

| Término del negocio | Definición | En el código (clase / miembro) | En la BD (tabla) |
|---|---|---|---|
| Configuración del programa | Elegibilidad, permanencia, renovación, plazos y texto del compromiso que define el Coordinador (HU-27). | `ConfiguracionDelPrograma` (entidad hija) | `configuracion_del_programa` |
| Universidad elegible | Universidad aliada con convenio Vigente asociada al programa, con sus carreras elegibles. | `UniversidadElegible` (VO) | `universidad_elegible` |
| Carrera elegible | Carrera del convenio de esa universidad que el programa acepta. | `UniversidadElegible.CarreraIds` | `carrera_elegible` |
| Condición de permanencia | Lo que el becario debe cumplir para conservar la beca: nombre, tipo de dato (número, sí o no, archivo, texto), límite si aplica, si es obligatoria y la consecuencia. El promedio mínimo es la condición base. | `CondicionDePermanencia` (VO) | `condicion_de_permanencia` |
| Consecuencia por incumplimiento | Llamado de atención, suspensión o revocación. | `Consecuencia` (enum) | columna `consecuencia` |
| Reglas de renovación | Promedio mínimo para renovar, ventana de solicitud (días antes del cierre del periodo) y si hay excepción a la conclusión automática (RF-26). | `ReglasDeRenovacion` (VO) | columnas en `configuracion_del_programa` |
| Plazos del programa | Días para responder la oferta, días para entregar el compromiso, duración máxima de una pausa, días para el reporte académico y antelación de recordatorios. | `PlazosDelPrograma` (VO) | columnas en `configuracion_del_programa` |
| Texto de las obligaciones del compromiso | Texto que se imprime en el compromiso del becario. Solo si el programa exige compromiso. | `ConfiguracionDelPrograma.TextoDelCompromiso` | `texto_del_compromiso` |
| Configuración completa | Al menos una universidad con al menos una carrera, al menos una condición de permanencia, reglas de renovación completas y plazos mayores que cero. | `ProgramaDeBeca.VerificarCompletitud()` (con `VerificadorDeCompletitud`) | — |
| Observaciones de la Dirección | Texto obligatorio con el que la Dirección devuelve el programa al Coordinador. | `Observaciones` (VO) | `observaciones` |

## Donantes, universidades y costos

| Término del negocio | Definición | En el código (clase / miembro) | En la BD (tabla) |
|---|---|---|---|
| Donante / patrocinador | Empresa, egresado o persona que financia uno o más programas. Estados: `Activo`, `Inactivo`. | `Donante`, `EstadoDonante` | `donante` |
| Tipo de donante | Empresa, egresado o persona. | `TipoDeDonante` (enum) | columna `tipo` |
| Identificación fiscal | RIF (empresa) o cédula (persona o egresado). Única entre donantes. | `IdentificacionFiscal` (VO) | `identificacion_fiscal` (índice único) |
| Universidad aliada | Institución con la que la Fundación tiene un convenio. Identificación legal (RIF) única. | `UniversidadAliada` | `universidad_aliada` |
| Convenio | Acuerdo con la universidad: resumen, documento en Firebase y vigencia. Estados: `Vigente`, `Vencido`. Renovarlo crea un convenio nuevo; el anterior queda en el historial. | `Convenio`, `EstadoConvenio` | `convenio` |
| Carrera del convenio | Carrera que cubre el convenio. Retirarla impide nuevas postulaciones, sin afectar becas vigentes. | `CarreraDelConvenio` | `carrera_del_convenio` |
| Costo de matrícula de referencia | Valor por universidad, carrera y periodo académico con el que se calcula el monto de las becas. No se modifica una vez usado en un cálculo. | `CostoDeMatriculaDeReferencia` (entidad hija) | `costo_de_matricula` |
| Enlace de universidad aliada | Contacto designado de la universidad (nombre, cargo, correo, teléfono). | `ContactoDesignado` (VO) | columnas en `universidad_aliada` |
| Datos bancarios de la universidad | Cuenta para el pago directo a la universidad (HU-42). Cambiarlos exige OTP. | `DatosBancariosDeLaUniversidad` (VO) | columnas cifradas |

## Otorgamiento

| Término del negocio | Definición | En el código (clase / miembro) | En la BD (tabla) |
|---|---|---|---|
| Oferta de beca | Propuesta formal a un postulante seleccionado: monto por periodo, duración, condiciones y fecha límite. Estados: `Emitida`, `Aceptada`, `Rechazada`, `Expirada`. | `OfertaDeBeca`, `EstadoOferta` | `oferta_de_beca` |
| Carta de otorgamiento | PDF que acompaña la oferta con los datos del postulante, del programa y de la beca. Se guarda en Firebase. | `CartaDeOtorgamiento` (VO con `ReferenciaDeArchivo`) | columna `carta_ref` |
| Fecha límite de respuesta | Fecha de emisión + días configurados en el programa. Se compara con la **hora del servidor**. | `OfertaDeBeca.FechaLimiteDeRespuesta` | `fecha_limite_respuesta` |
| Monto por periodo | Monto de la beca en un periodo, calculado con el tipo de cobertura y el costo de matrícula de referencia del periodo. | `OfertaDeBeca.MontoPorPeriodo` (`Dinero`) | `monto_por_periodo` |
| Origen de la oferta | Ranking emitido (dentro del corte) o lista de espera (propuesta). | `OrigenDeOferta` (enum) | columna `origen` |
| Becario/a | Postulante que aceptó una oferta y pasa a ser beneficiario (directriz del 12-nov). Una persona es un solo becario aunque tenga becas en varios programas. | `Becario` | `becario` |
| Beca | Beneficio del becario en un programa y periodo. **Su dueño es el Área 5**; aquí solo se usa su `BecaId`. | `BecaId` | — |
| Compromiso del becario | Documento con las obligaciones del becario que debe entregarse firmado si el programa lo exige. Estados: `Pendiente`, `En revisión`, `Aprobado`, `Rechazado`. | `CompromisoDelBecario`, `EstadoCompromiso` | `compromiso_del_becario` |
| Versión del compromiso | Cada archivo cargado; las rechazadas se conservan. | `VersionDelCompromiso` (entidad hija) | `version_del_compromiso` |
| Habilita desembolsos | El compromiso está Aprobado, o el programa no exige compromiso. Es el "check" que pide el profesor. | `CompromisoDelBecario.HabilitaDesembolsos` | — |

## Actores (según el tipo de usuario del JWT)

| Actor | Qué hace en el área | Política |
|---|---|---|
| Dirección de la Fundación | Registra y aprueba programas, registra universidades y costos, cambia el Coordinador. | `RequiereDireccion2FA` |
| Coordinador de programa | Configura su programa, emite ofertas y revisa compromisos **solo de los programas de los que es responsable**. | `RequiereCoordinadorResponsable2FA` |
| Administrador financiero | Registra donantes, aportes y ajustes; consulta el presupuesto. | `RequiereFinanzasODireccion2FA` |
| Postulante | Responde su propia oferta. | `RequierePostulantePropietario` |
| Becario/a | Carga su propio compromiso. | `RequiereBecarioPropietario` |
| Sistema | Reserva y libera presupuesto, expira ofertas, vence convenios y alerta compromisos vencidos. | actor `Sistema` en la bitácora |

## Palabras prohibidas

| No decir | Decir | Por qué |
|---|---|---|
| "Fondo" y "programa" como cosas distintas | **Programa de beca** | El PRD los usa como sinónimos; en el código solo existe `ProgramaDeBeca`. |
| "Presupuesto asignado", "monto del programa" | **Presupuesto total** | Siempre es la suma de aportes; no hay otro presupuesto. |
| "Saldo" | **Disponible** | "Saldo" no distingue entre comprometido y desembolsado. |
| "Editar un aporte", "borrar un aporte" | **Registrar un ajuste** | RD-10: los aportes no se editan ni se borran. |
| "Becado", "beneficiario" | **Becario/a** | Término del PRD. |
| "Aprobar la beca" (al aceptar la oferta) | **Aceptar la oferta**; la beca queda **Otorgada** | La beca nace Otorgada y se activa después (RN-26). |
| "Firmar electrónicamente", "validar la firma" | **Aprobar el compromiso** | Directriz del 22-oct: no hay firma electrónica ni lectura automática del PDF. |
| "Oferta cancelada", "oferta vencida" | **Oferta Rechazada** (la rechazó el postulante) u **oferta Expirada** (nadie respondió) | CA-36.5: expirada no es rechazada. |
| "Convenio activo/inactivo" | **Convenio Vigente / Vencido** | Estados del documento oficial. |
| "Rol" para el Coordinador o la Dirección | **Tipo de usuario** | Convención del Área 7; "rol" se reserva para Postulante y Becario y para el rol del actor en la bitácora. |
