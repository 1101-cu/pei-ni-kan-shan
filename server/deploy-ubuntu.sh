#!/usr/bin/env bash
# 《陪你看山》阿里云 Ubuntu 22.04 一键部署脚本 (端口 80 直连 + systemd 守护 + Nginx 反向代理)
set -euo pipefail

APP_DIR="/opt/pei-ni-kan-shan"
REPO_URL="https://github.com/1101-cu/pei-ni-kan-shan.git"

echo "=== 1. 检查并安装基础依赖 (git / curl / nginx / nodejs 20) ==="
export DEBIAN_FRONTEND=noninteractive
apt-get update -y
apt-get install -y git curl nginx ca-certificates

if ! command -v node >/dev/null 2>&1 || [ "$(node -v | sed 's/v//' | cut -d. -f1)" -lt 18 ]; then
  echo "正在安装 Node.js 20 LTS..."
  curl -fsSL https://deb.nodesource.com/setup_20.x | bash -
  apt-get install -y nodejs
fi
echo "Node 版本: $(node -v)"

echo "=== 2. 拉取或更新项目源码 ==="
if [ -d "$APP_DIR/.git" ]; then
  cd "$APP_DIR" && git fetch --all && git reset --hard origin/main
else
  rm -rf "$APP_DIR"
  git clone --depth 1 "$REPO_URL" "$APP_DIR"
fi

echo "=== 3. 检查密钥配置 server/.env ==="
if [ ! -f "$APP_DIR/server/.env" ]; then
  cp "$APP_DIR/server/.env.example" "$APP_DIR/server/.env"
  chmod 600 "$APP_DIR/server/.env"
  echo "⚠️ 已生成 $APP_DIR/server/.env 模板，请立即编辑填入你的 LLM_API_KEY 和 ZHIHU_ACCESS_SECRET！"
fi

echo "=== 4. 配置 systemd 开机自启与崩溃守护 ==="
cat >/etc/systemd/system/kanshan.service <<'EOF'
[Unit]
Description=Pei Ni Kan Shan Full-Stack Cloud Server
After=network.target

[Service]
Type=simple
WorkingDirectory=/opt/pei-ni-kan-shan/server
ExecStart=/usr/bin/node /opt/pei-ni-kan-shan/server/server.js
Restart=always
RestartSec=3
Environment=NODE_ENV=production

[Install]
WantedBy=multi-user.target
EOF

systemctl daemon-reload
systemctl enable kanshan
systemctl restart kanshan

echo "=== 5. 配置 Nginx 80 端口反代（支持 Gzip + 大超时模型推理） ==="
cat >/etc/nginx/sites-available/kanshan <<'EOF'
server {
    listen 80 default_server;
    listen [::]:80 default_server;
    server_name _;

    gzip on;
    gzip_min_length 1024;
    gzip_types text/plain text/css application/javascript application/json image/svg+xml;

    location / {
        proxy_pass http://127.0.0.1:3000;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_read_timeout 90s;
        proxy_send_timeout 90s;
    }
}
EOF

rm -f /etc/nginx/sites-enabled/default
ln -sf /etc/nginx/sites-available/kanshan /etc/nginx/sites-enabled/kanshan
nginx -t
systemctl enable nginx
systemctl restart nginx

sleep 1
echo "=== 6. 健康检查 ==="
curl -sS http://127.0.0.1/health || true
echo ""
echo "✅ 部署完成！请确认阿里云安全组已放行 80 端口，然后访问 http://47.112.217.165"
echo "🔑 填入或修改密钥后，执行：nano /opt/pei-ni-kan-shan/server/.env && systemctl restart kanshan"
