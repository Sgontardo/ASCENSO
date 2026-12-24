# Demo local de Desembolsos y Gestión de Becas

## Ensayo sin datos locales

Desde la raíz, con .NET 8, PowerShell 7 y Docker en ejecución, use:

```powershell
./deploy/demo/sembrar-areas4-5-demo.ps1 -Aislado
```

El ensayo crea PostgreSQL 16 desechable, aplica las migraciones de ambas áreas, genera claves temporales y carga dos veces. Comprueba los agregados financieros, el descifrado, las cuotas, la candidatura a aviso HU-46, la certificación HU-47 y la cronología HU-61. Usa identidades sintéticas y destruye el entorno al salir. La herramienta independiente no forma parte de las soluciones.

## Preparar una demostración persistente

Utilice exclusivamente una instalación local de demo. La opción `-DemoLocal` conecta a 127.0.0.1 por el puerto publicado de PostgreSQL. Requiere las bases migradas `ascenso_identidad`, `ascenso_seguimiento` y `ascenso_desembolsos`.

1. Prepare las identidades con [la semilla de Área 7](../keycloak/sembrar-area7-demo.ps1). La herramienta lee los UUID sincronizados de las cuentas becario.demo y coordinador.demo. Para consultar los atributos becarioId e identificacion se requieren KEYCLOAK_URL de loopback, KEYCLOAK_ADMIN_USER y KEYCLOAK_ADMIN_PASSWORD. Gestión identifica al titular por sub y Desembolsos por becarioId. El primer programa de KEYCLOAK_DEMO_PROGRAMAS debe estar asignado al coordinador. Debe existir un único periodo Actual en Administración.
2. Comparta con la herramienta el directorio de claves ya inicializado por Desembolsos. Si la ruta del contenedor no coincide con la del host, pase `-RutaClaves` con la ruta local del mismo volumen. Si las claves usan certificado, la ruta del certificado y su contraseña deben estar disponibles en el proceso.
3. Revise el entorno antes de confirmar la carga. La herramienta lee POSTGRES_PORT, POSTGRES_USER, POSTGRES_PASSWORD y la configuración de claves desde el archivo indicado por `-RutaDelEnv` (por defecto el de la raíz) o las variables del proceso. `-WhatIf` muestra la operación sin conectar.

```powershell
./deploy/demo/sembrar-areas4-5-demo.ps1 -DemoLocal -WhatIf
./deploy/demo/sembrar-areas4-5-demo.ps1 -DemoLocal
./deploy/demo/verificaciones/verificar-areas4-5-demo.ps1
```

El verificador acepta las mismas rutas de entorno y claves. Ejecútelo antes de cambiar el estado de las becas. La carga rechaza una cuenta bancaria distinta, preserva las operaciones posteriores y no restablece escenarios modificados. Usa IDs reservados con prefijo `45de0000`, una transacción por base y confirma Gestión primero. Si falla la segunda confirmación, repita con el mismo periodo y fechas de revisión. No se borran registros.

## Recorrido

- Entre con becario.demo. Seleccione la beca terminada en 100 para consultar dos pagos de 100 USD, una falla, una devolución y dos cuotas programadas. La cuenta ficticia termina en 4501.
- En la beca terminada en 200 consulte el historial de otorgamiento, activación y suspensión. La cuota queda detenida. El trabajo normal de HU-46 genera el aviso de revisión vencida. La carga no publica mensajes ni fuerza notificaciones.
- Con coordinador.demo, verifique el periodo vigente y use el origen **Constancia** con referencia **DEMO-HU47-4501** para reactivar. La evidencia sintética corresponde a matrícula inscrita. El calendario de Área 7 y la autorización del coordinador deben estar disponibles. La propagación financiera depende de los servicios de eventos configurados.
- La fecha cero de las cuotas es la fecha de carga de Caracas. El [libro de Excel](excel/ASCENSO-Demo-Areas-4-y-5.xlsx) sirve de guía. Para regenerarlo con Python y openpyxl 3.1 ejecute `python deploy/demo/excel/generar.py`. El libro y el ejecutable leen [las cuotas comunes](datos/areas4-5-demo.json). Los identificadores de cuentas se resuelven al ejecutar.

Véanse también los [ensayos integrados de HU-45](hu45/README.md).
