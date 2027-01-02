# Reescreve nas fichas a tabela de numeros e a de animacoes, a partir de data/, e confere os bonecos do jogo.
$raiz = Split-Path $PSScriptRoot -Parent
$env:IRONGAMBIT_FICHAS = '1'
try { dotnet test "$raiz\tests" --filter UnitSheetTests }
finally { Remove-Item Env:IRONGAMBIT_FICHAS }
exit $LASTEXITCODE
