@echo off
rem ==================================================================
rem  Uninstall the Dashboard Service.cmd
rem  Removes the "CommMgr Dashboard" Windows service and its shortcuts.
rem  SqlCatalog settings and passwords are not touched.
rem  2026-12-09  LDB/Claude - Original
rem ==================================================================
title CommMgr Dashboard service - uninstall
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Uninstall-DashboardService.ps1"
echo.
pause
