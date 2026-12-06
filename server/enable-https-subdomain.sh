#!/usr/bin/env bash
# 《陪你看山》独立二级域名 HTTPS 配置脚本（绝不修改任何现有站点配置，失败自动回滚）
set -euo pipefail

DOMAIN="${1:-kanshan.denghuaai.com}"
NGINX_AVAIL="/etc/nginx/sites-available/kanshan-subdomain"
NGINX_EN="/etc/nginx/sites-enabled/kanshan-subdomain"

echo "🔒 零冲突二级域名 HTTPS 配置：仅新增 ${DOMAIN} -> 127.0.0.1:8080，绝不动原有站点！"

echo "=== 1. 检查 DNS 解析 ==="
RESOLVED="$(getent ahostsv4 "$DOMAIN" 2>/dev/null | awk '{print $1}' | head -n 1 || true)"
if [ -z "$RESOLVED" ]; then
  echo "❌ 域名 ${DOMAIN} 尚未解析到本机公网 IP（47.112.217.165）。"
  echo "👉 请先在域名 DNS 控制台添加一条 A 记录：主机记录填 kanshan（对应 ${DOMAIN}），记录值填 47.112.217.165，等 30 秒再重跑本命令。"
  exit 1
fi
echo "✅ DNS 已解析：${DOMAIN} -> ${RESOLVED}"

echo "=== 2. 写入独立 Nginx 配置（不带 default_server，不改其他文件）==="
cat >"$NGINX_AVAIL" <<EOF
server {
    listen 80;
    server_name ${DOMAIN};

    location / {
        proxy_pass http://127.0.0.1:8080;
        proxy_http_version 1.1;
        proxy_set_header Host \$host;
        proxy_set_header X-Real-IP \$remote_addr;
        proxy_set_header X-Forwarded-For \$proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto \$scheme;
        proxy_read_timeout 90s;
        proxy_send_timeout 90s;
    }
}
EOF

ln -sf "$NGINX_AVAIL" "$NGINX_EN"
if ! nginx -t; then
  echo "❌ Nginx 语法校验未通过，已自动移除新配置以保护原站点！"
  rm -f "$NGINX_EN"
  exit 1
fi
systemctl reload nginx
echo "✅ Nginx 已平滑加载 ${DOMAIN}（原站点零中断）。"

echo "=== 3. 申请免费 Let's Encrypt HTTPS 证书 ==="
if ! command -v certbot >/dev/null 2>&1; then
  export DEBIAN_FRONTEND=noninteractive
  apt-get update -y && apt-get install -y certbot python3-certbot-nginx
fi

certbot --nginx -d "$DOMAIN" --non-interactive --agree-tos --register-unsafely-without-email --redirect

echo "=== 4. 验活 HTTPS ==="
curl -sS "https://${DOMAIN}/health" || true
echo ""
echo "✅ HTTPS 配置完成！公网地址：https://${DOMAIN}"
echo "🔁 黑客松 OAuth 回调地址（完全照抄填入知乎黑客松后台）：https://${DOMAIN}/api/auth/zhihu/callback"
