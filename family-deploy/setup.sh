#!/usr/bin/env bash
# Run once on a fresh Ubuntu 24.04 (Oracle Cloud, ARM). Usage: ./setup.sh
set -euo pipefail
cd "$(dirname "$0")"

# Docker
if ! command -v docker >/dev/null; then
  curl -fsSL https://get.docker.com | sudo sh
  sudo usermod -aG docker "$USER"
fi

# Oracle's Ubuntu image blocks everything but SSH in iptables; open web ports.
for p in 80 443; do
  sudo iptables -C INPUT -p tcp --dport $p -j ACCEPT 2>/dev/null || sudo iptables -I INPUT 5 -p tcp --dport $p -j ACCEPT
done
sudo netfilter-persistent save 2>/dev/null || true

# Host names from the public IP (sslip.io resolves them to that IP).
IP=$(curl -fsS https://ifconfig.me)
DASHED=${IP//./-}
cat > hosts.env <<HOSTS
FRAME_HOST=ramka-${DASHED}.sslip.io
IMMICH_HOST=zdjecia-${DASHED}.sslip.io
HOSTS

# Immich
if [ ! -f .env ]; then
  curl -fsSL -o .env https://github.com/immich-app/immich/releases/latest/download/example.env
  sed -i "s/^DB_PASSWORD=.*/DB_PASSWORD=$(tr -dc A-Za-z0-9 </dev/urandom | head -c 32)/; s|^# TZ=Etc/UTC|TZ=Europe/Warsaw|" .env
  chmod 600 .env
fi
mkdir -p library postgres immichframe-config immichframe-data
sudo docker compose -f immich.compose.yml up -d

cat hosts.env
echo "Immich: create the admin account at https://\$IMMICH_HOST, make an API key, then run ./frame.sh <api-key>"
