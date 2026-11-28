# Tasks: HU-30 Registrar una universidad aliada y su convenio

Referencias:
- `design.md` (decisiones 1 a 11).
- `docs/ddd/area-3/08-agregado-universidad-aliada.md`, `12-value-objects.md`, `14-eventos-de-dominio.md` y `17-trazabilidad-reglas.md` (INV-UNI-01 a INV-UNI-08).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Cada prueba lleva el código del CA o FA en su nombre. Todo se ejecuta sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo de dominio documentado

- [x] 1.1 Revisar `docs/ddd/area-3/08`, `12`, `14` y `17` contra este `design.md` y corregir lo que no coincida: reglas implícitas RI-30.1 a RI-30.6, formatos de los VO, eventos y contenido de integración, `IProgramasQueUsanUniversidad`, OTP en dos pasos.

## 2. Dominio: universidad, convenio, carreras y costos

- [x] 2.1 Escribir las pruebas de los VO y verificar que fallan:
  - `IdentificacionLegal` (`[JG]` + 9 dígitos; normalización);
  - `NombreDeUniversidad`;
  - `ContactoDesignado`;
  - `DatosBancariosDeLaUniversidad` (20 dígitos, tipo de cuenta, enmascarado `****1234`);
  - `VigenciaDelConvenio` (fin > inicio, `Contiene`);
  - `IntegracionAcademica` (URL sin credenciales, escala numérica coherente);
  - `ReferenciaDeArchivo` (PDF, tamaño máximo).
- [x] 2.2 Implementar los VO hasta verde.
- [x] 2.3 Escribir las pruebas del agregado y verificar que fallan:
  - CA-30.1 registro Vigente con dos carreras y dos costos, y `UniversidadAliadaRegistrada`;
  - CA-30.3 sin carreras; FA-2 fechas y costos inválidos; RI-30.1 convenio ya vencido; RI-30.5 costo repetido;
  - RI-30.2 inicio futuro: Vigente pero no disponible hasta su inicio;
  - FA-3 renovar con el convenio Vencido y con el Vigente (RI-30.3), con `ConvenioRenovado` y un solo Vigente;
  - FA-4 agregar carrera con costo (sin costo → rechazo; nombre repetido → `Carrera.Repetida`; retirada y vuelta a agregar);
  - FA-4 retirar carrera (`CarreraDelConvenioRetirada`); RI-30.6 la última no;
  - CA-30.4 `VencerSiCorresponde` (vence al día siguiente del fin, idempotente, `ConvenioVencido`);
  - `CambiarDatosBancarios` solo con `ComprobanteOtp` del propósito correcto;
  - `Version` sube con cada cambio.
- [x] 2.4 Implementar `UniversidadAliada`, `Convenio`, `CarreraDelConvenio`, `CostoDeMatriculaDeReferencia`, sus eventos y errores hasta verde.

## 3. Aplicación: comandos, consultas y bitácora

- [x] 3.1 Escribir las pruebas de `RegistrarUniversidadAliadaHandler` con dobles y verificar que fallan:
  - CA-30.1 y CA-30.5: guarda el documento, registra y publica;
  - CA-30.2 / FA-1: identificación duplicada (consulta previa) con el id existente, sin guardar el documento;
  - periodo inexistente;
  - compensación: si guardar falla después del documento, el documento se borra.
- [x] 3.2 Escribir las pruebas de renovar, agregar carrera, retirar carrera y vencer (`VencerConveniosCumplidosHandler` con `IProgramasQueUsanUniversidad`) y verificar que fallan.
- [x] 3.3 Escribir las pruebas del cambio de datos bancarios en dos pasos con un `IServicioOtp` falso y verificar que fallan: emitir con la huella, confirmar válido, `Otp.*` y otra huella.
- [x] 3.4 Escribir las pruebas de las consultas y verificar que fallan: búsqueda y detalle (cuenta enmascarada), universidades vigentes y carreras para el Área 1, y `IUniversidadesElegiblesReader` real.
- [x] 3.5 Escribir las pruebas de autorización: solo la Dirección con 2FA escribe (Coordinador → denegado; sin 2FA → denegado).
- [x] 3.6 Implementar comandos, consultas, validadores, los puertos (`IUniversidadAliadaRepository`, `IAlmacenDeDocumentos`, `IServicioOtp`, `IProgramasQueUsanUniversidad`, lector) y la traducción de la identificación duplicada hasta verde.
- [x] 3.7 Escribir las pruebas de los manejadores de bitácora de los seis eventos (sin datos de contacto ni cuenta completa) y la traducción de integración de cada uno; luego implementarlos. Prueba de "todo evento tiene traducción" en verde.

