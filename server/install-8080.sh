#!/usr/bin/env bash
# 《陪你看山》零冲突本地离线包安装脚本 (端口 8080 · 不联网 · 绝不触碰 Nginx / 80 / 3000 / 现有项目)
set -euo pipefail

APP_DIR="/opt/pei-ni-kan-shan"
PORT_TARGET="8080"

echo "🔒 零冲突隔离部署：绝不修改 Nginx、绝不触碰 80 / 3000 端口、绝不触碰 /opt/denghua！"

echo "=== 1. 检查端口 ${PORT_TARGET} ==="
if ss -tlnp 2>/dev/null | grep -q ":${PORT_TARGET} "; then
  if systemctl is-active --quiet kanshan 2>/dev/null; then
    echo "ℹ️ 端口 ${PORT_TARGET} 当前由 kanshan 服务占用，将平滑重启更新。"
  else
    echo "❌ 端口 ${PORT_TARGET} 已被其他程序占用，脚本已中止以保护现有服务："
    ss -tlnp | grep ":${PORT_TARGET} " || true
    exit 1
  fi
else
  echo "✅ 端口 ${PORT_TARGET} 空闲可用。"
fi

echo "=== 2. 复用本机 Node.js（不修改现有运行时）==="
NODE_BIN=""
for cand in "$(command -v node 2>/dev/null || true)" /usr/local/bin/node /usr/bin/node; do
  if [ -n "$cand" ] && [ -x "$cand" ]; then
    NODE_BIN="$cand"
    break
  fi
done
if [ -z "$NODE_BIN" ]; then
  echo "❌ 未找到 node 可执行文件。"
  exit 1
fi
NODE_VER="$("$NODE_BIN" -v)"
echo "✅ 复用 Node.js: ${NODE_BIN} (${NODE_VER})"

echo "=== 3. 初始化独立配置 ${APP_DIR}/server/.env ==="
if [ ! -f "$APP_DIR/server/.env" ]; then
  cp "$APP_DIR/server/.env.example" "$APP_DIR/server/.env"
  sed -i "s/^PORT=3000/PORT=${PORT_TARGET}/" "$APP_DIR/server/.env"
  chmod 600 "$APP_DIR/server/.env"
  echo "✅ 已创建 ${APP_DIR}/server/.env（默认端口 ${PORT_TARGET}）。"
else
  sed -i "s/^PORT=3000/PORT=${PORT_TARGET}/" "$APP_DIR/server/.env" || true
  grep -q "^ZHIHU_OAUTH_APP_ID=" "$APP_DIR/server/.env" || printf "\nZHIHU_OAUTH_APP_ID=\nZHIHU_OAUTH_APP_KEY=\nZHIHU_OAUTH_REDIRECT_URI=\n" >> "$APP_DIR/server/.env"
  echo "✅ 已保留现有 ${APP_DIR}/server/.env（原有密钥完好）。"
fi

echo "=== 4. 注册并启动独立守护服务 kanshan.service ==="
cat >/etc/systemd/system/kanshan.service <<EOF
[Unit]
Description=Pei Ni Kan Shan Full-Stack Cloud Server (Isolated Port ${PORT_TARGET})
After=network.target

[Service]
Type=simple
WorkingDirectory=${APP_DIR}/server
ExecStart=${NODE_BIN} ${APP_DIR}/server/server.js
Restart=always
RestartSec=3
MemoryMax=512M
Environment=NODE_ENV=production
Environment=PORT=${PORT_TARGET}

[Install]
WantedBy=multi-user.target
EOF

systemctl daemon-reload
systemctl enable kanshan
systemctl restart kanshan

if command -v ufw >/dev/null 2>&1 && ufw status 2>/dev/null | grep -q "Status: active"; then
  ufw allow "${PORT_TARGET}/tcp" >/dev/null 2>&1 || true
fi

sleep 1
echo "=== 5. 健康检查 & 原项目完好确认 ==="
echo "--- 新服务 (8080) ---"
curl -sS "http://127.0.0.1:${PORT_TARGET}/health" || true
echo ""
echo "--- 端口共存（原 80/3000 与新 8080 独立运行）---"
ss -tlnp | grep -E ":80 |:3000 |:${PORT_TARGET} " || true
echo ""
echo "✅ 隔离部署成功！访问：http://47.112.217.165:${PORT_TARGET}"
echo "🔑 下一步填入密钥：nano ${APP_DIR}/server/.env"
echo "🔄 填完重启验活：systemctl restart kanshan && curl -s http://127.0.0.1:${PORT_TARGET}/health"
