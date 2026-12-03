"""Shared fal access for the art scripts: the key, the sign-in flow and the request queue.

Only Python's standard library is used. The key is read from FAL_KEY or art/.env (git-ignored) and never printed.
"""

import base64
import json
import os
import shutil
import stat
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
ENV_FILE = os.path.join(HERE, ".env")
STATE_DIR = os.path.join(HERE, ".fal")

QUEUE = "https://queue.fal.run"
FAL_HOSTS = ("fal.run", "fal.ai", "fal.media")


# ---------------------------------------------------------------- key

def load_key():
    if os.environ.get("FAL_KEY"):
        return os.environ["FAL_KEY"]
    if os.path.exists(ENV_FILE):
        for line in open(ENV_FILE):
            name, _, value = line.strip().partition("=")
            if name == "FAL_KEY":
                return value.strip().strip("'\"")
    return None


def require_key(script):
    key = load_key()
    if not key:
        sys.exit(f"No fal key yet. Run: python3 art/{script} --connect")
    return key


def _env_file_problem():
    """art/.env must not be tracked by git, must be ignored, and must not be a symlink."""
    if os.path.islink(ENV_FILE):
        return "art/.env is a symlink"
    tracked = subprocess.run(["git", "ls-files", "--error-unmatch", ENV_FILE], cwd=ROOT, capture_output=True)
    if tracked.returncode == 0:
        return "art/.env is tracked by git"
    ignored = subprocess.run(["git", "check-ignore", "-q", ENV_FILE], cwd=ROOT, capture_output=True)
    if ignored.returncode != 0:
        return "art/.env isn't ignored by git"
    return None


def _post_json(url, body):
    req = urllib.request.Request(url, data=json.dumps(body).encode(), method="POST",
                                 headers={"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            return r.status, r.read()
    except urllib.error.HTTPError as e:
        return e.code, e.read()
    except urllib.error.URLError:
        return 0, b""


def connect():
    """fal's agent-connect flow: you approve in the browser, and the key is written to art/.env, never shown."""
    if load_key():
        print("A fal key is already set up (FAL_KEY or art/.env). Nothing to do.")
        return
    problem = _env_file_problem()
    if problem:
        sys.exit(f"Can't write the key: {problem}.")
    status, body = _post_json("https://fal.ai/api/agent-connect", {"name": "Nightglass"})
    if status != 200:
        sys.exit(f"Couldn't start the fal sign-in ({status}): {body[:300].decode(errors='replace')}")
    start = json.loads(body)
    print("\nOpen this link, check the page shows the same code, sign in or sign up if needed, and click Approve:\n")
    print(f"    {start['verification_uri_complete']}")
    print(f"    Code: {start['user_code']}\n")
    print("The key goes to the account chosen in the menu at the top of that page. Waiting (up to 10 minutes)…")
    deadline = time.time() + 11 * 60
    while time.time() < deadline:
        status, body = _post_json("https://fal.ai/api/agent-connect/token", {"device_code": start["device_code"]})
        if status == 200:
            line = body.decode().strip()
            if not line.startswith("FAL_KEY="):
                sys.exit("fal answered, but not with a key. Create one at https://fal.ai/dashboard/keys instead.")
            fd = os.open(ENV_FILE, os.O_WRONLY | os.O_CREAT | os.O_APPEND, 0o600)
            with os.fdopen(fd, "a") as f:
                f.write(line + "\n")
            os.chmod(ENV_FILE, stat.S_IRUSR | stat.S_IWUSR)
            print("Key saved to art/.env (git-ignored, readable only by you). It shows as 'Nightglass (agent)' at "
                  "https://fal.ai/dashboard/keys.")
            return
        if status == 410:
            sys.exit("The request was declined or the link expired. Run --connect again to start over.")
        if status in (202, 429, 0) or status >= 500:
            time.sleep(3)
            continue
        sys.exit(f"fal answered {status}: {body[:300].decode(errors='replace')}")
    sys.exit("Timed out waiting for approval. Run --connect again to start over.")


# ---------------------------------------------------------------- requests

def fal_url(url):
    host = urllib.parse.urlparse(url).hostname or ""
    if not any(host == h or host.endswith("." + h) for h in FAL_HOSTS):
        raise RuntimeError(f"Unexpected address from fal: {host}")
    return url


def call(url, key, body=None):
    headers = {"Authorization": f"Key {key}"}
    if body is None:
        req = urllib.request.Request(fal_url(url), headers=headers)
    else:
        req = urllib.request.Request(fal_url(url), data=json.dumps(body).encode(), method="POST",
                                     headers={**headers, "Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=120) as r:
            return r.status, json.loads(r.read() or b"{}")
    except urllib.error.HTTPError as e:
        raw = e.read()
        try:
            return e.code, json.loads(raw)
        except ValueError:
            return e.code, {"detail": raw[:300].decode(errors="replace")}
    except urllib.error.URLError as e:
        sys.exit(f"Couldn't reach fal ({e.reason}). Check your connection and run again.")


def data_uri(path):
    kind = "jpeg" if path.lower().endswith((".jpg", ".jpeg")) else "png"
    return f"data:image/{kind};base64," + base64.b64encode(open(path, "rb").read()).decode()


class Log:
    """Submitted requests, kept in art/.fal/<name>.json so an interrupted run waits on them instead of paying twice."""

    def __init__(self, name):
        self.path = os.path.join(STATE_DIR, f"{name}.json")
        self.jobs = json.load(open(self.path)) if os.path.exists(self.path) else {}

    def save(self):
        os.makedirs(STATE_DIR, exist_ok=True)
        json.dump(self.jobs, open(self.path, "w"), indent=2)

    def forget(self, job):
        self.jobs.pop(job, None)
        self.save()


def submit(model, body, key, log, job):
    """Queue a request once. Returns False if it failed; a failed or unclear submit is never resent automatically."""
    status, res = call(f"{QUEUE}/{model}", key, body)
    if status == 403:
        sys.exit(f"fal refused the request (403): {res.get('detail', res)}. "
                 "If it says the balance is exhausted, add credits at https://fal.ai/dashboard/usage-billing/credits.")
    if status not in (200, 201, 202) or "request_id" not in res:
        log.jobs[job] = {"error": f"{status}: {res}"}
        log.save()
        print(f"  {job}: submit failed ({status}): {res.get('detail', res)}")
        print(f"  Not retried. Run again with --force to try again (billed again).")
        return False
    log.jobs[job] = {"request_id": res["request_id"], "status_url": fal_url(res["status_url"]),
                     "response_url": fal_url(res["response_url"])}
    log.save()
    return True


def wait(key, log, job):
    """Wait for a queued request and return its result, or None if it failed."""
    entry = log.jobs[job]
    while True:
        status, res = call(entry["status_url"], key)
        if status not in (200, 202):
            print(f"  {job}: status check failed ({status}): {res}")
            return None
        if res.get("status") == "COMPLETED":
            break
        time.sleep(3)
    status, res = call(entry["response_url"], key)
    if status != 200:
        entry["error"] = f"{status}: {res}"
        log.save()
        print(f"  {job}: failed ({status}): {res.get('detail', res)}")
        return None
    return res


def download(url, out):
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with urllib.request.urlopen(fal_url(url), timeout=300) as r, open(out, "wb") as f:
        shutil.copyfileobj(r, f)
