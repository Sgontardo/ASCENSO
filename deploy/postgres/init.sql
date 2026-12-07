-- ASCENSO · Base común (plan de implementación de microservicios, fase 1).
-- PostgreSQL ejecuta este script solo la primera vez que arranca con el volumen vacío.
-- Cada microservicio usa únicamente su propia base y nunca lee la de otro.
-- El usuario y la contraseña los define .env (POSTGRES_USER / POSTGRES_PASSWORD); aquí no hay secretos.

CREATE DATABASE ascenso_postulacion;     -- Área 1 · Postulación
CREATE DATABASE ascenso_evaluacion;      -- Área 2 · Evaluación
CREATE DATABASE ascenso_programas;       -- Área 3 · Programas, fondos y otorgamiento
CREATE DATABASE ascenso_desembolsos;     -- Área 4 · Desembolsos
CREATE DATABASE ascenso_seguimiento;     -- Área 5 · Seguimiento de becas
CREATE DATABASE ascenso_comunicaciones;  -- Área 6 · Comunicaciones
CREATE DATABASE ascenso_reporteria;      -- Área 6 · Reportería e indicadores + auditoría y cumplimiento
CREATE DATABASE ascenso_identidad;       -- Área 7 · Administración (identidad y acceso + calendario)

-- Base interna de Keycloak (usuarios, roles y sesiones del realm). No la usa ningún microservicio.
CREATE DATABASE keycloak;
