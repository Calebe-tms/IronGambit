# Compila e atualiza sempre o mesmo executavel: build/IronGambit/IronGambit.exe
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent

. "$PSScriptRoot\comum.ps1"
$godot = Get-Godot

if (Get-Process IronGambit -ErrorAction SilentlyContinue) { throw 'Feche o jogo antes de atualizar o executavel.' }

Update-Models $raiz
Use-BuildLock { dotnet build "$raiz\IronGambit.sln" -v quiet --nologo }
if ($LASTEXITCODE -ne 0) { throw 'A compilacao falhou.' }

$saida = "$raiz\build\IronGambit\IronGambit.exe"
New-Item -ItemType Directory -Force (Split-Path $saida) | Out-Null
$antes = Get-Date
Use-BuildLock { & $godot --headless --path $raiz --export-release Windows $saida }
if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$raiz\build\IronGambit\IronGambit.pck") -or (Get-Item "$raiz\build\IronGambit\IronGambit.pck").LastWriteTime -lt $antes) {
    throw 'A exportacao falhou.'
}
# As licencas dos modelos exigem que os creditos acompanhem o jogo.
Copy-Item "$raiz\CREDITS.md" (Split-Path $saida) -Force
Write-Output "Atualizado: $saida"
