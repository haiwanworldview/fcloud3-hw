#!/usr/bin/env bash
# 本地调试一键启动：主站后端(8099) + 本地管理控制台(7755)
# 控制台是独立进程，需随主站一起启动；仅本地联调使用，不进入生产部署。
set -euo pipefail
cd "$(dirname "$0")"

export PATH="$HOME/.dotnet:$PATH"

MAIN_LOG="${TMPDIR:-/tmp}/fcloud3-main.log"
CONSOLE_LOG="${TMPDIR:-/tmp}/fcloud3-console.log"

echo "[1/2] 启动主站后端  http://localhost:8099"
nohup dotnet run --project FCloud3.App --urls http://0.0.0.0:8099 >"$MAIN_LOG" 2>&1 &

echo "[2/2] 启动本地控制台  http://localhost:7755"
nohup dotnet run --project FCloud3.LocalConsole --urls http://0.0.0.0:7755 >"$CONSOLE_LOG" 2>&1 &

echo
echo "已在后台启动，日志："
echo "  主站   $MAIN_LOG"
echo "  控制台 $CONSOLE_LOG"
echo
echo "主站: http://localhost:8099   控制台: http://localhost:7755"
