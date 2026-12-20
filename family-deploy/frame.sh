#!/usr/bin/env bash
# Second step: ./frame.sh <immich-api-key>. Writes the frame settings and starts frame + HTTPS.
set -euo pipefail
cd "$(dirname "$0")"
KEY="$1"
SECRET=${FRAME_SECRET:-$(tr -dc a-z0-9 </dev/urandom | head -c 20)}
umask 077
cat > immichframe-config/Settings.yml <<YML
General:
  Style: family
  Language: pl
  Interval: 30
  TransitionDuration: 2
  ShowClock: true
  ShowProgressBar: false
  ShowPhotoDate: true
  ShowImageLocation: true
  ImageLocationFormat: 'City,Country'
  UnitSystem: metric
  WeatherLatLong: '${WEATHER_LATLONG:-50.26,19.02}'
  ImageZoom: true
  Layout: splitview
  AuthenticationSecret: "${SECRET}"
Accounts:
  - ImmichServerUrl: http://immich-server:2283
    ApiKey: "${KEY}"
    ShowOnThisDayMemories: true
    ShowBirthdayMemories: true
    ShowVideos: false
YML
chmod 644 immichframe-config/Settings.yml
sudo chown -R 1000:1000 immichframe-data 2>/dev/null || true
sudo docker compose -f immichframe.compose.yml up -d --build
. ./hosts.env
echo "Frame:  https://${FRAME_HOST}/?authsecret=${SECRET}"
echo "Remote: https://${FRAME_HOST}/pilot?authsecret=${SECRET}"
echo "Immich: https://${IMMICH_HOST}"
