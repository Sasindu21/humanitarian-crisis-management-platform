"""Generate the Postman collection and endpoint reference from the live OpenAPI document.

Usage: python scripts/openapi-to-postman.py <openapi.json> <collection.json> <endpoints.md>
The OpenAPI document is served in Development at http://localhost:5110/openapi/v1.json.
"""
import json
import sys

spec_path, collection_path, markdown_path = sys.argv[1:4]
spec = json.load(open(spec_path, encoding='utf-8'))
schemas = spec.get('components', {}).get('schemas', {})
NO_AUTH = {'/api/auth/login', '/api/auth/register', '/api/auth/forgot-password', '/api/auth/reset-password'}


def resolve(schema, depth=0):
    """Build a minimal example value from a JSON schema."""
    if not isinstance(schema, dict) or depth > 6:
        return None
    if '$ref' in schema:
        return resolve(schemas.get(schema['$ref'].split('/')[-1], {}), depth + 1)
    for key in ('oneOf', 'anyOf', 'allOf'):
        if key in schema:
            options = [s for s in schema[key] if s.get('type') != 'null']
            return resolve(options[0] if options else {}, depth + 1)
    kind = schema.get('type')
    if isinstance(kind, list):
        kind = next((k for k in kind if k != 'null'), None)
    if 'enum' in schema:
        return schema['enum'][0]
    if kind == 'object' or 'properties' in schema:
        return {name: resolve(value, depth + 1) for name, value in schema.get('properties', {}).items()}
    if kind == 'array':
        return [resolve(schema.get('items', {}), depth + 1)]
    if kind in ('integer', 'number'):
        return 0
    if kind == 'boolean':
        return False
    if kind == 'string':
        examples = {'date-time': '2026-11-25T08:00:00Z', 'date': '2026-11-25', 'email': 'person@example.invalid'}
        return examples.get(schema.get('format'), '')
    return None


LOGIN_TESTS = [
    "pm.test('login succeeded', () => pm.response.to.have.status(200));",
    "const body = pm.response.json();",
    "pm.collectionVariables.set('token', body.accessToken);",
    "pm.test('JWT carries role claims', () => {",
    "  const payload = body.accessToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');",
    "  const claims = JSON.parse(atob(payload));",
    "  pm.expect([].concat(claims.role || [])).to.not.be.empty;",
    "});",
]
DEFAULT_TESTS = ["pm.test('no server error', () => pm.expect(pm.response.code).to.be.below(500));"]

folders, rows = {}, []
for path, operations in spec['paths'].items():
    for method, op in operations.items():
        if method not in ('get', 'post', 'put', 'delete', 'patch'):
            continue
        parts = [p for p in path.split('/') if p]
        area = parts[1] if len(parts) > 1 and parts[0] == 'api' else (parts[0] if parts else 'root')
        summary = op.get('summary') or op.get('operationId') or f'{method.upper()} {path}'
        postman_path = [p.replace('{', ':').replace('}', '') for p in parts]
        query = [{'key': p['name'], 'value': '', 'disabled': not p.get('required', False)}
                 for p in op.get('parameters', []) if p.get('in') == 'query']
        variables = [{'key': p['name'], 'value': '1'} for p in op.get('parameters', []) if p.get('in') == 'path']
        request = {
            'method': method.upper(),
            'header': [],
            'url': {'raw': '{{baseUrl}}/' + '/'.join(postman_path), 'host': ['{{baseUrl}}'],
                    'path': postman_path, 'query': query, 'variable': variables},
            'description': op.get('description', summary),
        }
        content = op.get('requestBody', {}).get('content', {})
        if 'application/json' in content:
            request['header'].append({'key': 'Content-Type', 'value': 'application/json'})
            example = resolve(content['application/json'].get('schema', {}))
            if path == '/api/auth/login':
                example = {'email': '{{email}}', 'password': '{{password}}'}
            request['body'] = {'mode': 'raw', 'raw': json.dumps(example, indent=2),
                               'options': {'raw': {'language': 'json'}}}
        elif 'multipart/form-data' in content:
            # File uploads (evidence): Postman's form-data body with a file field to choose locally.
            fields = content['multipart/form-data'].get('schema', {})
            fields = schemas.get(fields['$ref'].split('/')[-1], fields) if '$ref' in fields else fields
            names = list(fields.get('properties', {}).keys()) or ['file']
            request['body'] = {'mode': 'formdata', 'formdata': [
                {'key': name, 'type': 'file', 'src': []} for name in names]}
        if path in NO_AUTH or path.startswith('/health'):
            request['auth'] = {'type': 'noauth'}
        tests = LOGIN_TESTS if path == '/api/auth/login' else DEFAULT_TESTS
        item = {'name': f'{method.upper()} {path} · {summary}', 'request': request,
                'event': [{'listen': 'test', 'script': {'type': 'text/javascript', 'exec': tests}}]}
        folders.setdefault(area, []).append(item)
        rows.append((area, method.upper(), path, summary))

collection = {
    'info': {
        'name': 'HUMANAID API',
        'schema': 'https://schema.getpostman.com/json/collection/v2.1.0/collection.json',
        'description': 'Generated from /openapi/v1.json by scripts/openapi-to-postman.py. Run "POST /api/auth/login" '
                       'first; it stores the JWT in {{token}}. Set email and password in a local Postman environment '
                       'only and never commit them.',
    },
    'auth': {'type': 'bearer', 'bearer': [{'key': 'token', 'value': '{{token}}', 'type': 'string'}]},
    'variable': [{'key': 'baseUrl', 'value': 'http://localhost:5110'}, {'key': 'token', 'value': ''},
                 {'key': 'email', 'value': ''}, {'key': 'password', 'value': ''}],
    'item': [{'name': name, 'item': sorted(items, key=lambda i: i['name'])} for name, items in sorted(folders.items())],
}
with open(collection_path, 'w', encoding='utf-8', newline='\n') as handle:
    json.dump(collection, handle, indent=2, ensure_ascii=False)
    handle.write('\n')

with open(markdown_path, 'w', encoding='utf-8', newline='\n') as md:
    md.write('<!-- Generated by scripts/openapi-to-postman.py from /openapi/v1.json. Do not edit by hand. -->\n')
    md.write(f'# Endpoint reference\n\n{len(rows)} operations. Roles for each area are listed in '
             '[API.md](API.md#permission-matrix).\n')
    current = None
    for area, method, path, summary in sorted(rows):
        if area != current:
            md.write(f'\n## {area}\n\n| Method | Path | Summary |\n|---|---|---|\n')
            current = area
        md.write(f'| {method} | `{path}` | {summary.replace("|", "/")} |\n')
print(len(rows), 'operations,', len(folders), 'folders')
