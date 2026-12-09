@echo off
rem ==================================================================
rem  Install or Update the Dashboard Service.cmd
rem  Publishes the CommMgr Dashboard and installs it as the Windows
rem  service "CommMgr Dashboard" (or updates it). Runs
rem  tools\Install-DashboardService.ps1, which explains each step.
rem  Add  -ChangeAccount  after the .ps1 path to re-enter the password.
rem  2026-12-09  LDB/Claude - Original
rem ==================================================================
title CommMgr Dashboard service - install or update
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Install-DashboardService.ps1" %*
echo.
pause
