@echo off
set "JOGO=%~dp0..\build\IronGambit\IronGambit.exe"
if not exist "%JOGO%" (
  echo O executavel ainda nao existe. Rode "Atualizar executavel.cmd" primeiro.
  pause
  exit /b 1
)
start "" "%JOGO%"
