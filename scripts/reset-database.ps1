#Requires -Version 5.1
<#
    删除 LocalDB 中的 YiFangLab 数据库，重新应用迁移并写入种子数据。
    用法（仓库根目录或其他目录均可）：
        powershell -ExecutionPolicy Bypass -File scripts/reset-database.ps1
#>

$ErrorActionPreference = 'Stop'

function Stop-WithError {
    param([string]$Message)
    Write-Host ""
    Write-Host "[失败] $Message" -ForegroundColor Red
    exit 1
}

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path (Join-Path $repoRoot 'YiFangLab.csproj'))) {
    Stop-WithError "未找到 YiFangLab.csproj，脚本必须放在仓库的 scripts 目录下。"
}

Set-Location $repoRoot

$server = '(localdb)\MSSQLLocalDB'
$database = 'YiFangLab'

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    Stop-WithError "未找到 sqlcmd。请安装 SQL Server 命令行工具，或把 sqlcmd 加入 PATH。"
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Stop-WithError "未找到 dotnet。请安装 .NET SDK 10。"
}

Write-Host "正在删除数据库 $database（$server）..." -ForegroundColor Cyan
$dropSql = @"
IF DB_ID(N'$database') IS NOT NULL
BEGIN
    ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [$database];
END
"@

& sqlcmd -S $server -E -b -l 30 -Q $dropSql
if ($LASTEXITCODE -ne 0) {
    Stop-WithError "删除数据库失败，sqlcmd 退出码为 $LASTEXITCODE。请确认 LocalDB 实例可用、当前用户有删除权限。"
}

Write-Host "数据库已删除。正在应用迁移并写入种子数据..." -ForegroundColor Cyan
& dotnet run --project YiFangLab.csproj -- --init-db
if ($LASTEXITCODE -ne 0) {
    Stop-WithError "初始化数据库失败，dotnet run 退出码为 $LASTEXITCODE。请查看上方构建或迁移错误。"
}

Write-Host "数据库重置完成：$database" -ForegroundColor Green
exit 0
