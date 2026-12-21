## ADDED Requirements

### Requirement: Entrega de notificaciones por canal SMS cuando el programa lo activa

The system MUST create and dispatch an additional SMS delivery alongside email and platform notifications when the notification's program is enabled via `NOTIFICACIONES_PROGRAMAS_CON_SMS` or `Notificaciones:ProgramasConSms`, validating the phone number at send time so missing phones do not drop the platform notification or email.

#### Scenario: Entrega por correo y SMS para un programa con SMS habilitado
- **WHEN** se genera una notificación para un programa incluido en `NOTIFICACIONES_PROGRAMAS_CON_SMS` y el destinatario tiene correo y teléfono válidos
- **THEN** se crean las entregas de `Correo` y `Sms`, ambos canales se despachan correctamente y la notificación permanece visible en la plataforma (HU-62 FA-3)

#### Scenario: Envío SMS por webhook HTTP o respaldo en log sin credenciales
- **WHEN** `SMS_WEBHOOK_URL` está configurada
- **THEN** `CanalSmsHttp` envía una petición `POST` JSON `{ telefono, mensaje }` (con `Authorization: Bearer {SMS_API_KEY}` si existe clave); cuando `SMS_WEBHOOK_URL` está vacía, `CanalSmsEnLog` registra la simulación sin exponer datos sensibles ni el número completo

#### Scenario: Falla de SMS por destinatario sin teléfono sin perder plataforma ni correo
- **WHEN** una notificación de un programa con SMS habilitado se intenta enviar a un destinatario con `Telefono` nulo o inválido
- **THEN** la creación conserva la entrega `Sms` (compatibilidad con el dominio), `CanalDeSms` falla con `Integracion.SmsSinTelefono` siguiendo la política de reintentos y la notificación de plataforma y el correo continúan operando normalmente
