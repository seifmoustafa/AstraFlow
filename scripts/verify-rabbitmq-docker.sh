#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build examples/Messaging -c Release
dotnet build examples/Messaging/Recovery -c Release
dotnet build examples/NativeCheckout -c Release
export RABBITMQ_USER=astra_probe
RABBITMQ_PASSWORD=$(openssl rand -hex 24)
export RABBITMQ_PASSWORD
work=$(mktemp -d)
broker=$(docker run -d -p 127.0.0.1::5672 -e RABBITMQ_DEFAULT_USER="$RABBITMQ_USER" \
    -e RABBITMQ_DEFAULT_PASS="$RABBITMQ_PASSWORD" -e RABBITMQ_DEFAULT_VHOST=astraflow-demo rabbitmq:4.4.2)
cleanup() {
    docker rm -fv "$broker" >/dev/null
    rm -f "$work"/{ready,receipts.db,receipts.db-shm,receipts.db-wal}
    rmdir "$work"
}
trap cleanup EXIT
RABBITMQ_PORT=$(docker port "$broker" 5672/tcp | cut -d: -f2)
export RABBITMQ_PORT
wait_for_broker() {
    for i in {1..60}; do
        if docker exec "$broker" rabbitmq-diagnostics -q check_port_connectivity >/dev/null 2>&1; then return; fi
        sleep 1
    done
    return 1
}
wait_for_broker
probe=(dotnet run --project examples/Messaging -c Release --no-build --)
worker=(dotnet run --project examples/Messaging/Recovery -c Release --no-build --)
"${probe[@]}" --rabbitmq
"${probe[@]}" --verify
dotnet run --project examples/NativeCheckout -c Release --no-build -- --rabbitmq
status=0
"${worker[@]}" crash "$work/receipts.db" || status=$?
[[ $status == 73 ]]
"${probe[@]}" --reconnect "$work/ready" &
client=$!
for i in {1..60}; do
    [[ -f "$work/ready" ]] && break
    kill -0 "$client"
    sleep 1
done
[[ -f "$work/ready" ]]
docker restart "$broker"
wait_for_broker
wait "$client"
"${worker[@]}" recover "$work/receipts.db"
