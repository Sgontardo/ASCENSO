# Demo local de ASCENSO

## Flujo unificado de todas las áreas

Desde la raíz del repositorio, con .NET 8, PowerShell 7, Docker en ejecución y las bases migradas, ejecute el orquestador:

```powershell
./deploy/demo/preparar-entorno-demo.ps1 -WhatIf
./deploy/demo/preparar-entorno-demo.ps1
./deploy/demo/preparar-entorno-demo.ps1 -SoloVerificar
```

Use exclusivamente una instalación local de demo. El orquestador lee la configuración de `.env` (o del archivo indicado con `-RutaDelEnv`); nunca copie secretos al repositorio. Antes de ejecutar el aprovisionamiento de Keycloak, defina en el proceso las variables `KEYCLOAK_DEMO_CONTRASENA` y `KEYCLOAK_DEMO_PROGRAMAS` (por ejemplo, el programa demo `8a2c5d10-3b4e-4f61-8c70-00000000c0a1`). No se imprimen contraseñas, tokens ni secretos.

`preparar-entorno-demo.ps1` encadena estos pasos:

1. Aprovisiona Keycloak demo (realm `ascenso`, clientes de servicio y usuarios demo).
2. Siembra en `ascenso_identidad` los usuarios del personal y las cuentas demo del Área 7 (idempotente, sincronizados desde Keycloak).
3. Asegura el calendario académico (periodo `Actual` y `Futuro`) con la semilla de Áreas 6 y 7.
4. Siembra Áreas 1, 2 y 3 (`Beca Ascenso Demo 2026`, ciclo `2026-2`, Universidad Aliada Demo, postulaciones y evaluaciones).
5. Siembra Áreas 4 y 5 (desembolsos y gestión de becas) usando la ruta de claves compartida.
6. Siembra Áreas 6 y 7 (Comunicaciones y Reportería).
7. Ejecuta los verificadores de Áreas 1-3, 4-5 y 6-7.

Flags disponibles:

| Flag | Efecto |
|---|---|
| `-WhatIf` | Muestra los pasos y scripts que se ejecutarían sin conectar ni modificar datos (`SupportsShouldProcess`). |
| `-SoloVerificar` | Omite todas las siembras y ejecuta únicamente los verificadores. Puede combinarse con `-OmitirAreas45` si no se dispone de las claves de Desembolsos. |
| `-OmitirKeycloak` | Omite el aprovisionamiento de Keycloak (realm, clientes y usuarios); asume que ya existe y continúa con la semilla del Área 7 y las demás áreas. |
| `-OmitirAreas45` | Omite la siembra y la verificación de Áreas 4 y 5; no requiere claves de Desembolsos. |
| `-RutaClaves` | Ruta local del directorio de claves ya inicializado por Desembolsos; se pasa a la siembra y verificación de Áreas 4 y 5. |
| `-RutaDelEnv` | Ruta de un `.env` distinto al de la raíz; se propaga a todos los scripts. |

Ejemplos de uso combinado:

```powershell
# Vista previa de todo el flujo sin tocar bases
./deploy/demo/preparar-entorno-demo.ps1 -WhatIf

# Entorno ya aprovisionado en Keycloak y claves en una ruta local concreta
./deploy/demo/preparar-entorno-demo.ps1 -OmitirKeycloak -RutaClaves C:\claves\desembolsos

# Solo verificar Áreas 1-3 y 6-7
./deploy/demo/preparar-entorno-demo.ps1 -SoloVerificar -OmitirAreas45
```

## Scripts individuales y pruebas aisladas

Cada área puede prepararse o verificarse por separado. Los scripts de siembra persistente exigen `-DemoLocal` para evitar ejecuciones accidentales; `-Aislado` ejecuta una prueba desechable con PostgreSQL 16 (Testcontainers) y destruye el entorno al salir.

