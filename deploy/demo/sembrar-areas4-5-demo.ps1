[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$RutaDelEnv = "$PSScriptRoot/../../.env",
    [string]$RutaClaves,
    [switch]$Aislado,
    [switch]$Verificar,
    [switch]$DemoLocal
)
$ErrorActionPreference = 'Stop'
$proyecto = "$PSScriptRoot/herramientas/Ascenso.Demo.Areas45"
if (!$Aislado -and !$DemoLocal) { throw 'Indique -Aislado o confirme el entorno con -DemoLocal' }
if (!$PSCmdlet.ShouldProcess($proyecto, 'Ejecutar herramienta de demo')) { return }
$modo = if ($Aislado) { 'aislado' } elseif ($Verificar) { 'verificar' } else { 'sembrar' }
dotnet run --project $proyecto -- $modo ([IO.Path]::GetFullPath($RutaDelEnv)) "$RutaClaves"
if ($LASTEXITCODE) { throw 'No se pudo completar la demo de áreas 4 y 5.' }
