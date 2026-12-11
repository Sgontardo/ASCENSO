# Tasks: HU-10 Verificar automáticamente la completitud documental

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/09-procesos-programados-y-verificacion-documental.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `09-procesos-programados-y-verificacion-documental.md` con la fecha propia (RD-130), el resumen único (RD-131) y `CompletitudDelCicloResuelta`.
- [x] 1.2 Documentar el contrato con el Área 2 en `03-bounded-context-y-context-map.md`.

## 2. Dominio

- [x] 2.1 Cubrir `PoliticaCompletitudDocumental` e ignorar los opcionales al resolver (CA-10.1, CA-10.2, CA-10.3, FA-2).
- [x] 2.2 Cubrir `Postulacion.ResolverCompletitud` y el vencimiento de la fecha propia (CA-10.6, CA-10.7, FA-3, RD-130).
- [x] 2.3 Implementar y verificar las pruebas de dominio.

## 3. Aplicación

- [x] 3.1 Cubrir la reanudación de `ResolverCompletitud` y el resumen del ciclo (FA-4, RD-131).
- [x] 3.2 Cubrir las consultas del Área 2 (CA-10.5, expediente 404).
- [x] 3.3 Implementar y verificar las pruebas de integración.

## 4. Infraestructura

- [x] 4.1 Migración de las columnas e índices de la decisión de migración.
- [x] 4.2 Trabajo de Hangfire `ResolverCompletitudVencida`; prueba de doble ejecución sin duplicados.
- [x] 4.3 Prueba de contrato con el adaptador del Área 2 (`src/Evaluacion`) para la lista y el expediente.

## 5. API y autorización

- [x] 5.1 Endpoints para la cuenta de Evaluación con rol `ServicioInterno`. Un token de usuario u otro cliente recibe 403.
- [x] 5.2 Pruebas de API: expediente de No elegible responde 404.

## 6. Verificación de la HU

- [x] 6.1 Verificar las reglas, las transiciones, la vista del motivo y la generación de eventos.
- [x] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 6.3 Ejecutar `openspec validate hu10-verificar-completitud-documental --strict`.

- [x] Verificar la reanudación tras un cierre demorado y después de resolver parte del lote.
- [x] Verificar en Comunicaciones los avisos de ambos resultados, los documentos sin revisar y el resumen por ciclo con el directorio y el correo simulados.

## Workflow follow-up

- [x] Integrar `feature/hu10-verificar-completitud-documental` en `develop` (PR #132).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu10-verificar-completitud-documental`.
- Validación de despliegue diferida para Postulaciones y Comunicaciones. Configurar el destino de eventos y el directorio de destinatarios del entorno, y confirmar la entrega por SMTP. Las pruebas de cierre usan un directorio y un proveedor de correo simulados.
