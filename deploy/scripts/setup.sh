#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
umask 077
export MSYS2_ARG_CONV_EXCL='*'
mkdir -p secrets certificates
chmod 700 secrets certificates
# Preserve existing settings, including empty values and project-specific keys.
touch .env
while IFS= read -r line || [[ -n "$line" ]]; do
    line=${line%$'\r'}
    [[ "$line" =~ ^([A-Za-z_][A-Za-z0-9_]*)= ]] || continue
    key=${BASH_REMATCH[1]}
    if ! grep -Eq "^[[:space:]]*(export[[:space:]]+)?${key}[[:space:]]*=" .env; then
        if [[ -s .env && -n "$(tail -c 1 .env)" ]]; then
            printf '\n' >> .env
        fi
        printf '%s\n' "$line" >> .env
    fi
done < .env.example
for key in postgres_password delivery_service_key telegram_webhook_secret; do
    if [[ ! -e secrets/$key ]]; then
        openssl rand -base64 32 | tr '+/' '_-' | tr -d '=\r\n' > "secrets/$key"
    fi
done
touch secrets/{previous_service_key,telegram_bot_token}
if [[ ! -s secrets/telegram_bot_token ]]; then
    echo "Fill secrets/telegram_bot_token and set BOT_USERNAME in .env before startup."
fi
# Compose bind mounts retain host permissions. Only the owner can traverse this directory.
chmod 644 secrets/{previous_service_key,telegram_bot_token,postgres_password,delivery_service_key,telegram_webhook_secret}
cd certificates
if [[ ! -e ca.crt && ! -e ca.key ]]; then
    openssl req -x509 -newkey rsa:3072 -nodes -days 3650 -subj '/CN=K.Alert local CA' \
        -addext 'basicConstraints=critical,CA:TRUE' -addext 'keyUsage=critical,keyCertSign,cRLSign' \
        -keyout ca.key -out ca.crt
fi
issue() {
    local name=$1 host=$2
    if [[ ! -e $name.crt && ! -e $name.key ]]; then
        openssl req -new -newkey rsa:2048 -nodes -subj "/CN=$host" -keyout "$name.key" -out "$name.csr"
        printf 'subjectAltName=DNS:%s\nextendedKeyUsage=serverAuth\nbasicConstraints=CA:FALSE\n' "$host" > "$name.ext"
        openssl x509 -req -in "$name.csr" -CA ca.crt -CAkey ca.key -CAcreateserial \
            -days 365 -extfile "$name.ext" -out "$name.crt"
    fi
    test -s "$name.key"
    openssl x509 -in "$name.crt" -checkend 0 -noout
    chmod 644 "$name.crt" "$name.key"
}
issue api api
issue public localhost
chmod 644 ca.crt
openssl verify -CAfile ca.crt -verify_hostname api api.crt
