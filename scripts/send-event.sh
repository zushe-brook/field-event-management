#!/usr/bin/env bash
# Sends one signed demo event to the Agent, as a field source would.
# Usage: scripts/send-event.sh ["Title"] [Priority]
set -euo pipefail
cd "$(dirname "$0")/.."
set -a; source .env; set +a

title="${1:-Pump pressure low}"
priority="${2:-High}"
now=$(date -u +%Y-%m-%dT%H:%M:%SZ)
body=$(printf '{"eventId":"%s","title":"%s","priority":"%s","occurredAt":"%s","location":{"latitude":31.7683,"longitude":35.2137,"description":"Station 4"}}' \
  "demo-$(date +%s)-$RANDOM" "$title" "$priority" "$now")
ts=$(date +%s)
sig=$(printf '%s.%s' "$ts" "$body" | openssl dgst -sha256 -hmac "$SOURCE_SECRET" -hex | sed 's/^.* //')

curl -sS -i -X POST http://localhost:5080/events \
  -H "Content-Type: application/json" -H "X-Source-Id: sensor-12" -H "X-Timestamp: $ts" -H "X-Signature: $sig" \
  --data-raw "$body"
echo