## 4. Infraestructura

- [x] 4.1 Escribir las pruebas de integración (PostgreSQL con Testcontainers) y verificar que fallan:
  - guardar y recuperar una universidad completa (convenios, carreras, costos, integración);
  - datos bancarios cifrados en la base (la columna no contiene el número) y legibles al recuperar;
  - índice único con dos contextos → identificación duplicada;
  - dos cambios simultáneos → conflicto de concurrencia;
  - `IProgramasQueUsanUniversidad` lee la configuración JSON;
  - lector de universidades disponibles por fecha.
- [x] 4.2 Mapear el agregado y crear la migración `Hu30UniversidadAliada`. Implementar el cifrado con `PROGRAMAS_CLAVE_CIFRADO`, el repositorio, los lectores y la traducción de unicidad en `UnitOfWork`.
- [x] 4.3 Escribir las pruebas de `AlmacenLocalSimulado` y `ServicioOtpSimulado` (5 minutos, 3 intentos, uso único, huella) y luego implementarlos. Implementar `AlmacenFirebase` (sin prueba automática; prueba manual documentada). Registrar los simulados solo en Development y pruebas; fuera de ahí, sin configuración, el servicio no arranca.
- [x] 4.4 Programar `VencerConveniosCumplidos` en Hangfire (diario 00:05, `America/Caracas`) y retirar `UniversidadesElegiblesSimuladas`.

## 5. API

- [x] 5.1 Escribir las pruebas de API y verificar que fallan:
  - registro multipart → 201, documento guardado;
  - CA-30.2 → 409 con `universidadExistenteId`;
  - CA-30.3 → 422; FA-2 → 400; archivo no PDF → 400;
  - FA-3 renovar → 201; FA-4 agregar → 201 y retirar → 204;
  - datos bancarios: solicitud 202 y confirmación 204 o 422;
  - rutas del Área 1 (vigentes, carreras, 404) con rol `Integracion`;
  - Coordinador → 403; sin 2FA → 403.
- [x] 5.2 Implementar `UniversidadesAliadasController`, `ConveniosController`, la política `ConveniosParaIntegracion` y el mapeo de errores (decisión 9) hasta verde.
- [x] 5.3 Agregar a `ApiDePrueba` un ayudante para registrar universidades y usarlo en las pruebas de API de la HU-27, que ya no tienen catálogo simulado.
- [x] 5.4 Agregar `PROGRAMAS_CLAVE_CIFRADO` y `FIREBASE_STORAGE_BUCKET` a `.env.example` y al bloque `programas` del compose.

## 6. Verificación de la HU

- [x] 6.1 Recorrer los escenarios de `specs/programas-y-fondos/spec.md` y comprobar que cada uno tiene su prueba. Todas las suites en verde y sin advertencias.
- [x] 6.2 Medir la cobertura de Dominio y Aplicación de la HU (≥ 90 % de líneas y ramas).
- [x] 6.3 Levantar el compose con la HU-30. *Comprobado: arranca, la migración crea las 4 tablas, Hangfire registra `programas-vencer-convenios` y las rutas responden 401 sin token. El registro de punta a punta con un token real espera el realm del Área 7; el flujo completo lo cubren las pruebas de API con la validación JWT de producción.*
- [x] 6.4 Revisión manual de la estructura del change (el CLI de OpenSpec no está instalado).

## Workflow follow-up
- Un solo commit en `feature/hu30-universidad-aliada` y PR hacia `develop`.
- Avisar al Área 1 del prefijo en `AREA3_PROGRAMAS_URL` y de las rutas `convenios/...`.
- Pedir al Área 7 el contrato de OTP y al responsable de Firebase el bucket de documentos.
