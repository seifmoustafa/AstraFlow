#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build examples/Messaging -c Release
dotnet build examples/Messaging/Recovery -c Release
frameworks=(net10.0)
checkout_matrix=false
if [[ ${CHECKOUT_MATRIX:-false} == true ]]; then
    frameworks=(net8.0 net9.0 net10.0)
    checkout_matrix=true
fi
dotnet build examples/NativeCheckout -c Release -p:CheckoutMatrix="$checkout_matrix"
export RABBITMQ_USER=astra_probe
RABBITMQ_PASSWORD=$(openssl rand -hex 24)
export RABBITMQ_PASSWORD
work=$(mktemp -d)
# Docker can allocate a new ephemeral host port when restarting a container.
# Bind explicitly so the already-running client reconnects to the same address.
RABBITMQ_PORT=$(python3 -c 'import socket
with socket.socket() as s:
    s.bind(("127.0.0.1", 0))
    print(s.getsockname()[1])')
export RABBITMQ_PORT
broker=$(docker run -d -p "127.0.0.1:$RABBITMQ_PORT:5672" -e RABBITMQ_DEFAULT_USER="$RABBITMQ_USER" \
    -e RABBITMQ_DEFAULT_PASS="$RABBITMQ_PASSWORD" -e RABBITMQ_DEFAULT_VHOST=astraflow-demo rabbitmq:4.4.2)
cleanup() {
    docker rm -fv "$broker" >/dev/null
    rm -f "$work"/{ready,checkout-ready,checkout-ready.offline} "$work"/*.db{,-shm,-wal,-journal}
    rmdir "$work"
}
trap cleanup EXIT

wait_for_broker() {
    for i in {1..60}; do
        if python3 - "$RABBITMQ_PORT" <<'PY'
import socket
import sys

try:
    with socket.create_connection(("127.0.0.1", int(sys.argv[1])), timeout=2) as client:
        client.sendall(b"AMQP\x00\x00\x09\x01")
        # AMQP 0-9-1 connection.start method frame on channel zero.
        frame = client.recv(11, socket.MSG_WAITALL)
        sys.exit(0 if frame[:3] == b"\x01\x00\x00" and frame[7:] == b"\x00\x0a\x00\x0a" else 1)
except OSError:
    sys.exit(1)
PY
        then return 0; fi
        if [[ $(docker inspect -f '{{.State.Running}}' "$broker") != true ]]; then break; fi
        sleep 1
    done
    docker logs --tail 50 "$broker" 2>&1 | sed "s/$RABBITMQ_PASSWORD/[redacted]/g"
    return 1
}
wait_for_broker
probe=(dotnet run --project examples/Messaging -c Release --no-build --)
worker=(dotnet run --project examples/Messaging/Recovery -c Release --no-build --)
"${probe[@]}" --rabbitmq
"${probe[@]}" --verify
"${probe[@]}" --load 1000 4
for tfm in "${frameworks[@]}"; do
    echo "Checking native checkout and UTF-8 limits on $tfm"
    dotnet exec --roll-forward LatestPatch "examples/NativeCheckout/bin/Release/$tfm/NativeCheckout.dll" --rabbitmq
done
scenarios=(cancel before-delete after-delete)
for scenario in "${scenarios[@]}"; do
    status=0
    "${worker[@]}" crash "$work/$scenario.db" "$scenario" || status=$?
    [[ $status == 73 ]] || { echo "Unexpected $scenario worker exit $status" >&2; exit 1; }
done
"${probe[@]}" --reconnect "$work/ready" &
client=$!
dotnet exec --roll-forward LatestPatch examples/NativeCheckout/bin/Release/net10.0/NativeCheckout.dll --restart "$work/checkout-ready" &
purchase=$!
for i in {1..60}; do
    [[ -f "$work/ready" && -f "$work/checkout-ready" ]] && break
    kill -0 "$client"
    kill -0 "$purchase"
    sleep 1
done
[[ -f "$work/ready" && -f "$work/checkout-ready" ]]
docker stop "$broker"
for i in {1..60}; do
    [[ -f "$work/checkout-ready.offline" ]] && break
    kill -0 "$purchase"
    sleep 1
done
[[ -f "$work/checkout-ready.offline" ]]
docker start "$broker"
wait_for_broker
wait "$client"
wait "$purchase"
for scenario in "${scenarios[@]}"; do
    "${worker[@]}" recover "$work/$scenario.db" "$scenario"
done
