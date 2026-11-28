# Proposal: HU-30 Registrar una universidad aliada y su convenio

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-14 · **Prioridad:** Debe tener
- **Actor principal:** Dirección de la Fundación · **Secundario:** Sistema (vence el convenio en su fecha)
- **Reglas:** RN-12, RD-10, RN-03; RN-11 (código de un solo uso para los datos bancarios, nota de la HU)
- **Depende de:** microservicio de Programas (cambio técnico, #60 y #61): PostgreSQL, JWT, outbox, Hangfire
- **Habilita:** HU-27 con universidades reales (hoy usa un catálogo simulado), HU-31 (costos por periodo), HU-34 (monto de la oferta), el perfil del postulante del Área 1 (HU-01) y el pago directo a la universidad del Área 4 (HU-42)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

Los programas y las postulaciones solo deben usar instituciones con **convenio vigente**, pero hoy la plataforma no sabe cuáles son:

1. **La HU-27 usa un catálogo simulado** de universidades. Un programa no puede configurarse con universidades reales, y fuera de desarrollo no hay de dónde sacarlas.
2. **El Área 1 ya llama a tus rutas de convenios**, para el perfil del postulante, y hoy no existen.
3. **No hay costo de matrícula de referencia**, que es la base del monto de cada beca (HU-31, HU-34).
4. **Un convenio vencido seguiría ofreciéndose** a postulantes y programas si nadie lo vence en su fecha.

## What Changes

- **Universidades aliadas (nuevo agregado `UniversidadAliada`):** la Dirección registra cada universidad con:
  - nombre e identificación legal (RIF) única;
  - un convenio con resumen, documento PDF y fechas de inicio y fin;
  - al menos una carrera, cada una con su costo de matrícula de referencia para un periodo académico;
  - el contacto designado (Enlace de universidad aliada);
  - los datos bancarios para el pago directo;
  - opcionalmente, la integración académica (URL de su API, formato y escala de notas), sin credenciales.
  - Casos: CA-30.1, CA-30.2, CA-30.3; FA-1 y FA-2.
- **Documento del convenio en Firebase** (CA-30.5): se guarda con un puerto de almacenamiento; si el registro falla después de guardarlo, se borra.
- **Renovar el convenio** (FA-3): un convenio nuevo con nuevas fechas; el anterior queda en el historial y la universidad vuelve a estar disponible.
- **Agregar y retirar carreras** (FA-4): agregar exige su costo; retirar impide nuevas postulaciones a esa carrera sin tocar becas vigentes.
- **Vencimiento automático** (paso 8, CA-30.4, FA-5): un proceso diario pasa a Vencido los convenios cuya fecha de fin pasó y publica `ConvenioVencido` con los programas que usan la universidad, para que el Área 6 avise a la Dirección y a sus Coordinadores. Desde el día siguiente al fin, la universidad deja de ofrecerse aunque el proceso no haya corrido todavía.
- **Datos bancarios con código de un solo uso** (nota de la HU, RN-11): cambiarlos exige un OTP en dos pasos, igual que la HU-41 del Área 4. Se guardan cifrados y solo se muestran los últimos 4 dígitos.
- **Lectura para otras HU y áreas:**
  - La HU-27 lee las universidades reales en lugar del catálogo simulado.
  - El Área 1 obtiene las universidades con convenio vigente y sus carreras.
- **Seguridad:** solo la Dirección con verificación en dos pasos registra y modifica (RN-12). Las consultas de convenios las usan los otros servicios (rol `Integracion`) y el personal interno con 2FA.
- **Bitácora y eventos** (RN-03): `UniversidadAliadaRegistrada`, `ConvenioRenovado`, `ConvenioVencido`, `CarreraDelConvenioAgregada`, `CarreraDelConvenioRetirada` y `DatosBancariosDeLaUniversidadCambiados`. Se guardan en la misma transacción, sin datos de contacto ni números de cuenta.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: universidades aliadas, convenios, carreras y costos de referencia; vencimiento del convenio; datos bancarios con OTP; lectura de convenios para otras áreas.

## Impact

- **Área 1:** las rutas quedan en `/api/programas/convenios/universidades-vigentes` y `/api/programas/convenios/universidades/{id}/carreras`, con las mismas respuestas que hoy espera su adaptador. Debe poner el prefijo en `AREA3_PROGRAMAS_URL` (`http://programas:8080/api/programas`) y llamar a `convenios/...`.
- **Área 6:** recibe `ConvenioVencido` con los programas afectados, para notificar a la Dirección y a sus Coordinadores.
- **Área 7:** hasta que defina su servicio de OTP, se usa uno simulado solo en desarrollo, como el Área 4.
- **HU-27:** se retira el catálogo simulado de universidades; sus pruebas registran universidades reales.
- **Configuración nueva:** `PROGRAMAS_CLAVE_CIFRADO` (datos bancarios) y `FIREBASE_STORAGE_BUCKET` (documentos), sin valores en el repositorio.
- **Fuera de alcance:**
  - corregir costos y registrar costos de periodos nuevos (HU-31);
  - leer notas desde la API de la universidad (Mock API de Postman, con Adapter y Strategy/Factory): es del Área 5, según la nota de la HU; aquí solo se registra cómo leerlas.