| Script | Uso | Flags principales | Verificador |
|---|---|---|---|
| [`../keycloak/sembrar-area7-demo.ps1`](../keycloak/sembrar-area7-demo.ps1) | Sincroniza en `ascenso_identidad` los 5 usuarios del personal y las 2 cuentas demo con los UUID de Keycloak. Es idempotente y no imprime secretos. | `-RutaDelEnv`, `-Contenedor` | [`../keycloak/verificar-aprovisionamiento.ps1`](../keycloak/verificar-aprovisionamiento.ps1) verifica el realm y los usuarios aprovisionados; la coherencia de identidades se comprueba con los verificadores de las áreas. |
| [`sembrar-areas1-2-3-demo.ps1`](sembrar-areas1-2-3-demo.ps1) | Siembra Programa `Beca Ascenso Demo 2026`, universidad/donante, ciclo `2026-2`, postulaciones, comité, rúbrica, evaluaciones, ranking y lista de espera. | `-DemoLocal`, `-Aislado`, `-Verificar`, `-RepararVistaProgramas`, `-RutaDelEnv`, `-WhatIf` | [`verificaciones/verificar-areas1-2-3-demo.ps1`](verificaciones/verificar-areas1-2-3-demo.ps1) |
| [`sembrar-areas4-5-demo.ps1`](sembrar-areas4-5-demo.ps1) | Siembra datos de pago, calendarios, 9 cuotas, becas activa (`0100`), suspendida (`0200`) y cancelable para `E2E-02` (`0300`), revisión vencida y constancia `DEMO-HU47-4501`; requiere claves de Desembolsos. | `-DemoLocal`, `-Aislado`, `-Verificar`, `-RutaClaves`, `-RutaDelEnv`, `-WhatIf` | [`verificaciones/verificar-areas4-5-demo.ps1`](verificaciones/verificar-areas4-5-demo.ps1) |
| [`sembrar-areas6-7-demo.ps1`](sembrar-areas6-7-demo.ps1) | Siembra calendario (`2026-2` Actual, `2027-1` Futuro), notificaciones, consulta, política de comunicación, proyecciones de Reportería y bitácora. | `-DemoLocal`, `-Aislado`, `-SoloCalendario`, `-Verificar`, `-RutaDelEnv`, `-WhatIf` | [`verificaciones/verificar-areas6-7-demo.ps1`](verificaciones/verificar-areas6-7-demo.ps1) |

Pruebas aisladas disponibles (no requieren PostgreSQL local ni `.env` para las herramientas que parten de cero; sí requieren Docker con contenedores Linux y .NET 8):

```powershell
./deploy/demo/sembrar-areas1-2-3-demo.ps1 -Aislado
./deploy/demo/sembrar-areas4-5-demo.ps1 -Aislado
./deploy/demo/sembrar-areas6-7-demo.ps1 -Aislado
```

### Ensayo aislado de Áreas 4 y 5

El ensayo `sembrar-areas4-5-demo.ps1 -Aislado` crea PostgreSQL 16 desechable, aplica las migraciones de ambas áreas, genera claves temporales y carga dos veces. Comprueba los agregados financieros, el descifrado, las cuotas, la candidatura a aviso HU-46, la certificación HU-47 y la cronología HU-61. Usa identidades sintéticas y destruye el entorno al salir. La herramienta independiente no forma parte de las soluciones.

## Preparar una demostración persistente

Utilice exclusivamente una instalación local de demo. La opción `-DemoLocal` conecta a 127.0.0.1 por el puerto publicado de PostgreSQL. Para el flujo unificado se requieren las bases migradas del compose (identidad, postulación, evaluación, programas, desembolsos, seguimiento, comunicaciones y reportería).

