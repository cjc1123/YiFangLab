@echo off
setlocal
chcp 65001 >nul

rem 从仓库根目录一键重置数据库：删除 YiFangLab 库，再迁移并写入种子数据。
set "SCRIPT_DIR=%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%SCRIPT_DIR%reset-database.ps1"
if errorlevel 1 (
    echo.
    echo [失败] 数据库重置未完成，请查看上方错误信息。
    exit /b 1
)

echo.
echo 数据库重置完成。
exit /b 0
