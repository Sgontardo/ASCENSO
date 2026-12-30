[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][switch]$DemoLocal,
    [ValidateRange(1,99)][int]$Lote = 1,
    [string]$RutaDelEnv = "$PSScriptRoot/../../.env",
    [string]$Contenedor = 'ascenso-postgres',
    [switch]$Verificar
)
$ErrorActionPreference = 'Stop'
if (!$DemoLocal) { throw 'Solo se admite el entorno de demo local.' }
$valores = @{}
foreach ($linea in Get-Content -LiteralPath $RutaDelEnv -Encoding UTF8) {
    if ($linea -match '^\s*([A-Za-z0-9_]+)\s*=\s*(.*)\s*$') {
        $valores[$Matches[1]] = $Matches[2].Trim().Trim('"')
    }
}
function Valor($clave, $defecto = '') {
    $v = [Environment]::GetEnvironmentVariable($clave)
    if ($v) { return $v }
    if ($valores[$clave]) { return $valores[$clave] }
    return $defecto
}
$url = (Valor 'KEYCLOAK_URL' 'http://localhost:8080').TrimEnd('/')
$uri = [uri]$url
if (!$uri.IsLoopback -or $uri.Scheme -notin @('http','https')) { throw 'Keycloak debe estar en loopback.' }
if (!$PSCmdlet.ShouldProcess("Cuentas QA del lote $Lote", $(if ($Verificar) {'Verificar'} else {'Crear solo si faltan'}))) { return }
$admin = Valor 'KEYCLOAK_ADMIN_USER'
$claveAdmin = Valor 'KEYCLOAK_ADMIN_PASSWORD'
if (!$admin -or !$claveAdmin) { throw 'Faltan las credenciales de administración local de Keycloak.' }
try {
    $token = (Invoke-RestMethod -Method Post -Uri "$url/realms/master/protocol/openid-connect/token" -Body @{
        grant_type='password'; client_id='admin-cli'; username=$admin; password=$claveAdmin
    }).access_token
} catch { throw 'No se pudo autenticar con Keycloak local.' }
$headers = @{ Authorization = "Bearer $token" }
$base = "$url/admin/realms/ascenso"
function Buscar($correo) {
    $r = Invoke-RestMethod -Uri "$base/users?username=$([uri]::EscapeDataString($correo))&exact=true" -Headers $headers
    return @($r | Where-Object { $_.username -eq $correo } | Select-Object -First 1)[0]
}
$rol = Invoke-RestMethod -Uri "$base/roles/Postulante" -Headers $headers
$pass = $null
$pgUsuario = Valor 'POSTGRES_USER' 'postgres'
foreach ($sufijo in @('perfil','ajeno')) {
    $correo = ('qa.a1.l{0:D2}.{1}@ascenso.test' -f $Lote,$sufijo)
    $u = Buscar $correo
    if (!$u) {
        if ($Verificar) { throw "Falta $correo en Keycloak." }
        if (!$pass) {
            $pass = Valor 'KEYCLOAK_DEMO_CONTRASENA'
            if (!$pass) {
                $segura = Read-Host 'Contraseña para las nuevas cuentas QA (no cambia las existentes)' -AsSecureString
                $pass = [System.Net.NetworkCredential]::new('', $segura).Password
            }
            if (!$pass) { throw 'Debe indicar una contraseña de prueba.' }
        }
        # Keycloak acepta el alta y la credencial mediante endpoints separados; nunca cambiar una credencial existente.
        $body = @{
            username=$correo; email=$correo; firstName='QA'; lastName="Lote $Lote $sufijo";
            enabled=$true; emailVerified=$true; requiredActions=@();
        } | ConvertTo-Json -Depth 6
        try { Invoke-RestMethod -Method Post -Uri "$base/users" -Headers $headers -ContentType 'application/json' -Body $body | Out-Null }
        catch { throw "No se pudo crear $correo; revise Keycloak local." }
        $u = Buscar $correo
        if (!$u) { throw "No se encontró $correo tras crearlo." }
    }
    if ($u.email -ne $correo -or !$u.enabled -or !$u.emailVerified) { throw "La cuenta $correo cambió de estado; no se modificó." }
    $id = [guid]$u.id
    $credenciales = @(Invoke-RestMethod -Uri "$base/users/$id/credentials" -Headers $headers)
    if ($credenciales.Count -eq 0) {
        if ($Verificar) { throw "Falta la credencial de $correo." }
        if (!$pass) {
            $pass = Valor 'KEYCLOAK_DEMO_CONTRASENA'
            if (!$pass) {
                $segura = Read-Host 'Contraseña de las cuentas QA sin credencial' -AsSecureString
                $pass = [System.Net.NetworkCredential]::new('', $segura).Password
            }
            if (!$pass) { throw 'Debe indicar una contraseña de prueba.' }
        }
        $credencial = @{type='password';value=$pass;temporary=$false} | ConvertTo-Json -Compress
        try { Invoke-RestMethod -Method Put -Uri "$base/users/$id/reset-password" -Headers $headers -ContentType 'application/json' -Body $credencial | Out-Null }
        catch { throw "No se pudo configurar la credencial de $correo." }
    }
    $roles = Invoke-RestMethod -Uri "$base/users/$id/role-mappings/realm" -Headers $headers
    if ($rol.name -notin @($roles | ForEach-Object {$_.name})) {
        if ($Verificar) { throw "Falta el rol Postulante de $correo." }
        $json = ConvertTo-Json -InputObject @(@{id=$rol.id;name=$rol.name}) -Depth 3 -Compress
        Invoke-RestMethod -Method Post -Uri "$base/users/$id/role-mappings/realm" -Headers $headers -ContentType 'application/json' -Body $json | Out-Null
    }
    # Solo se interpolan identificadores parseados y nombres generados por el script.
    $sql = if ($Verificar) { '' } else {
        "INSERT INTO administracion.cuenta (id,correo,nombre,estado,es_becario,creada_en,acepto_tratamiento_de_datos_en,verificada_en) VALUES ('$id','$correo','QA Lote $Lote $sufijo','Activa',false,now(),now(),now()) ON CONFLICT (id) DO NOTHING;"
    }
    $sql += " SELECT count(*) FROM administracion.cuenta WHERE id='$id' AND correo='$correo' AND estado='Activa' AND NOT es_becario;"
    $r = $sql | docker exec -i $Contenedor psql -v ON_ERROR_STOP=1 -q -t -A -U $pgUsuario -d ascenso_identidad
    if ($LASTEXITCODE -or ($r | Select-Object -Last 1).Trim() -ne '1') { throw "Cuenta no sincronizada: $correo." }
    Write-Host "Cuenta QA activa: $correo (el script no crea perfil ni altera uno existente)."
}
$pass = $null
