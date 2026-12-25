## ADDED Requirements

### Requirement: Alineación de roles del portal con Keycloak sin rol fantasma Auditor

`RolAscenso`, `ROLES_CONOCIDOS`, `ROLES_DEL_PERSONAL`, `ETIQUETAS_ROL`, `USUARIOS_DE_PRUEBA` y `NAVEGACION` en `src/Web` MUST limitarse a los 6 roles humanos oficiales de Keycloak (`Postulante`, `Becario`, `Coordinador`, `MiembroDelComite`, `Direccion`, `AdministradorFinanciero`), excluyendo el rol `"Auditor"`.

#### Scenario: Ausencia total de Auditor en configuración y menú

- **WHEN** se inspeccionan `RolAscenso`, `USUARIOS_DE_PRUEBA`, `NAVEGACION`, `ROLES_DEL_PERSONAL` y `ETIQUETAS_ROL`
- **THEN** no existe `"Auditor"` ni `prueba-auditor`, y la entrada `comunicaciones` queda restringida a `["Direccion"]`

#### Scenario: Descarte de roles desconocidos en PKCE

- **WHEN** un JWT de Keycloak incluye `"Auditor"` u otro rol ajeno al catálogo oficial en `realm_access.roles`
- **THEN** `keycloakPkce` ignora ese rol y conserva únicamente los roles oficiales válidos

### Requirement: Dependencias completas del contenedor web en Docker Compose

El servicio `web` en `docker-compose.yml` MUST recibir `NEXT_PUBLIC_ADMINISTRACION_API_URL` en `build.args` y declarar `comunicaciones`, `reporteria` y `administracion` en `depends_on`, manteniendo la validez de `docker compose config --quiet`.

#### Scenario: Configuración válida del servicio web en Compose

- **WHEN** se ejecuta `docker compose config --quiet` y se revisa el bloque `services.web`
- **THEN** `build.args` define `NEXT_PUBLIC_ADMINISTRACION_API_URL` con respaldo `http://localhost:${ADMINISTRACION_PORT:-5007}` y `depends_on` incluye `comunicaciones`, `reporteria` y `administracion`
