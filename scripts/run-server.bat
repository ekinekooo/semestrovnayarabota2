@echo off
setlocal
set PORT=%1
if "%PORT%"=="" set PORT=5050
dotnet run --project MachiKoro.Server -- %PORT%
