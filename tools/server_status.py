"""Hoon Town live server status.

Asks Unity's Lobby service how many players are in each public server (the same
numbers the game's Servers page shows), then posts them to Discord by editing one
message through a webhook. Run by .github/workflows/server-status.yml.

Env: UNITY_PROJECT_ID (required), DISCORD_STATUS_WEBHOOK (optional: without it the
numbers are only printed), STATE_DIR (where the session token and message id live
between runs).
"""
import json, os, sys, time, urllib.request, urllib.error
from datetime import datetime, timezone, timedelta

SERVERS = ["Tokyo", "Osaka", "Yokohama", "Hakone", "Gunma", "Ebisu"]   # same order as the game
MAX_PER_SERVER = 16
PROJECT = os.environ["UNITY_PROJECT_ID"]
HOOK = os.environ.get("DISCORD_STATUS_WEBHOOK", "").strip()
STATE_DIR = os.environ.get("STATE_DIR", ".status-state")
STATE = os.path.join(STATE_DIR, "state.json")
UA = "HoonTownStatus/1.0 (+https://github.com/Dappermanphoto/Hoon-Town)"


def call(method, url, body=None, headers=None):
    h = {"Content-Type": "application/json", "User-Agent": UA}
    h.update(headers or {})
    data = None if body is None else json.dumps(body).encode()
    req = urllib.request.Request(url, data=data, headers=h, method=method)
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            raw = r.read()
            return r.status, (json.loads(raw) if raw else {})
    except urllib.error.HTTPError as e:
        raw = e.read()
        try:
            return e.code, json.loads(raw)
        except Exception:
            return e.code, {"raw": raw[:300].decode("utf-8", "replace")}


def load_state():
    try:
        with open(STATE) as f:
            return json.load(f)
    except Exception:
        return {}


def save_state(s):
    os.makedirs(STATE_DIR, exist_ok=True)
    with open(STATE, "w") as f:
        json.dump(s, f)


def sign_in(state):
    """Sign in as one reusable anonymous player, so every run is the same player."""
    base = "https://player-auth.services.api.unity.com/v1/authentication"
    hdr = {"ProjectId": PROJECT, "UnityEnvironment": "production"}
    if state.get("session"):
        code, r = call("POST", base + "/session-token", {"sessionToken": state["session"]}, hdr)
        if code == 200 and r.get("idToken"):
            state["session"] = r.get("sessionToken", state["session"])
            return r["idToken"]
        print("session refresh failed (%s), signing in fresh" % code)
    code, r = call("POST", base + "/anonymous", {}, hdr)
    if code != 200 or not r.get("idToken"):
        sys.exit("Unity sign-in failed: %s %s" % (code, r))
    state["session"] = r.get("sessionToken", "")
    return r["idToken"]


def counts(token):
    hdr = {"Authorization": "Bearer " + token, "ProjectId": PROJECT, "UnityEnvironment": "production"}
    found, cont = [], None
    for _ in range(5):
        body = {"count": 100}
        if cont:
            body["continuationToken"] = cont
        for attempt in range(5):
            code, r = call("POST", "https://lobby.services.api.unity.com/v1/query", body, hdr)
            if code != 429:
                break
            time.sleep(2 + 2 * attempt)   # the Lobby service allows only a few queries a second per player
        if code != 200:
            sys.exit("Lobby query failed: %s %s" % (code, r))
        found += r.get("results", [])
        cont = r.get("continuationToken")
        if not cont:
            break
    seen = {n: 0 for n in SERVERS}
    for l in found:
        name, mx = l.get("name", ""), l.get("maxPlayers", 0)
        if name in seen and 0 < mx <= MAX_PER_SERVER:
            seen[name] = max(seen[name], mx - l.get("availableSlots", mx))
    return seen, len(found)


def message(seen):
    total = sum(seen.values())
    pacific = timezone(timedelta(hours=-8))   # PST; Discord's own timestamp below shows each reader's local time
    now = int(time.time())
    dot = "🟢" if total else "⚫"
    lines = ["%s **%d player%s online right now**" % (dot, total, "" if total == 1 else "s"), ""]
    for n in SERVERS:
        c = seen[n]
        lines.append(("**%s** %d/%d" if c else "%s %d/%d") % (n, c, MAX_PER_SERVER))
    lines += ["", "-# Players in online servers only. Updated <t:%d:R> · checks about every 5 min" % now]
    return "\n".join(lines)


def post(state, text):
    payload = {"content": text, "allowed_mentions": {"parse": []}, "username": "Hoon Town Status"}
    mid = state.get("message")
    if mid:
        code, r = call("PATCH", "%s/messages/%s" % (HOOK, mid), {"content": text, "allowed_mentions": {"parse": []}})
        if code == 200:
            return "edited"
        print("edit failed (%s %s), posting a new message" % (code, r))
    code, r = call("POST", HOOK + "?wait=true", payload)
    if code not in (200, 201):
        sys.exit("Discord post failed: %s %s" % (code, r))
    state["message"] = r["id"]
    return "posted"


def main():
    state = load_state()
    token = sign_in(state)
    save_state(state)   # keep the session even if a later step fails, so the next run is the same player
    time.sleep(1)
    seen, lobbies = counts(token)
    text = message(seen)
    print("lobbies found: %d" % lobbies)
    print(text)
    if HOOK:
        print("discord:", post(state, text))
    else:
        print("discord: no DISCORD_STATUS_WEBHOOK secret yet, nothing posted")
    save_state(state)


if __name__ == "__main__":
    main()
