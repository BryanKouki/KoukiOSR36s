@echo off
rem Duplo clique: grava o sistema de fabrica em um cartao de qualquer tamanho (pede confirmacao antes de apagar).
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0gravar-fabrica.ps1"