1. Prepare las identidades con [la semilla de Área 7](../keycloak/sembrar-area7-demo.ps1). La herramienta lee los UUID sincronizados de las cuentas `becario.demo` y `coordinador.demo`. Para consultar los atributos `becarioId` e `identificacion` se requieren `KEYCLOAK_URL` de loopback, `KEYCLOAK_ADMIN_USER` y `KEYCLOAK_ADMIN_PASSWORD`. Gestión identifica al titular por `sub` y Desembolsos por `becarioId`. El primer programa de `KEYCLOAK_DEMO_PROGRAMAS` debe estar asignado al coordinador. Debe existir un único periodo `Actual` en Administración.
2. Comparta con la herramienta el directorio de claves ya inicializado por Desembolsos. Si la ruta del contenedor no coincide con la del host, pase `-RutaClaves` con la ruta local del mismo volumen. Si las claves usan certificado, la ruta del certificado y su contraseña deben estar disponibles en el proceso.
3. Revise el entorno antes de confirmar la carga. La herramienta lee `POSTGRES_PORT`, `POSTGRES_USER`, `POSTGRES_PASSWORD` y la configuración de claves desde el archivo indicado por `-RutaDelEnv` (por defecto el de la raíz) o las variables del proceso. `-WhatIf` muestra la operación sin conectar.

```powershell
./deploy/demo/sembrar-areas4-5-demo.ps1 -DemoLocal -WhatIf
./deploy/demo/sembrar-areas4-5-demo.ps1 -DemoLocal
./deploy/demo/verificaciones/verificar-areas4-5-demo.ps1
```

El verificador acepta las mismas rutas de entorno y claves. Ejecútelo antes de cambiar el estado de las becas. La carga rechaza una cuenta bancaria distinta, preserva las operaciones posteriores y no restablece escenarios modificados. Usa IDs reservados con prefijo `45de0000`, una transacción por base y confirma Gestión primero. Si falla la segunda confirmación, repita con el mismo periodo y fechas de revisión. No se borran registros.

## Recorrido

- Entre con `becario.demo`. Seleccione la beca terminada en `100` para consultar dos pagos de 100 USD, una falla, una devolución y dos cuotas programadas. La cuenta ficticia termina en `4501`.
- En la beca terminada en `200` consulte el historial de otorgamiento, activación y suspensión. La cuota queda detenida. El trabajo normal de HU-46 genera el aviso de revisión vencida. La carga no publica mensajes ni fuerza notificaciones.
- La beca terminada en `300` (`45de0000-0000-4000-8000-000000000300`, estado `Activa`) queda sembrada exclusivamente para demostrar revocación con OTP (`HU-48` / `E2E-02`) sin afectar las becas `100` ni `200`. Incluye una cuota `Pagado` (cuota 8, conservada tras revocar) y una cuota `Programado` (cuota 9, que pasa a `Cancelado`). Nota de coordinación: esta semilla cubre `ascenso_seguimiento` y `ascenso_desembolsos`; para observar también la liberación de cupo y presupuesto comprometido en `ascenso_programas`, coordinar la reserva asociada a `45de…0300` en la semilla del Área 3.
- Con `coordinador.demo`, verifique el periodo vigente y use el origen **Constancia** con referencia **DEMO-HU47-4501** para reactivar. La evidencia sintética corresponde a matrícula inscrita. El calendario de Área 7 y la autorización del coordinador deben estar disponibles. La propagación financiera depende de los servicios de eventos configurados.
- La fecha cero de las cuotas es la fecha de carga de Caracas. El [libro de Excel de Áreas 4 y 5](excel/ASCENSO-Demo-Areas-4-y-5.xlsx) sirve de guía. Para regenerarlo con Python y openpyxl 3.1 ejecute `python deploy/demo/excel/generar.py`. El libro y el ejecutable leen [las cuotas comunes](datos/areas4-5-demo.json). Los identificadores de cuentas se resuelven al ejecutar.

## Casos de demostración HU-02 (área 1)

