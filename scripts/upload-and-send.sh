#!/usr/bin/env bash
set -euo pipefail

BASE="${BASE_URL:-http://localhost:5050}"
USER_NAME="${CHAT_USER:-alice}"
PASSWORD="${CHAT_PASSWORD:-password123}"
FILE_PATH="${1:-}"

if [ -z "$FILE_PATH" ]; then
  echo "Usage: $0 /path/to/file.png"
  exit 1
fi
if [ ! -f "$FILE_PATH" ]; then
  echo "File not found: $FILE_PATH"
  echo "Pass a real path, e.g. $0 ./photo.png"
  exit 1
fi

echo "Login as ${USER_NAME}..."
LOGIN=$(curl -s -X POST "$BASE/api/auth/login" \
  -H "Content-Type: application/json" \
  -d "{\"username\":\"${USER_NAME}\",\"password\":\"${PASSWORD}\"}")

ACCESS=$(echo "$LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])" 2>/dev/null || true)
if [ -z "$ACCESS" ]; then
  echo "Register ${USER_NAME}..."
  LOGIN=$(curl -s -X POST "$BASE/api/auth/register" \
    -H "Content-Type: application/json" \
    -d "{\"username\":\"${USER_NAME}\",\"password\":\"${PASSWORD}\"}")
  ACCESS=$(echo "$LOGIN" | python3 -c "import sys,json; print(json.load(sys.stdin)['accessToken'])")
fi

echo "Access token obtained."
echo "Uploading ${FILE_PATH}..."
UPLOAD=$(curl -s -X POST "$BASE/api/files" \
  -H "Authorization: Bearer ${ACCESS}" \
  -F "file=@${FILE_PATH}")
echo "$UPLOAD"

FILE_ID=$(echo "$UPLOAD" | python3 -c "import sys,json; print(json.load(sys.stdin)['fileId'])")

echo ""
echo "WebSocket group_message example (after join_group):"
echo "{\"v\":2,\"action\":\"group_message\",\"payload\":{\"group\":\"general\",\"message\":\"See attachment\",\"attachmentIds\":[\"${FILE_ID}\"]}}"
echo ""
echo "Download: curl -H \"Authorization: Bearer ${ACCESS}\" ${BASE}/api/files/${FILE_ID} -o out.bin"
