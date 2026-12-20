# Family frame server (Oracle Cloud ARM, Ubuntu 24.04)

1. `git clone https://github.com/swojskiemleko/ImmichFrame.git && cd ImmichFrame/family-deploy`
2. `./setup.sh` installs Docker, opens ports 80/443 and starts Immich.
3. Create the Immich admin account and an API key, then `./frame.sh <api-key>`.
   It builds the frame from this fork, starts Caddy with Let's Encrypt HTTPS on
   `ramka-<ip>.sslip.io` (frame, `/pilot`) and `zdjecia-<ip>.sslip.io` (Immich),
   and prints the frame links with the access secret.