La semilla de áreas 1-3 incluye `Beca Demo HU02 - Sin acumulacion`, un programa vigente independiente del principal, con cobertura parcial del 80 %, dos cupos y un ciclo abierto del periodo académico actual (ID `123d0000-0000-4000-8000-000000000904`). No es necesario publicar otro ciclo para probar estos casos. En una demo recién sembrada no hay postulaciones en esta convocatoria. Se conserva la beca activa del becario en el programa principal y el perfil del postulante sin beneficio.

1. Con `becario.demo@ascenso.test`, abra **Mis postulaciones → Ver convocatorias abiertas → Beca Demo HU02 - Sin acumulacion → Postular**. Debe bloquearse la nueva postulación por regla A (beca vigente en el mismo periodo, sin acumulación) y mostrar el motivo. No se debe crear una postulación.
2. Con `postulante.demo@ascenso.test`, repita el recorrido. Debe abrirse **Mi postulación**, en estado **No enviada** (`EnPreparacion`). No es necesario enviar la solicitud ni cargar documentos para esta comprobación.
3. Verifique que el intento bloqueado haya registrado `PostulacionBloqueadaPorDobleBeneficio` en `postulaciones.bitacora`. El campo `datos_json` debe contener `regla: A`, el ciclo, el programa y la beca causante. La consulta GET de verificación es de solo lectura y no genera dicho evento; el POST de inicio sí lo genera cuando se bloquea.

La siembra es idempotente: no reinicia los estados, no modifica las fechas de ciclos existentes y no elimina los borradores o entradas de bitácora de pruebas anteriores. Si el postulante tiene ya un borrador en ese ciclo, HU-05 recupera el existente; para repetir una creación desde cero use otro entorno de demo recién preparado o publique un nuevo ciclo en otro programa de prueba. Si la ventana de la convocatoria venció, el verificador lo informa; no se reabre automáticamente. Los casos con acumulación permitida, estados alternativos o dos coberturas completas (regla B) necesitan escenarios independientes.

## Libros de Excel

- **[ASCENSO-Certificacion-80-HU.xlsx](excel/ASCENSO-Certificacion-80-HU.xlsx)**: libro maestro de certificación con 6 hojas: `Resumen`, `Usuarios_y_Entorno`, `Certificacion_80_HU` (HU-01 a HU-80 con rutas, responsables, usuarios demo y resultado desplegable), `Casos_Seguridad_401_403` (escenarios por área y rutas internas M2M), `Flujos_Integracion_E2E` y `Controles`. Regénere este libro con Python y openpyxl 3.1 ejecutando:

  ```powershell
  python deploy/demo/excel/generar_certificacion.py
  ```

  El generador lee las historias completas, la matriz de roles/endpoints y los JSON de semilla; al finalizar recarga el `.xlsx` y valida hojas, 80 HU, casos de seguridad, usuarios demo, validaciones desplegables y fórmulas de control. Si `openpyxl` no está instalado globalmente, instálelo en un entorno virtual temporal fuera del repositorio.

- **[ASCENSO-Demo-Areas-4-y-5.xlsx](excel/ASCENSO-Demo-Areas-4-y-5.xlsx)**: guía de consulta de la demo de Desembolsos y Gestión de Becas (becas, cuotas, calendarios, suspensiones, seguimiento, hitos y validaciones). Se regenera con `python deploy/demo/excel/generar.py` y usa [las cuotas comunes](datos/areas4-5-demo.json) como fuente.

Véanse también los [ensayos integrados de HU-45](hu45/README.md).

## Certificación manual por lotes

`sembrar-certificacion.ps1 -DemoLocal -Integral -Lote 1` usa la demo base y agrega casos de certificación con identificadores por lote. Añade `-Verificar` para comprobar los vínculos en modo de solo lectura, o usa `-Aislado` para ejecutar las pruebas de las herramientas contra PostgreSQL desechable. Consulta la [guía de sembrado e integración](CERTIFICACION.md) y la [matriz HU01–HU80](MATRIZ-CERTIFICACION.md).
