# 11 – Value Objects

| VO | Campos | Validación |
|---|---|---|
| IDs propios | `PostulanteId`, `CicloId`, `PostulacionId` | UUID |
| IDs externos | `CuentaId`, `ProgramaBecaId`, `UniversidadId`, `CarreraId`, `PeriodoAcademicoId`, `BecaId`, `CoordinadorId` | referencia |
| `Identificacion` | tipo, número | única entre perfiles |
| `Contacto` | correo, teléfono, dirección | correo válido |
| `CondicionAcademica` | MATRICULADO / ADMITIDO | obligatoria |
| `DatosAcademicos` | universidad, carrera, período, condición | convenio vigente, carrera elegible |
| `Dinero` | monto, moneda | ≥ 0 |
| `ComposicionFamiliar` | integrantes | ≥ 1 |
| `PerfilSocioeconomico` | ingreso, composición | confidencial |
| `CopiaPerfil` | snapshot de todos los datos al enviar | inmutable |
| `VentanaCiclo` | apertura, cierre, límite de subsanación | apertura < cierre < límite; apertura no pasada al publicar |
| `Cupo` | cantidad | 1 ≤ cupo ≤ disponible |
| `CriteriosAdicionales` | promedio mínimo, umbral de ingreso | rangos válidos |
| `EstadoCiclo` | PROGRAMADO, ABIERTO, CERRADO | – |
| `DocumentoRequerido` | tipo, obligatorio | tipos únicos por ciclo |
| `TipoDocumento` | identificación, notas, constancia de inscripción/admisión, constancia de ingresos, carta de recomendación | – |
| `ReferenciaArchivo` | ruta Firebase, nombre, formato, tamaño | PDF/JPG/PNG; tamaño ≤ máximo configurable |
| `EstadoDocumento` | CARGADO, APROBADO, RECHAZADO | – |
| `MotivoRechazo` | texto | no vacío ni solo espacios |
| `Justificacion` | texto | no vacía |
| `EstadoPostulacion` | 7 estados del PRD | transiciones en la raíz |
| `EtapaPrevia` | EN_PREPARACION, SIN_EFECTO | no es estado PRD |
| `NumeroPostulacion` | secuencia o código | único |
| `MotivoNoElegible` | texto + lista de documentos | no vacío |
| `DestinoAnulacion` | ADMITIR_A_EVALUACION, REABRIR_SUBSANACION | – |
| `FechaLimiteSubsanacion` | instante | futura al reabrir |
| `ReglaDobleBeneficio` | A, B | – |
| `AvanceObligatorios` | cargados, total | «2 de 4 obligatorios cargados» |
