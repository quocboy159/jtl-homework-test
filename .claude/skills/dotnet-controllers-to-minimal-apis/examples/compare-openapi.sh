#!/usr/bin/env bash
# Compare two OpenAPI documents operation by operation: paths, verbs, operationId, tags,
# parameters, request content types, response codes, content types and schema refs.
# Usage: compare-openapi.sh before.json after.json [--full]
#   Capture before.json from the running app BEFORE you touch the controller:
#     curl -s http://localhost:5000/openapi/v1.json > before.json      (Microsoft.AspNetCore.OpenApi)
#     curl -s http://localhost:5000/swagger/v1/swagger.json > before.json   (Swashbuckle)
#   --full also diffs the whole documents with sorted keys (schemas, descriptions).
# Exit code 0 = no difference. Needs bash and python3.
set -euo pipefail

if [[ $# -lt 2 ]]; then
	echo "usage: $0 before.json after.json [--full]" >&2
	exit 2
fi

summarize() {
	python3 - "$1" <<'PY'
import json, sys

doc = json.load(open(sys.argv[1]))
print("openapi", doc.get("openapi") or doc.get("swagger"))
for path, ops in sorted(doc.get("paths", {}).items()):
    for verb, op in sorted(ops.items()):
        if not isinstance(op, dict) or "responses" not in op:
            continue
        print(f"{verb.upper()} {path}")
        print(f"  operationId: {op.get('operationId')}")
        print(f"  tags: {op.get('tags')}")
        if "security" in op:
            print(f"  security: {json.dumps(op['security'], sort_keys=True)}")
        for p in sorted(op.get("parameters", []), key=lambda x: (x.get("in", ""), x.get("name", ""))):
            print(f"  param: {p.get('in')} {p.get('name')} required={p.get('required', False)}")
        body = op.get("requestBody") or {}
        for ct, c in sorted((body.get("content") or {}).items()):
            schema = c.get("schema") or {}
            print(f"  body: {ct} {schema.get('$ref', json.dumps(schema, sort_keys=True))} required={body.get('required', False)}")
        for code, r in sorted(op["responses"].items()):
            content = r.get("content") or {}
            if not content:
                print(f"  {code}: (no content)")
            for ct, c in sorted(content.items()):
                schema = c.get("schema") or {}
                print(f"  {code}: {ct} {schema.get('$ref', json.dumps(schema, sort_keys=True))}")
PY
}

status=0
diff -u <(summarize "$1") <(summarize "$2") || status=1

if [[ "${3:-}" == "--full" ]]; then
	diff -u <(python3 -m json.tool --sort-keys "$1") <(python3 -m json.tool --sort-keys "$2") || status=1
fi

if [[ $status -eq 0 ]]; then
	echo "OpenAPI documents match."
fi
exit $status
