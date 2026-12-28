#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet build examples/Messaging -c Release
probe=(dotnet examples/Messaging/bin/Release/net10.0/Messaging.dll --quorum)
export RABBITMQ_USER=astra_probe
RABBITMQ_PASSWORD=$(openssl rand -hex 24)
export RABBITMQ_PASSWORD
cookie=$(openssl rand -hex 24)
network=$(docker network create "af-quorum-$(openssl rand -hex 8)")
declare -A containers
cleanup() {
    for id in "${containers[@]}"; do docker rm -fv "$id" >/dev/null || true; done
    docker network rm "$network" >/dev/null
}
trap cleanup EXIT
port() { docker port "${containers[$1]}" "$2/tcp" | cut -d: -f2; }
api() {
    curl -fsS --max-time 5 --user "$RABBITMQ_USER:$RABBITMQ_PASSWORD" \
        "http://127.0.0.1:$(port "$1" 15672)/api/$2"
}
for node in af1 af2 af3; do
    containers[$node]=$(docker run -d --network "$network" --network-alias "$node" --hostname "$node" \
        -p 127.0.0.1::5672 -p 127.0.0.1::15672 \
        -e RABBITMQ_ERLANG_COOKIE="$cookie" -e RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS="+S 2:2" \
        -e RABBITMQ_DEFAULT_USER="$RABBITMQ_USER" -e RABBITMQ_DEFAULT_PASS="$RABBITMQ_PASSWORD" \
        -e RABBITMQ_DEFAULT_VHOST=astraflow-demo rabbitmq:4.4.2-management)
    for i in {1..60}; do
        if api "$node" overview >/dev/null 2>&1; then break; fi
        sleep 1
    done
    api "$node" overview >/dev/null
    if [[ $node != af1 ]]; then
        docker exec "${containers[$node]}" rabbitmqctl join_cluster rabbit@af1
    fi
done
for i in {1..60}; do
    if api af1 nodes | jq -e '[.[] | select(.running)] | length == 3' >/dev/null; then break; fi
    sleep 1
done
api af1 nodes | jq -e '[.[] | select(.running)] | length == 3'
export RABBITMQ_PORT
RABBITMQ_PORT=$(port af1 5672)
"${probe[@]}" seed af-quorum
queue=queues/astraflow-demo/af-quorum
wait_for_leader() {
    local node=$1 previous=$2 online=$3
    for i in {1..60}; do
        if api "$node" "$queue" | jq -er --arg old "$previous" --argjson n "$online" '
            select(.type == "quorum" and (.members | length) == 3 and (.online | length) == $n)
            | select(.leader != null and .leader != $old and (.leader as $l | .online | index($l) != null))
            | .leader'; then return 0; fi
        sleep 1
    done
    api "$node" "$queue" | jq '{type, members, online, leader}' >&2
    return 1
}
leader=$(wait_for_leader af1 "" 3)
case "$leader" in
    rabbit@af1) survivor=af2 ;;
    rabbit@af2|rabbit@af3) survivor=af1 ;;
    *) exit 1 ;;
esac
echo "Stopping confirmed quorum leader $leader with all three replicas online."
docker kill "${containers[${leader#rabbit@}]}" >/dev/null
replacement=$(wait_for_leader "$survivor" "$leader" 2)
echo "Elected $replacement with two replicas online."
RABBITMQ_PORT=$(port "$survivor" 5672)
"${probe[@]}" recover af-quorum
