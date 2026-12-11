# Tasks: HU-02 Verificar el no doble beneficio al iniciar una postulación

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/10-consulta-de-becas-vigentes.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `10-consulta-de-becas-vigentes.md` con las reglas y la fuente del historial.
- [x] 1.2 Documentar RD-106 a RD-108 en `16-trazabilidad-reglas.md`.

## 2. Dominio

- [x] 2.1 Cubrir `PoliticaDobleBeneficio` con pruebas de dominio:
  - CA-02.1 sin becas; CA-02.5 Concluida y Revocada; CA-02.6 Suspendida;
  - CA-02.2 Regla A; otro periodo no bloquea por A;
  - CA-02.3 acumulación con beca indicada; CA-02.4 y RD-106 Regla B;
  - RD-108 ambas reglas informan B.
- [x] 2.2 Implementar y verificar la política.

## 3. Aplicación

- [x] 3.1 Probar bloqueo con bitácora, permiso sin bitácora y falla del puerto (RD-107).
- [x] 3.2 Implementar el servicio y la consulta `VerificarElegibilidadParaPostular`.

## 4. Infraestructura

- [x] 4.1 Adaptadores HTTP y simulados con las rutas protegidas de Programas y tres segundos de espera.
- [x] 4.2 Verificar el bloqueo en bitácora y el contrato HTTP con identificación en el cuerpo y token de servicio.

## 5. API y autorización

- [x] 5.1 Endpoint `GET /ciclos/{cicloId}/verificacion-doble-beneficio` con la política `Postulante`.
- [x] 5.2 Verificar 200, 422 con el mensaje de la HU y 503.

## 6. Verificación de la HU

- [x] 6.1 Verificar las reglas y los resultados de los escenarios de doble beneficio.
- [x] 6.2 Ejecutar la suite de Postulaciones y la prueba de contrato de Programas con Docker.
- [x] 6.3 Ejecutar `openspec validate hu02-verificar-no-doble-beneficio --strict`.
- [x] 6.4 Integrar el lector real de ciclos de HU-03 y la marca de acumulación de HU-05. Las pruebas de integración verifican el periodo y la ventana del ciclo persistido, y que la beca acumulada se conserva del borrador al envío.

- [x] 6.5 Cubrir el inicio con dos coberturas completas cuando la anterior ya no está vigente. La API crea el borrador sin acumulación si la beca anterior está Concluida o Revocada, y lo bloquea por la Regla B si sigue Activa aunque sea de otro periodo.
- [x] 6.6 Verificar RD-05 y RD-106 con el historial simulado, el contrato HTTP de Programas y las pruebas de transición del Área 5. Una beca completa concluida o revocada permite iniciar la postulación y una activa bloquea aunque pertenezca a otro periodo.
- [x] 6.7 Verificar el recorrido de los cambios de vigencia con las APIs reales de Programas y Postulaciones, PostgreSQL en Docker y el emisor del Área 5 simulado. Los eventos de activación, suspensión y reactivación mantienen el bloqueo de la Regla B; conclusión y revocación permiten continuar sin acumulación. Repetir el envío de cada evento comprueba su deduplicación.
- Validación de despliegue diferida para Gestión de Becas, Programas y Postulaciones. Repetir el recorrido con los emisores y las cuentas de servicio del entorno compartido habilitados.

## Workflow follow-up

- [x] Integrar el PR de `feature/hu02-verificar-no-doble-beneficio` hacia `develop` (PR #96).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu02-verificar-no-doble-beneficio`.
