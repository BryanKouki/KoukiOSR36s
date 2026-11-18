@echo off
rem Duplo clique: copia pastas, icones, temas e configs do original para o cartao novo.
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0copiar-config-original.ps1"
