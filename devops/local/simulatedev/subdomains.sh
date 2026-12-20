#!/usr/bin/env bash
set -euo pipefail
umask 077

case "${1:-}" in
  up|down) action="$1" ;;
  *) echo "Usage: $0 up|down" >&2; exit 2 ;;
esac

cd "$(dirname "${BASH_SOURCE[0]}")"
hosts_file=/etc/hosts
begin='# >>> QUERIFY LOCAL SUBDOMAINS >>>'
end='# <<< QUERIFY LOCAL SUBDOMAINS <<<'
tmp="$(mktemp)"
trap 'rm -f "$tmp"' EXIT

# Refuse malformed markers rather than removing unrelated host mappings.
awk -v begin="$begin" -v end="$end" '
  $0 == begin { if (inside || seen) exit 1; inside=1; seen=1; next }
  $0 == end { if (!inside) exit 1; inside=0; next }
  !inside { print }
  END { if (inside) exit 1 }
' "$hosts_file" > "$tmp" || { echo "Check the Querify hosts markers." >&2; exit 1; }

if [[ "$action" == up ]]; then
  printf '%s\n' "$begin" >> "$tmp"
  cat hosts >> "$tmp"
  printf '%s\n' "$end" >> "$tmp"
  mkdir -p runtime/certs
  if [[ ! -e runtime/certs/local.crt && ! -e runtime/certs/local.key ]]; then
    names="$(awk '{ print "DNS:" $2 }' hosts | paste -sd, -)"
    openssl req -x509 -newkey rsa:2048 -nodes -days 365 \
      -subj '/CN=dev.portal.querify.net' -addext "subjectAltName=$names" \
      -keyout runtime/certs/local.key -out runtime/certs/local.crt
  elif [[ ! -s runtime/certs/local.crt || ! -s runtime/certs/local.key ]]; then
    echo "Provide both local.crt and local.key or move the incomplete pair out of runtime/certs." >&2
    exit 1
  fi
  docker compose -f compose.yml up -d --force-recreate --wait
else
  docker compose -f compose.yml down
fi

if ! cmp -s "$tmp" "$hosts_file"; then
  mkdir -p runtime/hosts-backups
  backup="$(mktemp "runtime/hosts-backups/hosts.$(date +%Y%m%d-%H%M%S).XXXXXX")"
  cp "$hosts_file" "$backup"
  if [[ -w "$hosts_file" ]]; then
    cat "$tmp" > "$hosts_file"
  else
    sudo tee "$hosts_file" < "$tmp" > /dev/null
  fi
fi
