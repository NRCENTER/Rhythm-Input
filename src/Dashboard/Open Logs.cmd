@echo off
set "LOGS=%~dp0RhythmInputData\Stability"
if not exist "%LOGS%" mkdir "%LOGS%"
explorer.exe "%LOGS%"
