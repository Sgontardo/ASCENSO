## ADDED Requirements

### Requirement: Entrega y corrección de reporte académico del becario (HU-51)

La pantalla `/seguimiento/mi-beca/reportes` MUST cargar el formulario del periodo para el `Becario`, mostrar datos certificados si existen, validar archivos PDF/JPEG/PNG de hasta 10 MiB y enviar entregas (`POST`) o correcciones (`PUT` cuando `puedeCorregir` es verdadero) como `multipart/form-data`.

#### Scenario: Entrega válida y acuse de entrega tardía

- **WHEN** el `Becario` completa el formulario, adjunta constancias válidas y envía el reporte
- **THEN** la UI envía `FormData` (`periodo`, `datos` JSON y archivos por clave exacta) a `POST /api/seguimiento/mi-beca/reportes` y muestra el acuse indicando versión, estado y si fue entrega tardía

#### Scenario: Validación de archivo inválido y corrección

- **WHEN** se intenta adjuntar un archivo distinto a PDF/JPEG/PNG o mayor a 10 MiB, o corregir un reporte con `puedeCorregir: true`
- **THEN** se rechaza en cliente antes del envío si el archivo es inválido, y la corrección usa `PUT /api/seguimiento/mi-beca/reportes/{reporteId}` manejando conflictos `409` y errores `503`

### Requirement: Consulta de evaluación de permanencia del becario (HU-54)

La pantalla `/seguimiento/mi-beca/permanencia` MUST mostrar al `Becario` el resultado de permanencia del periodo seleccionado (`resultado`, `origenReporte`, `evaluadoEn`, `condicionesIncumplidas`, `consecuencia`, `estadoPropuesta` y `siguientePaso`), o un `EstadoVacio` si aún no existe evaluación.

#### Scenario: Visualización de cumplimiento o incumplimiento

- **WHEN** el `Becario` consulta un periodo en `/seguimiento/mi-beca/permanencia`
- **THEN** se muestra la insignia del resultado, el detalle de condiciones incumplidas (si existen) y el texto orientativo `siguientePaso`, restringido al rol `Becario`

### Requirement: Bandeja y decisión de consecuencias por incumplimiento (HU-55)

La pantalla `/seguimiento/incumplimientos` MUST permitir al `Coordinador` con 2FA revisar incumplimientos pendientes, confirmar, ajustar (solo entre `permitidas`) o descartar con justificación obligatoria, exigiendo `ConfirmacionOtp` (campo `codigo`) cuando la consecuencia efectiva sea `Revocacion`.

#### Scenario: Confirmar o ajustar con OTP para revocación

- **WHEN** el `Coordinador` confirma o ajusta una consecuencia cuyo valor efectivo es `Revocacion`
- **THEN** la UI solicita OTP en `POST /api/seguimiento/becas/consecuencias/{id}/otp` y envía `codigo` en `/confirmar` o `/ajustar`, limpiando el código al finalizar o cancelar

#### Scenario: Descarte con justificación y guardia 2FA

- **WHEN** el `Coordinador` intenta descartar sin justificación o un usuario sin rol `Coordinador`/2FA accede a la ruta
- **THEN** se exige justificación antes de invocar `/descartar`, y `GuardiaDeRuta` deniega acceso (403) a usuarios no autorizados
