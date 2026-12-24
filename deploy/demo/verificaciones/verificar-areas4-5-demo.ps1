param([string]$RutaDelEnv = "$PSScriptRoot/../../../.env", [string]$RutaClaves)
& "$PSScriptRoot/../sembrar-areas4-5-demo.ps1" -DemoLocal -Verificar -RutaDelEnv $RutaDelEnv -RutaClaves $RutaClaves
