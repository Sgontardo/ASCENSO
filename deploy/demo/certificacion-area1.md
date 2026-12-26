# Certificación del Área 1: Postulación y Documentación

Responsable: `violetiica`. Alcance: HU-01 a HU-13 y RF-01 a RF-05. Referencia: auditoría del 26-12-2026, página 10. Esta guía complementa el libro maestro; no representa resultados de ejecución.

## Preparación local

1. Use una instalación local de demo. No borre volúmenes ni datos de trabajo. La semilla revisada alinea `becario.demo` (V-20000001) con el historial de becas de Programas y configura el programa de demostración sin acumulación. La semilla no sobrescribe registros previos: si el verificador detecta diferencias, acuerde con el equipo una instalación nueva de demo.
2. En `.env`, establezca `Postulaciones__UsarAdaptadoresSimulados=false`, incluso si el archivo se creó antes de esta corrección. Configure las credenciales M2M de Programas y Administración según [Keycloak](../keycloak/README.md). No incluya secretos en capturas o en Git.
3. Si no hay Firebase, `Postulaciones__UsarAlmacenEnMemoria=true` permite cargar temporalmente documentos en Development sin simular convenios, historial o autorización. Los archivos se pierden al reiniciar; esto no acredita Firebase real. Para certificar Firebase configure sus credenciales y desactive el respaldo en memoria.
4. Desde la raíz, inicie Docker Desktop y ejecute:

   ```powershell
   docker compose up -d --build
   docker compose exec postulacion printenv Postulaciones__UsarAdaptadoresSimulados
   docker compose ps
   $env:KEYCLOAK_DEMO_PROGRAMAS = '8a2c5d10-3b4e-4f61-8c70-00000000c0a1'
   # Defina KEYCLOAK_DEMO_CONTRASENA de forma privada antes de sembrar.
   ./deploy/demo/preparar-entorno-demo.ps1
   # Recrear para cargar el secreto M2M escrito por el aprovisionador en .env.
   docker compose up -d --force-recreate postulacion evaluacion
   ./deploy/keycloak/verificar-aprovisionamiento.ps1
   ./deploy/demo/preparar-entorno-demo.ps1 -SoloVerificar
   ```

   Acceda a `http://localhost:3000` con las cuentas demo. Si falla una consulta real (por ejemplo, 503), corrija las dependencias o credenciales en vez de reactivar simulados para dar el caso por aprobado.

## HU-02: verificación crítica

- Con `postulante.demo@ascenso.test` (V-26111222, sin beca), consulte el ciclo abierto `123d0000-0000-4000-8000-000000000200`. La verificación de doble beneficio debe permitir continuar.
- Con `becario.demo@ascenso.test` (V-20000001), compruebe que el perfil coincide con la beca activa de Programas `123d0000-0000-4000-8000-000000000533`, mismo periodo y cobertura parcial. Consulte GET `/ciclos/{cicloId}/verificacion-doble-beneficio`: debe rechazar por `DobleBeneficio.Bloqueado`, regla A, porque el programa no permite acumulación. Capture el resultado real, ocultando JWT y secretos en Network.
- La consulta GET no escribe bitácora. Para probar el POST y demostrar el registro `PostulacionBloqueadaPorDobleBeneficio`, coordine un ciclo abierto de otro programa vigente sin acumulación, en el mismo periodo y con universidad/carrera elegibles, en el que ambas cuentas no tengan una postulación previa. El ciclo sembrado ya contiene postulaciones de ambas cuentas y el POST puede rechazar por duplicidad antes de evaluar doble beneficio.
- Pruebe el inicio permitido sin beca y el intento bloqueado del becario. Regla B, acumulación permitida y otros estados de beca requieren escenarios adicionales; una sola captura no certifica todas las variantes.

## Recorrido de certificación

| HU | Qué ejecutar / evidenciar | Resultado esperado |
|---|---|---|
| 01 | Mi perfil, catálogo real Universidad Aliada Demo / Ingeniería Informática, guardar y reabrir | Perfil persiste; ID único y mínimos válidos |
| 02 | Comparar cuentas con y sin beca; ejecutar POST en ciclo nuevo sin postulaciones previas | Permite sin beca; bloquea regla A con beca vigente; bitácora |
| 03 | Coordinador publica ciclo de ensayo | Ciclo publicado; fechas, cupo y permisos validados |
| 04 | Convocatorias sin sesión y detalle | Solo abiertas, sin información privada |
| 05 | Borrador 300: enviar sin obligatorios, luego completar y enviar | Rechazo inicial; Recibida, número y copia al enviar |
| 06 | Cargar PDF sintético, reemplazar, probar formato/tamaño inválido | Versiones y progreso; archivos inválidos rechazados; Firebase si configurado |
| 07 | Cierre de ciclo de ensayo, observar Hangfire y reintento autorizado | Recibida pasa a EnVerificacion; borradores sin efecto; no duplica eventos |
| 08 | Coordinador revisa documento vigente, aprueba y rechaza con motivo | Estado, actor, fecha, motivo y aviso |
| 09 | Titular subsana un documento rechazado dentro del plazo | Nueva versión Cargado y anterior con motivo conservado |
| 10 | Vencimiento de subsanación y trabajo de completitud | EnEvaluacion con obligatorios aprobados; NoElegible si faltan |
| 11 | Coordinador anula NoElegible justificadamente antes del ranking | Reabre o admite; registra auditoría; ranking emitido impide anular |
| 12 | Titular consulta su seguimiento y prueba un identificador ajeno | Solo lo propio, sin puntuaciones ni evaluadores |
| 13 | Retirar otra postulación propia Recibida o EnVerificacion | Retirada terminal y notificación; rechaza si ya está EnEvaluacion |

Las postulaciones sembradas 301 y 302 tienen cuentas sintéticas; no se deben probar operaciones privadas sobre ellas con `postulante.demo`. Use el borrador 300 una vez enviado, u otro caso creado por la cuenta real. Para probar HU-07/10, cree ciclos de ensayo próximos a vencer, sin modificar el ciclo principal compartido. Coordine los cierres, retiros y anulaciones para preservar los casos de otros integrantes.

## Seguridad y defensa individual

Pruebe una ruta protegida sin sesión (401), con un rol no permitido (403) y con un ID documental ajeno (404 cuando el rol sí está autorizado pero el expediente no pertenece a su alcance). Muestre la política del controlador, el filtro de titularidad y la razón del rechazo. Complete también los casos del Área 1 de `Casos_Seguridad_401_403`.

```powershell
dotnet test src/Postulaciones/Ascenso.Postulaciones.sln
```

Registre cada evidencia en el libro maestro con ID, cuenta/rol, fecha, acción y resultado observado. Una prueba que no se ejecutó queda pendiente; un test automatizado no sustituye una certificación en vivo. El generador de Excel se actualizó para HU-01/HU-02; regenere una copia antes de empezar la certificación, nunca sobre un libro con resultados registrados.

## ETL de Excel (tarea compartida)

Confirme con el profesor si la carga inicial es obligatoria y solicite el archivo o esquema de origen. El libro de certificación no es el Excel de carga de datos. No se ha supuesto un esquema de importación ni se han cargado datos reales.
