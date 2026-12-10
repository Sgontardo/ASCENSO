# Tasks: HU-12 Consultar el estado de mi postulación

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/08-agregado-postulacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Documentar `PoliticaDeProximaAccion` (RD-135) en `12-servicios-fabricas-y-repositorios.md`.
- [x] 1.2 Documentar los eventos que llegan de las Áreas 2 y 3 en `03-bounded-context-y-context-map.md` y `13-eventos-de-dominio.md`.

## 2. Dominio

- [x] 2.1 Cubrir `PoliticaDeProximaAccion` (CA-12.3, RD-135) y `EstadoVisible` (CA-12.2).
- [x] 2.2 Cubrir `Rechazar` y `Otorgar` desde En evaluación.
- [x] 2.3 Implementar y verificar las pruebas de dominio.

## 3. Aplicación e infraestructura

- [x] 3.1 Cubrir la lista, el historial, la propiedad del expediente, el borrador y el enlace de la oferta.
- [x] 3.2 Cubrir los consumidores con eventos repetidos y fuera de estado.
- [x] 3.3 Implementar las consultas y el consumidor transaccional.

## 4. API y frontend

- [x] 4.1 Endpoints de la decisión 4 y cobertura de confidencialidad (CA-12.4).
- [x] 4.2 Pantallas Mis postulaciones y detalle con etapas, documentos y próxima acción.

## 5. Verificación de la HU

- [x] 5.1 Verificar las reglas y los escenarios de acceso, historial, documentos, acciones y resultados.
- [x] 5.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 5.3 Ejecutar `openspec validate hu12-consultar-estado-postulacion --strict`.

- [x] Cubrir los sobres vigentes de Programas y Evaluación, el acceso por cuenta y perfil y la desaparición de acciones después del cambio de estado o del vencimiento.
- [x] Verificar el cliente autorizado y el rechazo de un cliente ajeno con un proveedor OIDC simulado. En PostgreSQL de prueba, verificar la recepción idempotente de los resultados de Evaluación y Programas.
- Validación de despliegue diferida para Postulaciones, Evaluación y Programas. Repetir el envío de resultados con las cuentas de servicio del entorno compartido.

## Workflow follow-up

- [x] Integrar `feature/hu12-consultar-estado-postulacion` en `develop` (PR #134).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu12-consultar-estado-postulacion`.
