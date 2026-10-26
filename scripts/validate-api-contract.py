"""Validate the draft contract and its synthetic examples; never call an API server."""

from copy import deepcopy
from datetime import datetime, timedelta, timezone
from pathlib import Path
import re

import yaml
from jsonschema.exceptions import ValidationError
from openapi_schema_validator import OAS30Validator
from openapi_spec_validator import validate
from referencing import Registry, Resource
from referencing.jsonschema import DRAFT4


ROOT = Path(__file__).resolve().parents[1]
SPEC = yaml.safe_load((ROOT / "docs/api/openapi.yaml").read_text(encoding="utf-8"))
URI = "urn:nodyssey:api"
REGISTRY = Registry().with_resource(
    URI, Resource.from_contents(SPEC, default_specification=DRAFT4)
)
METHODS = {"get", "post", "put", "delete", "patch", "options", "head", "trace"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def walk(value, path=()):
    if isinstance(value, dict):
        yield path, value
        for key, child in value.items():
            yield from walk(child, (*path, str(key)))
    elif isinstance(value, list):
        for index, child in enumerate(value):
            yield from walk(child, (*path, str(index)))


def pointer(path):
    return "/" + "/".join(part.replace("~", "~0").replace("/", "~1") for part in path)


def resolve(reference):
    require(reference.startswith("#/"), f"Unexpected external reference: {reference}")
    value = SPEC
    for part in reference[2:].split("/"):
        part = part.replace("~1", "/").replace("~0", "~")
        value = value[int(part)] if isinstance(value, list) else value[part]
    return value


def validator(path):
    return OAS30Validator(
        {"$ref": URI + "#" + pointer(path)},
        registry=REGISTRY,
        format_checker=OAS30Validator.FORMAT_CHECKER,
    )


def check_examples():
    count = 0
    for path, node in walk(SPEC):
        if "$ref" in node:
            resolve(node["$ref"])
        if "discriminator" in node:
            for target in node["discriminator"].get("mapping", {}).values():
                resolve(target)
        schema_path = (*path, "schema") if "schema" in node else path
        if "example" in node and ("schema" in node or "type" in node or "$ref" in node):
            validator(schema_path).validate(node["example"])
            count += 1
        if "schema" in node and "examples" in node:
            for example in node["examples"].values():
                validator(schema_path).validate(example["value"])
                count += 1
    for name, schema in SPEC["x-local-events"].items():
        require(resolve(schema["$ref"]).get("example") is not None, f"No example: {name}")
    return count


def operations():
    return {
        operation["operationId"]: (path, method, operation)
        for path, item in SPEC["paths"].items()
        for method, operation in item.items()
        if method in METHODS
    }


def example(operation_id, status=None, name=None):
    operation = operations()[operation_id][2]
    container = operation["requestBody"] if status is None else operation["responses"][str(status)]
    media = container["content"]["application/json"]
    return media["examples"][name]["value"] if name else media["example"]


def check_surface():
    ops = operations()
    actual = {(method.upper(), path) for path, method, _ in ops.values()}
    markdown = (ROOT / "docs/api/mvp-api-contract.md").read_text(encoding="utf-8")
    documented = set(re.findall(r"`(GET|POST|PUT|DELETE|PATCH) (/[^`]+)`", markdown))
    require(actual == documented, f"HTTP table mismatch: {actual ^ documented}")
    for _, _, operation in ops.values():
        for code, response in operation["responses"].items():
            response = resolve(response["$ref"]) if "$ref" in response else response
            require("X-Request-Id" in response.get("headers", {}), "Missing request ID")
            if code == "204":
                require("content" not in response, "204 must not have a body")
    for name in ("createRoom", "createRace", "startRace", "submitResult"):
        require({"$ref": "#/components/parameters/IdempotencyKey"} in ops[name][2]["parameters"], f"Missing idempotency: {name}")
    require({"$ref": "#/components/parameters/RaceToken"} in ops["submitResult"][2]["parameters"], "Missing submission token")
    return len(ops)


def check_rejected_inputs():
    cases = []
    stroke = deepcopy(example("putLogBatch")["events"][0])
    cases.extend([
        ("StrokeLogEvent", dict(stroke, playerSlot=3)),
        ("StrokeLogEvent", dict(stroke, intensity01=1.01)),
        ("StrokeLogEvent", dict(stroke, elapsedMs=-1)),
        ("LogEvent", dict(stroke, type="RAW_VIDEO")),
        ("LogBatch", dict(example("putLogBatch"), videoBase64="not-allowed")),
        ("LogBatch", {"schemaVersion": 1, "events": []}),
        ("SubmitResultRequest", {"durationMs": 0, "logBatchCount": 1}),
        ("SubmitResultRequest", {"durationMs": 100, "logBatchCount": 65}),
        ("SubmitResultRequest", {"durationMs": 100, "logBatchCount": 1, "teamId": "forged-owner"}),
    ])
    for schema, value in cases:
        try:
            validator(("components", "schemas", schema)).validate(value)
        except ValidationError:
            continue
        raise ValueError(f"Invalid input accepted by schema {schema}: {value}")
    return len(cases)


def timestamp(value):
    return datetime.fromisoformat(value.replace("Z", "+00:00"))


def check_flow():
    user = example("registerUser", 201)
    room = example("createRoom", 201)
    selected = example("createRace")
    ready = example("createRace", 201)["race"]
    running = example("startRace", 200)
    course = example("getMapVersion", 200)
    log = example("putLogBatch")
    batch = example("putLogBatch", 200)
    submission = example("submitResult")
    receipt = example("submitResult", 202)
    result = example("getResult", 200, "accepted")
    leaderboard = example("getLeaderboard", 200, "ranked")
    require(user == example("login", 200)["user"], "Login account mismatch")
    require(user["teamId"] == room["teamId"] == ready["teamId"] == result["teamId"], "Team mismatch")
    require(room["roomId"] == ready["roomId"] == running["roomId"], "Room mismatch")
    require(ready["raceId"] == running["raceId"] == receipt["raceId"] == result["raceId"], "Race mismatch")
    require(receipt["resultId"] == result["resultId"], "Result mismatch")
    for field in ("mapId", "mapVersion", "rulesVersion"):
        require(len({item[field] for item in (selected, ready, running, course, result, leaderboard)}) == 1, f"Map snapshot mismatch: {field}")
    require(ready["status"] == "READY" and ready["startedAt"] is None, "Invalid READY sample")
    require(running["status"] == "RUNNING", "Invalid running sample")
    started = timestamp(running["startedAt"])
    deadline = timestamp(running["submissionDeadline"])
    submitted = timestamp(receipt["submittedAt"])
    require(started < timestamp(ready["readyExpiresAt"]), "Start after READY expiry")
    require((deadline - started).total_seconds() * 1000 == sum(running["rules"][key] for key in ("raceTimeoutMs", "submissionGraceMs")), "Deadline mismatch")
    require(started + timedelta(milliseconds=submission["durationMs"]) <= timestamp(batch["receivedAt"]) <= submitted < deadline, "Invalid flow times")
    events = log["events"]
    require([event["sequence"] for event in events] == list(range(len(events))), "Non-contiguous sequence")
    elapsed = [event["elapsedMs"] for event in events]
    require(elapsed == sorted(elapsed) and elapsed[-1] <= submission["durationMs"], "Invalid elapsed times")
    checkpoints = [event["checkpointId"] for event in events if event["type"] == "CHECKPOINT"]
    require(checkpoints == [cp["checkpointId"] for cp in course["checkpoints"]], "Sample checkpoint mismatch")
    require(submission["logBatchCount"] == 1 and batch["batchIndex"] == 0 and batch["eventCount"] == len(events), "Sample batch mismatch")
    strokes = [event for event in events if event["type"] == "STROKE"]
    counts = {f"player{slot}": sum(event["playerSlot"] == slot for event in strokes) for slot in (1, 2)}
    require(counts == result["strokeCounts"], "Stroke statistics mismatch")
    paired = 0
    for direction in ("FORWARD", "BACKWARD"):
        queues = [[event for event in strokes if event["direction"] == direction and event["playerSlot"] == slot] for slot in (1, 2)]
        while all(queues):
            difference = queues[0][0]["elapsedMs"] - queues[1][0]["elapsedMs"]
            if abs(difference) <= running["rules"]["syncWindowMs"]:
                paired += 1
                queues[0].pop(0)
                queues[1].pop(0)
            else:
                queues[0 if difference < 0 else 1].pop(0)
    require(result["syncRate"] == (2 * paired / len(strokes) if strokes else 0), "Sync statistics mismatch")
    rank = leaderboard["entries"][0]
    for key in ("resultId", "teamId", "durationMs", "syncRate", "submittedAt"):
        require(rank[key] == result[key], f"Ranking mismatch: {key}")
    require(timestamp(result["validatedAt"]) <= timestamp(leaderboard["asOf"]), "Ranking before validation")
    start, end = map(timestamp, (leaderboard["periodStart"], leaderboard["periodEnd"]))
    require(start <= submitted < end and end - start == timedelta(days=1), "Daily boundary mismatch")
    require(start.astimezone(timezone(timedelta(hours=9))).hour == 0, "Not Seoul midnight")


def check_links():
    count = 0
    for relative in ("README.md", "docs/README.md", "docs/api/mvp-api-contract.md", "docs/planning/mvp-scope.md"):
        path = ROOT / relative
        for target in re.findall(r"\[[^\]]+\]\(([^)]+)\)", path.read_text(encoding="utf-8")):
            if "://" in target or target.startswith("#"):
                continue
            require((path.parent / target.split("#")[0]).is_file(), f"Broken link in {relative}: {target}")
            count += 1
    return count


if __name__ == "__main__":
    examples = check_examples()
    validate(SPEC)
    operation_count = check_surface()
    negative_count = check_rejected_inputs()
    check_flow()
    links = check_links()
    print(f"PASS: OpenAPI 3.0.3; {operation_count} operations; {examples} examples; {negative_count} rejected inputs; sample flow; {links} local links.")
    print("Contract validation only: no server, Unity build, or physical gameplay tested.")
