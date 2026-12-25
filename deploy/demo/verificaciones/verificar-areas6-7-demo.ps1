[CmdletBinding()]
param(
    [string]$RutaDelEnv = "$PSScriptRoot/../../../.env"
)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/../sembrar-areas6-7-demo.ps1" -DemoLocal -Verificar -RutaDelEnv $RutaDelEnv
if ($LASTEXITCODE) { throw 'La verificación de áreas 6 y 7 falló.' }
