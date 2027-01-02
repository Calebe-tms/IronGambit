# Guarda, aprova ou traz de volta a versão de um boneco. Só usar quando o dono do projeto pedir.
#   Guardar:        tools/versionar.ps1 corredor -Nota "Cabeça maior"
#   Marcar oficial: tools/versionar.ps1 corredor -Oficial 2
#   Voltar:         tools/versionar.ps1 corredor -Restaurar 1     (recusa se o atual tiver mudança não guardada; -Forcar ignora)
# Cada versão fica em assets/versoes/BONECO/vN: modelo, números do Lab e da Partida, ficha e, em "fonte", o que gera e anima o modelo.
param(
    [Parameter(Mandatory)][string]$Boneco,
    [string]$Nota = '',
    [int]$Oficial = 0,
    [int]$Restaurar = 0,
    [switch]$Forcar
)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
. "$PSScriptRoot\comum.ps1"

$cadastro = (Read-Utf8 "$raiz\data\bonecos.json" | ConvertFrom-Json) | Where-Object { $_.id -eq $Boneco }
if (-not $cadastro) { throw "Boneco sem cadastro em data/bonecos.json: $Boneco" }
$pasta = "$raiz\assets\versoes\$Boneco"
$modelo = "$raiz\assets\personagens\$Boneco\$Boneco.glb"
$ficha = "$raiz\docs\conteudo\unidades\$Boneco.md"

# O bloco { ... } da unidade, com a formatação original.
function Get-Block([string]$arquivo, [string]$id) {
    $achado = [regex]::Match((Read-Utf8 $arquivo), '\{[^{}]*"id":\s*"' + [regex]::Escape($id) + '"[^{}]*\}')
    if (-not $achado.Success) { throw "Não achei $id em $arquivo" }
    $achado.Value
}

function Set-Block([string]$arquivo, [string]$id, [string]$novo) {
    $texto = Read-Utf8 $arquivo
    Write-Utf8 $arquivo $texto.Replace((Get-Block $arquivo $id), $novo)
}

# Geradores e código visual do boneco, com o caminho de cada um no projeto.
function Get-Sources {
    @(Get-ChildItem "$raiz\tools\blender" -Filter "$Boneco*.py" -File) +
    @(Get-ChildItem "$raiz\game\unidades" -File | Where-Object { $_.Name -match "^$Boneco(View\.cs|[_.].*gdshader)$" })
}

function Get-Numbers {
    $n = @{ 'numeros.json' = "[`n  $(Get-Block "$raiz\data\units.json" $Boneco)`n]`n" }
    $n
}

function Test-Same([string]$a, [string]$b) { ($a -replace "`r", '').Trim() -eq ($b -replace "`r", '').Trim() }

$numeros = @(Get-ChildItem $pasta -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^v\d+$' } | ForEach-Object { [int]$_.Name.Substring(1) } | Sort-Object)
$ultima = if ($numeros.Count) { $numeros[-1] } else { 0 }

if ($Oficial) {
    if ($Oficial -notin $numeros) { throw "$Boneco não tem a versão $Oficial." }
    Write-Utf8 "$pasta\oficial.txt" "$Oficial`n"
    Write-Output "Oficial: $Boneco, versão $Oficial"
}
elseif ($Restaurar) {
    if ($Restaurar -notin $numeros) { throw "$Boneco não tem a versão $Restaurar." }
    if (-not $Forcar) {
        $v = "$pasta\v$ultima"
        $igual = (Get-FileHash $modelo).Hash -eq (Get-FileHash "$v\$Boneco.glb").Hash
        foreach ($par in (Get-Numbers).GetEnumerator()) { $igual = $igual -and (Test-Same $par.Value (Read-Utf8 "$v\$($par.Key)")) }
        if (Test-Path $ficha) { $igual = $igual -and (Test-Path "$v\ficha.md") -and (Test-Same (Read-Utf8 $ficha) (Read-Utf8 "$v\ficha.md")) }
        foreach ($f in Get-Sources) {
            $guardado = Get-ChildItem "$v\fonte" -Recurse -File -Filter $f.Name | Select-Object -First 1
            $igual = $igual -and $guardado -and (Test-Same (Read-Utf8 $f.FullName) (Read-Utf8 $guardado.FullName))
        }
        if (-not $igual) { throw "O $Boneco atual tem mudanças que não estão na versão $ultima. Guarde uma versão antes, ou use -Forcar para perdê-las." }
    }
    $v = "$pasta\v$Restaurar"
    Copy-Item "$v\$Boneco.glb" $modelo -Force
    Set-Block "$raiz\data\units.json" $Boneco (Get-Block "$v\numeros.json" $Boneco)
    if (Test-Path "$v\ficha.md") { Copy-Item "$v\ficha.md" $ficha -Force }
    Copy-Item "$v\fonte\*" $raiz -Recurse -Force -Exclude '.gdignore'
    Update-Models $raiz
    Write-Output "Restaurado: $Boneco voltou à versão $Restaurar"
}
else {
    if (-not $Nota.Trim()) { throw 'Escreva em -Nota o que mudou.' }
    $n = $ultima + 1
    $v = "$pasta\v$n"
    $montagem = "$pasta\montando"
    if (Test-Path $montagem) { Remove-Item $montagem -Recurse -Force }
    New-Item -ItemType Directory -Force "$montagem\fonte" | Out-Null
    # O Godot e o C# não olham o que está em "fonte".
    Write-Utf8 "$montagem\fonte\.gdignore" ''
    foreach ($f in Get-Sources) {
        $destino = "$montagem\fonte\$($f.FullName.Substring($raiz.Length + 1))"
        New-Item -ItemType Directory -Force (Split-Path $destino) | Out-Null
        Copy-Item $f.FullName $destino
    }
    Copy-Item $modelo "$montagem\$Boneco.glb"
    foreach ($par in (Get-Numbers).GetEnumerator()) { Write-Utf8 "$montagem\$($par.Key)" $par.Value }
    if (Test-Path $ficha) { Copy-Item $ficha "$montagem\ficha.md" }
    $dados = [ordered]@{ number = $n; date = (Get-Date -Format 'yyyy-MM-dd'); note = $Nota.Trim(); model = (Get-FileHash $modelo).Hash.ToLower() }
    Write-Utf8 "$montagem\versao.json" (($dados | ConvertTo-Json) + "`n")
    # Só ganha o nome final depois de completa.
    Rename-Item $montagem "v$n"
    Update-Models $raiz
    Write-Output "Guardado: $Boneco, versão $n, em $v"
}
