# Realm de Keycloak

Aquí va el realm `ascenso` exportado por el Área 7 (`realm-ascenso.json`): roles por tipo de usuario, un cliente confidencial por microservicio, un cliente público para el frontend (PKCE), 2FA obligatoria para el personal y usuarios de prueba.

`docker compose up` lo importa al arrancar Keycloak (`--import-realm`). Si la carpeta no tiene realm, Keycloak arranca solo con el realm `master`.

- El realm **no debe traer secretos reales**: los secretos de los clientes se generan en cada entorno y van en `.env`.
- Para exportarlo desde un Keycloak en marcha: `docker compose exec keycloak /opt/keycloak/bin/kc.sh export --dir /tmp/export --realm ascenso` y copiar el archivo a esta carpeta.
