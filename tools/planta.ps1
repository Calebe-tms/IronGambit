# Desenha a planta de um territorio (SVG) e mede as caminhadas pelos caminhos.
# Entrada: data/territorio.json (o mesmo que o jogo le). Saida: docs/conteudo/mapas/planta-territorio.svg e a imagem do Lab.
$ErrorActionPreference = 'Stop'
[Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::InvariantCulture
$pasta = "$(Split-Path $PSScriptRoot -Parent)\docs\conteudo\mapas"
$m = Get-Content "$(Split-Path $PSScriptRoot -Parent)\data\territorio.json" -Raw -Encoding UTF8 | ConvertFrom-Json

$pos = @{}
foreach ($n in $m.nos.PSObject.Properties) { $pos[$n.Name] = $n.Value }
$pontos = @($m.spawners) + @($m.lugares) + @($m.colmeia)
foreach ($p in $pontos) { $pos[$p.id] = $p.at }
$arestas = @()
foreach ($e in $m.estradas) { $arestas += , @($e[0], $e[1], 34) }
foreach ($e in $m.trilhas) { $arestas += , @($e[0], $e[1], 18) }
foreach ($p in $pontos) { if (-not ($arestas | Where-Object { ($_[0] -eq $p.liga -and $_[1] -eq $p.id) -or ($_[1] -eq $p.liga -and $_[0] -eq $p.id) })) { $arestas += , @($p.liga, $p.id, 14) } }

function Get-Length($a, $b) { [Math]::Sqrt([Math]::Pow($a[0] - $b[0], 2) + [Math]::Pow($a[1] - $b[1], 2)) }

# Cada caminho faz uma curva (quarto valor: desvio do ponto de controle), que entra na conta da distancia.
for ($i = 0; $i -lt $arestas.Count; $i++) { $e = $arestas[$i]; $arestas[$i] = @($e[0], $e[1], $e[2], (0.22 * [Math]::Sin(($i + 1) * 2.4) * (Get-Length $pos[$e[0]] $pos[$e[1]]))) }
function Get-Path($e) { $l = Get-Length $pos[$e[0]] $pos[$e[1]]; $l + 2 * $e[3] * $e[3] / (3 * $l) }

# Caminho mais curto a partir da base.
$dist = @{ 'B' = 0.0 }
do {
    $mudou = $false
    foreach ($e in $arestas) {
        foreach ($par in @(@($e[0], $e[1]), @($e[1], $e[0]))) {
            if (-not $dist.ContainsKey($par[0])) { continue }
            $d = $dist[$par[0]] + (Get-Path $e)
            if (-not $dist.ContainsKey($par[1]) -or $d -lt $dist[$par[1]] - 0.01) { $dist[$par[1]] = $d; $mudou = $true }
        }
    }
} while ($mudou)
function Get-Time($id) { $s = [int]($dist[$id] / $m.velocidade); '{0}:{1:00}' -f [Math]::Floor($s / 60), ($s % 60) }

# O contorno vem desenhado nos dados.
$borda = @($m.contorno)
$area = 0
for ($i = 0; $i -lt $borda.Count; $i++) { $a = $borda[$i]; $b = $borda[($i + 1) % $borda.Count]; $area += $a[0] * $b[1] - $b[0] * $a[1] }
$area = [Math]::Abs($area) / 2
$raio = [Math]::Sqrt($area / [Math]::PI)

function X($v) { '{0:0.#}' -f ($v + 750) }
function Y($v) { '{0:0.#}' -f ($v + 760) }
$s = New-Object Text.StringBuilder
function Add($t) { [void]$s.AppendLine($t) }
function Label($x, $y, $text, $size = 17, $fill = '#fff', $anchor = 'middle', $weight = 400) {
    Add "<text x='$x' y='$y' font-size='$size' fill='$fill' text-anchor='$anchor' font-weight='$weight' stroke='#14100d' stroke-width='3.5' paint-order='stroke'>$([Security.SecurityElement]::Escape($text))</text>"
}

Add "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 2040 1520' width='2040' height='1520' font-family='Segoe UI, sans-serif'>"
Add "<rect width='2040' height='1520' fill='#14100d'/>"
$contorno = ($borda | ForEach-Object { "$(X $_[0]),$(Y $_[1])" }) -join ' '
Add "<defs><clipPath id='c'><polygon points='$contorno'/></clipPath></defs>"
Add "<polygon points='$contorno' fill='none' stroke='#6b625c' stroke-width='70' stroke-opacity='0.28'/>"
Add "<g clip-path='url(#c)'><rect width='1500' height='1520' fill='#5c3b26'/>"
# Sem divisoes: um chao so, com manchas que se misturam e a praga em volta de cada spawner.
$manchas = @($m.manchas) + @($m.spawners | ForEach-Object { [pscustomobject]@{ tipo = 'praga'; at = $_.at; raio = 95 } })
$tons = @{ naves = '#3f5563'; mina = '#8a6f3c'; ruinas = '#96452b'; rochas = '#2f1e15'; praga = '#5a2a6e' }
foreach ($t in $tons.Keys) { Add "<radialGradient id='g$t'><stop offset='0.35' stop-color='$($tons[$t])' stop-opacity='0.95'/><stop offset='1' stop-color='$($tons[$t])' stop-opacity='0'/></radialGradient>" }
foreach ($g in $manchas) { Add "<circle cx='$(X $g.at[0])' cy='$(Y $g.at[1])' r='$($g.raio)' fill='url(#g$($g.tipo))'/>" }
foreach ($e in $arestas) {
    $a = $pos[$e[0]]; $b = $pos[$e[1]]
    $cor = if ($e[2] -gt 30) { '#e6cfa4' } else { '#c2a477' }
    $l = Get-Length $a $b
    $cx = ($a[0] + $b[0]) / 2 - ($b[1] - $a[1]) / $l * $e[3]; $cy = ($a[1] + $b[1]) / 2 + ($b[0] - $a[0]) / $l * $e[3]
    Add "<path d='M $(X $a[0]) $(Y $a[1]) Q $(X $cx) $(Y $cy) $(X $b[0]) $(Y $b[1])' fill='none' stroke='$cor' stroke-width='$($e[2])' stroke-linecap='round'/>"
}
Add "</g>"

# Borda unica e continua.
Add "<polygon points='$contorno' fill='none' stroke='#c9b39a' stroke-width='13' stroke-linejoin='round'/>"
Label (X (-420)) (Y (-660)) 'borda fechada: paredão, abismo e destroços se alternam' 17 '#d8cfc6'

# Base: muralha com tres entradas e terreno protegendo os outros lados.
$bx = $m.base.at[0]; $by = $m.base.at[1]; $br = $m.base.raio
Add "<circle cx='$(X $bx)' cy='$(Y $by)' r='$br' fill='#8d8a80' fill-opacity='0.92'/>"
foreach ($arco in @(@(-68, -13), @(58, 162), @(198, 250))) {
    $p = @(); for ($a = $arco[0]; $a -le $arco[1]; $a += 4) { $p += "$(X ($bx + $br * [Math]::Cos($a * [Math]::PI / 180))),$(Y ($by + $br * [Math]::Sin($a * [Math]::PI / 180)))" }
    Add "<polyline points='$($p -join ' ')' fill='none' stroke='#2f74e6' stroke-width='9'/>"
}
$p = @(); for ($a = -13; $a -le 32; $a += 5) { $p += "$(X ($bx + $br * [Math]::Cos($a * [Math]::PI / 180))),$(Y ($by + $br * [Math]::Sin($a * [Math]::PI / 180)))" }
Add "<polyline points='$($p -join ' ')' fill='none' stroke='#2b1d14' stroke-width='24' stroke-linecap='round'/>"
foreach ($g in $m.base.entradas) { Add "<circle cx='$(X $g[0])' cy='$(Y $g[1])' r='11' fill='none' stroke='#ffd23c' stroke-width='4'/>" }
Add "<circle cx='$(X $bx)' cy='$(Y $by)' r='22' fill='#2f74e6' stroke='#fff' stroke-width='3'/>"
Label (X $bx) (Y ($by + 52)) 'BASE (200 m)' 19 '#fff' 'middle' 700

foreach ($p in $m.spawners) {
    $fill = if ($p.ativo) { '#e0402a' } else { '#7a3129' }
    Add "<circle cx='$(X $p.at[0])' cy='$(Y $p.at[1])' r='21' fill='$fill' stroke='#fff' stroke-width='$(if ($p.ativo) { 4 } else { 1.5 })'/>"
    Label (X $p.at[0]) (Y ($p.at[1] + 6)) $p.id 16 '#fff' 'middle' 700
    Label (X $p.at[0]) (Y ($p.at[1] + 40)) (Get-Time $p.id) 15 '#ffd9d0'
}
$cores = @{ Resgate = '#4fc36b'; Arsenal = '#e8a33c'; Recurso = '#ffd23c'; Tecnologia = '#43c6d8'; Teleporte = '#b58cff' }
foreach ($p in $m.lugares) {
    Add "<rect x='$(X ($p.at[0] - 19))' y='$(Y ($p.at[1] - 19))' width='38' height='38' rx='6' fill='$($cores[$p.tipo])' stroke='#14100d' stroke-width='3'/>"
    Label (X $p.at[0]) (Y ($p.at[1] + 6)) $p.id 15 '#fff' 'middle' 700
    Label (X $p.at[0]) (Y ($p.at[1] - 28)) $p.nome 17
    Label (X $p.at[0]) (Y ($p.at[1] + 39)) (Get-Time $p.id) 15 '#eee'
}
foreach ($p in $m.colmeia) {
    $pts = 0..5 | ForEach-Object { "$(X ($p.at[0] + 22 * [Math]::Cos($_ * [Math]::PI / 3))),$(Y ($p.at[1] + 22 * [Math]::Sin($_ * [Math]::PI / 3)))" }
    Add "<polygon points='$($pts -join ' ')' fill='#2a0f33' stroke='#d77bff' stroke-width='3' stroke-dasharray='6 4'/>"
    Label (X $p.at[0]) (Y ($p.at[1] + 6)) $p.id 14 '#e9c2ff' 'middle' 700
    Label (X $p.at[0]) (Y ($p.at[1] + 39)) (Get-Time $p.id) 15 '#e9c2ff'
}
Add "<line x1='60' y1='1470' x2='260' y2='1470' stroke='#fff' stroke-width='6'/>"
Label 160 1456 '200 m' 18

# Legenda.
Label 1520 60 $m.titulo 30 '#fff' 'start' 700
Label 1520 92 $m.subtitulo 17 '#cfc6bd' 'start'
Label 1520 140 ('Área: {0:0} hectares (raio médio {1:0} m)' -f ($area / 10000), $raio) 19 '#fff' 'start'
$y = 185
foreach ($l in @(
    @('#e0402a', 'S: spawner ativo no começo (4)'), @('#7a3129', 'S: spawner que desperta depois (6)'),
    @('#4fc36b', 'L: resgate'), @('#e8a33c', 'L: arsenal'), @('#ffd23c', 'L: recurso'), @('#43c6d8', 'L: tecnologia'), @('#b58cff', 'L: teleporte'),
    @('#d77bff', 'C: locais possíveis da colmeia (sorteia 1 de 7)'), @('#5a2a6e', 'Praga em volta de cada spawner'), @('#3f5563', 'Destroços de naves'), @('#8a6f3c', 'Mineração'), @('#96452b', 'Ruínas'), @('#2f1e15', 'Rochedos'), @('#2f74e6', 'Muralha da base; amarelo: entradas'), @('#2b1d14', 'Rochedo que protege o lado leste da base'),@('#e6cfa4', 'Estrada (larga) e trilha (estreita)'))) {
    Add "<rect x='1520' y='$($y - 15)' width='18' height='18' rx='4' fill='$($l[0])'/>"
    Label 1550 $y $l[1] 17 '#eee' 'start'
    $y += 30
}
$y += 20
Label 1520 $y "Caminhada do herói desde o Núcleo ($($m.velocidade) m/s)" 19 '#fff' 'start' 700
$y += 32
foreach ($p in ($pontos | Sort-Object { $dist[$_.id] })) {
    $nome = if ($p.nome) { "$($p.id)  $($p.nome)" } elseif ($p.id.StartsWith('S')) { "$($p.id)  spawner" } else { "$($p.id)  colmeia" }
    Label 1520 $y $nome 16 '#ddd' 'start'
    Label 2000 $y ('{0:0} m   {1}' -f $dist[$p.id], (Get-Time $p.id)) 16 '#ddd' 'end'
    $y += 25.5
}
Add '</svg>'
[IO.File]::WriteAllText("$pasta\planta-territorio.svg", $s.ToString(), (New-Object Text.UTF8Encoding($false)))

$perto = @()
for ($i = 0; $i -lt $pontos.Count; $i++) { for ($j = $i + 1; $j -lt $pontos.Count; $j++) { $perto += [pscustomobject]@{ Par = "$($pontos[$i].id)-$($pontos[$j].id)"; M = [int](Get-Length $pontos[$i].at $pontos[$j].at) } } }
'area={0:0} ha raio={1:0} m' -f ($area / 10000), $raio
'pontos mais proximos: ' + (($perto | Sort-Object M | Select-Object -First 4 | ForEach-Object { "$($_.Par) $($_.M)m" }) -join ', ')
'sem caminho: ' + (@($pontos | Where-Object { -not $dist.ContainsKey($_.id) }).Count)

# A imagem que a aba Planta do Lab mostra, tirada do SVG pelo Edge (que ja vem no Windows).
$png = "$(Split-Path $PSScriptRoot -Parent)\assets\plantas\planta-territorio.png"
New-Item -ItemType Directory -Force (Split-Path $png) | Out-Null
$edge = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
$antes = Get-Date
$url = ([Uri]"$pasta\planta-territorio.svg").AbsoluteUri
Start-Process $edge -Wait -ArgumentList '--headless', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=2', '--window-size=2040,1520', "--screenshot=`"$png`"", $url
if (-not (Test-Path $png) -or (Get-Item $png).LastWriteTime -lt $antes) { throw 'A imagem da planta nao foi gerada.' }
"imagem: $png"
