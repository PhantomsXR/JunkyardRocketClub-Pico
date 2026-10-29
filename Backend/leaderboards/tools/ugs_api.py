"""Development-only UGS administration. Credentials never live in the repository."""
import base64
import json
import os
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import Request, urlopen

PROJECT = '8cce2e85-f8f6-46b1-93e1-c7678efd2e35'
ENVIRONMENT = '0ee7403f-c8a5-4fd7-8d68-c8fd76078c76'
ENVIRONMENT_NAME = 'development'

def request(method, url, body=None, *, token=None, environment_name=ENVIRONMENT_NAME):
    headers = {'Content-Type': 'application/json', 'UnityEnvironment': environment_name}
    if token:
        headers['Authorization'] = 'Bearer ' + token
    else:
        location = Path(os.environ.get('JRC_UGS_CREDENTIAL_FILE', str(Path(__file__).resolve().parents[3] / '.local/leaderboard/service-account.json')))
        if location.stat().st_mode & 0o077:
            raise RuntimeError('Credential file must be owner-only (0600)')
        credentials = json.loads(location.read_text())
        pair = (credentials['keyId'] + ':' + credentials['secret']).encode()
        headers['Authorization'] = 'Basic ' + base64.b64encode(pair).decode()
    payload = None if body is None else json.dumps(body, ensure_ascii=False).encode()
    try:
        with urlopen(Request(url, payload, headers, method=method), timeout=25) as response:
            raw = response.read()
            return response.status, json.loads(raw) if raw else None
    except HTTPError as error:
        # Never include headers, token or the entire request body in diagnostics.
        raw = error.read().decode()
        try: value = json.loads(raw)
        except ValueError: value = {'detail': raw[:500]}
        return error.code, value

def admin(service, suffix='', *, environment=ENVIRONMENT):
    return f'https://services.api.unity.com/{service}/v1/projects/{PROJECT}/environments/{environment}{suffix}'

def cloud_save(suffix=''):
    return f'https://cloud-save.services.api.unity.com/v1/data/projects/{PROJECT}{suffix}'

if __name__ == '__main__':
    for service, suffix in [('cloud-code', '/scripts'), ('leaderboards', '/leaderboards')]:
        status, value = request('GET', admin(service, suffix))
        print(service, status, json.dumps(value, ensure_ascii=False))

def save_admin(suffix='', *, environment=ENVIRONMENT):
    return f'https://services.api.unity.com/cloud-save/v1/data/projects/{PROJECT}/environments/{environment}{suffix}'
