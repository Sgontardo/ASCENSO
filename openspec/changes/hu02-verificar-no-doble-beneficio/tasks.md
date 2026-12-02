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
- [ ] 6.4 Conectar el lector real de ciclos al integrar HU-03 y la marca de acumulación al integrar HU-05.

- [ ] Acordar los estados y la simultaneidad con las Áreas 3 y 5 y agregar un escenario de coberturas completas sin vigencia concurrente.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu02-verificar-no-doble-beneficio` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu02-verificar-no-doble-beneficio --yes`.
