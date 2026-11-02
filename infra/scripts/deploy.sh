#!/bin/sh
# Deploys the latest released backend (master) on this server. Jenkins runs it through an SSH key limited to this command.
# The last commit that passed readiness is kept in $HOME/.noddsay-deployed, so a failed deploy is retried on the
# next run even though the clone already moved. Rebuilds only when Backend or infra changed since that commit.
set -eu

repo="$HOME/S15P31A206"
branch=master
state="$HOME/.noddsay-deployed"
ready_url=http://127.0.0.1:8080/actuator/health/readiness

fail() {
    echo "$(date -Is) deploy failed: $*" >&2
    return 1
}

main() {
    exec 9>"$HOME/.noddsay-deploy.lock"
    flock -n 9 || fail "another deploy is running"

    cd "$repo"
    [ "$(git symbolic-ref -q --short HEAD)" = "$branch" ] || fail "clone is not on $branch"
    git diff --quiet HEAD || fail "clone has local changes"
    # fd 9 is closed for git so background maintenance does not hold the lock.
    git fetch -q origin "$branch" 9>&-
    target=$(git rev-parse "origin/$branch")
    git merge -q --ff-only "origin/$branch" 9>&-
    [ "$(git rev-parse HEAD)" = "$target" ] || fail "clone is ahead of origin/$branch"

    deployed=$(cat "$state" 2>/dev/null || true)
    if [ "$deployed" = "$target" ]; then
        echo "$(date -Is) deploy skip: already at $target"
        return 0
    fi
    if [ -n "$deployed" ] && git diff --quiet "$deployed" "$target" -- Backend infra; then
        echo "$target" > "$state"
        echo "$(date -Is) deploy skip: $deployed -> $target has no Backend or infra change"
        return 0
    fi

    cd infra
    old=$(docker image inspect -f '{{.Id}}' noddsay-api:latest 2>/dev/null || true)
    # Build while the old API keeps serving.
    docker compose build
    new=$(docker image inspect -f '{{.Id}}' noddsay-api:latest)
    good=$(docker image inspect -f '{{.Id}}' noddsay-api:deployed 2>/dev/null || true)
    # :deployed is the last image that passed readiness; :previous is the good image before it, kept for rollback.
    # Failed or identical (cached) builds never move :previous.
    if [ -n "$good" ] && [ "$good" != "$new" ]; then
        docker tag "$good" noddsay-api:previous
    elif [ -z "$good" ] && [ -n "$old" ] && [ "$old" != "$new" ] \
        && ! docker image inspect noddsay-api:previous >/dev/null 2>&1; then
        docker tag "$old" noddsay-api:previous
    fi
    # Back up right before Flyway migrates on start.
    "$repo/infra/scripts/backup-db.sh"
    docker compose up -d

    deadline=$(($(date +%s) + 180))
    until curl -fsS -m 5 "$ready_url" >/dev/null 2>&1; do
        if [ "$(date +%s)" -ge "$deadline" ]; then
            docker compose logs --no-color --tail 80 api >&2
            fail "API not ready 3 minutes after start ($target)"
        fi
        sleep 5
    done
    docker tag noddsay-api:latest noddsay-api:deployed
    echo "$target" > "$state"
    echo "$(date -Is) deploy ok ${deployed:-none} -> $target"
}

# The whole call stays on one line: git may replace this file while it runs.
main "$@"; exit $?
