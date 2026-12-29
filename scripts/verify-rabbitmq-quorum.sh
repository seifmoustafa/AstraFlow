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
work=$(mktemp -d)
cleanup() {
    for id in "${containers[@]}"; do docker rm -fv "$id" >/dev/null || true; done
    rm -f "$work"/{ready,elected,delivered,verified,committed,minority,unconfirmed,restored,quorum-receipts.json,quorum-receipts.json.lock,quorum-receipts.json.new}
    rmdir "$work"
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
wait_for_marker() {
    for i in {1..90}; do
        [[ -f "$work/$1" ]] && return 0
        kill -0 "$client"
        sleep 1
    done
    echo "No $1 signal from the live client." >&2
    return 1
}
verify_connections() {
    local node=$1
    for i in {1..45}; do
        if api "$node" connections | jq -e --arg node "rabbit@$node" '
            [.[] | select(.client_properties.connection_name == "astraflow-live-switch") | .node]
            == [$node, $node]' >/dev/null &&
            api "$node" queues/astraflow-demo/live-switch | jq -e '
                .consumers == 1 and .messages_ready == 0 and .messages_unacknowledged == 0 and
                .messages == 0' >/dev/null; then
            echo "Verified two live connections on rabbit@$node and one active consumer with settled work."
            return 0
        fi
        sleep 1
    done
    api "$node" connections | jq '[.[] | select(.client_properties.connection_name == "astraflow-live-switch") | .node]'
    api "$node" queues/astraflow-demo/live-switch | jq '{consumers, messages, messages_ready, messages_unacknowledged}'
    echo "Could not verify live connections and settlement on rabbit@$node." >&2
    return 1
}
RABBITMQ_PORT=$(port "${leader#rabbit@}" 5672)
dotnet examples/Messaging/bin/Release/net10.0/Messaging.dll --switch "$(port "$survivor" 5672)" "$work" &
client=$!
wait_for_marker ready
verify_connections "${leader#rabbit@}"
echo "Stopping confirmed quorum leader $leader with all three replicas online."
docker kill "${containers[${leader#rabbit@}]}" >/dev/null
replacement=$(wait_for_leader "$survivor" "$leader" 2)
echo "Elected $replacement with two replicas online."
touch "$work/elected"
wait_for_marker delivered
verify_connections "$survivor"
touch "$work/verified"
wait "$client"
RABBITMQ_PORT=$(port "$survivor" 5672)
"${probe[@]}" recover af-quorum

# Hold one connection on the elected node, remove its only remaining voting peer,
# then restore that same peer with its on-disk state intact.
remaining=${replacement#rabbit@}
for node in af1 af2 af3; do
    if [[ rabbit@$node != "$leader" && $node != "$remaining" ]]; then follower=$node; fi
done
RABBITMQ_PORT=$(port "$remaining" 5672)
dotnet examples/Messaging/bin/Release/net10.0/Messaging.dll --majority "$work" &
client=$!
wait_for_marker committed
echo "Stopping rabbit@$follower after confirmation on $replacement."
docker kill "${containers[$follower]}" >/dev/null
for node in af1 af2 af3; do
    state=$(docker inspect -f '{{.State.Running}}' "${containers[$node]}")
    if [[ $node == "$remaining" ]]; then [[ $state == true ]]; else [[ $state == false ]]; fi
done
touch "$work/minority"
wait_for_marker unconfirmed
docker start "${containers[$follower]}" >/dev/null
restored=$(wait_for_leader "$remaining" "$leader" 2)
echo "Restored majority with leader $restored."
touch "$work/restored"
wait "$client"
