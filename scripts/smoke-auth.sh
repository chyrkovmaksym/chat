#!/usr/bin/env bash
set -euo pipefail

BASE="${BASE_URL:-http://localhost:5050}"

echo "Register alice..."
REG=$(curl -s -X POST "$BASE/api/auth/register" \
  -H "Content-Type: application/json" \
  -d '{"username":"alice","password":"password123"}')
echo "$REG"

ACCESS=$(echo "$REG" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])" 2>/dev/null || true)
if [ -z "$ACCESS" ]; then
  echo "Login alice..."
  REG=$(curl -s -X POST "$BASE/api/auth/login" \
    -H "Content-Type: application/json" \
    -d '{"username":"alice","password":"password123"}')
  echo "$REG"
  ACCESS=$(echo "$REG" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")
fi

REFRESH=$(echo "$REG" | python3 -c "import sys,json; print(json.load(sys.stdin)['refreshToken'])")

echo "Refresh token..."
NEW=$(curl -s -X POST "$BASE/api/auth/refresh" \
  -H "Content-Type: application/json" \
  -d "{\"refreshToken\":\"$REFRESH\"}")
echo "$NEW"

echo "Smoke REST OK. Test WebSocket with access_token query param using docs/PROTOCOL.md"
