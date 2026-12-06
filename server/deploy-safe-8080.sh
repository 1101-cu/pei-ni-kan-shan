#!/usr/bin/env bash
# 《陪你看山》零冲突独立端口一键部署脚本 (端口 8080 · 绝不触碰 Nginx / 80 / 3000 / 任何现有项目)
set -euo pipefail

APP_DIR="/opt/pei-ni-kan-shan"
REPO_URL="https://github.com/1101-cu/pei-ni-kan-shan.git"
PORT_TARGET="8080"

echo "🔒 零冲突隔离部署模式：绝不修改 Nginx、绝不触碰 80 / 3000 端口、绝不触碰其他项目！"

echo "=== 1. 检查端口 ${PORT_TARGET} 是否空闲 ==="
if ss -tlnp 2>/dev/null | grep -q ":${PORT_TARGET} "; then
  if systemctl is-active --quiet kanshan 2>/dev/null; then
    echo "ℹ️ 端口 ${PORT_TARGET} 当前由 kanshan 服务占用，将平滑更新。"
  else
    echo "❌ 端口 ${PORT_TARGET} 已被其他程序占用，为保护你的现有服务，脚本已自动停止："
    ss -tlnp | grep ":${PORT_TARGET} " || true
    exit 1
  fi
else
  echo "✅ 端口 ${PORT_TARGET} 空闲可用。"
fi

echo "=== 2. 复用本机已有 Node.js（绝不覆盖现有运行时）==="
NODE_BIN=""
for cand in "$(command -v node 2>/dev/null || true)" /usr/local/bin/node /usr/bin/node; do
  if [ -n "$cand" ] && [ -x "$cand" ]; then
    NODE_BIN="$cand"
    break
  fi
done

if [ -z "$NODE_BIN" ]; then
  echo "❌ 未检测到 Node.js，请先确认 node 路径。"
  exit 1
fi

NODE_VER="$("$NODE_BIN" -v)"
NODE_MAJOR="$(echo "$NODE_VER" | sed 's/^v//' | cut -d. -f1)"
echo "✅ 检测到 Node.js: ${NODE_BIN} (${NODE_VER})"
if [ "$NODE_MAJOR" -lt 18 ]; then
  echo "❌ 需要 Node.js >= 18，当前版本为 ${NODE_VER}，为避免影响原项目已中止。"
  exit 1
fi

if ! command -v git >/dev/null 2>&1; then
  echo "正在安装 git..."
  export DEBIAN_FRONTEND=noninteractive
  apt-get update -y && apt-get install -y git ca-certificates
fi

echo "=== 3. 拉取或更新源码到独立目录 ${APP_DIR} ==="
if [ -d "$APP_DIR/.git" ]; then
  cd "$APP_DIR" && git fetch --all && git reset --hard origin/main
else
  rm -rf "$APP_DIR"
  git clone --depth 1 "$REPO_URL" "$APP_DIR"
fi

echo "=== 4. 初始化独立配置文件 ${APP_DIR}/server/.env ==="
if [ ! -f "$APP_DIR/server/.env" ]; then
  cp "$APP_DIR/server/.env.example" "$APP_DIR/server/.env"
  sed -i "s/^PORT=3000/PORT=${PORT_TARGET}/" "$APP_DIR/server/.env"
  chmod 600 "$APP_DIR/server/.env"
  echo "⚠️ 已生成 ${APP_DIR}/server/.env（默认端口 ${PORT_TARGET}），稍后请填入 LLM_API_KEY 和 ZHIHU_ACCESS_SECRET。"
else
  sed -i "s/^PORT=3000/PORT=${PORT_TARGET}/" "$APP_DIR/server/.env" || true
  echo "✅ 保留已有 ${APP_DIR}/server/.env 配置。"
fi

echo "=== 5. 注册独立 systemd 守护服务 kanshan.service（内存上限 512MB，保护原项目）==="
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
echo "=== 6. 独立健康检查与原项目完好确认 ==="
echo "--- 新服务 (8080) 健康检查 ---"
curl -sS "http://127.0.0.1:${PORT_TARGET}/health" || true
echo ""
echo "--- 端口共存状态（原 80/3000 与新 8080 各自独立）---"
ss -tlnp | grep -E ":80 |:3000 |:${PORT_TARGET} " || true
echo ""
echo "✅ 零冲突部署完成！"
echo "🌐 访问地址：http://47.112.217.165:${PORT_TARGET}"
echo "🔑 下一步填入密钥：nano ${APP_DIR}/server/.env"
echo "🔄 改完密钥重启：systemctl restart kanshan && curl -s http://127.0.0.1:${PORT_TARGET}/health"
