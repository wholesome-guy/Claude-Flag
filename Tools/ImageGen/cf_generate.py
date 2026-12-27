"""
Generate the title art, trinket icons, gun icons and card art with Cloudflare Workers AI (free tier: 10,000 Neurons a day).

Needs two environment variables, set by you (never commit them):
    CF_ACCOUNT_ID   your Cloudflare account id (dashboard sidebar)
    CF_API_TOKEN    an API token with the "Workers AI" permission

Usage (from the project folder):
    python Tools/ImageGen/cf_generate.py              # every icon missing from Tools/ImageGen/out
    python Tools/ImageGen/cf_generate.py compass rum  # just these (re-generates them)
    python Tools/ImageGen/cf_generate.py title        # a title painting (not used: the title shows the live harbour)
    python Tools/ImageGen/cf_generate.py guns cards   # whole groups: trinkets, guns, cards
    python Tools/ImageGen/cf_generate.py card_fire    # one gun or card (gun_<id>, card_<id>)
    python Tools/ImageGen/cf_generate.py --force      # everything again

Raw images land in Tools/ImageGen/out (not in git). Then in Unity run
Naval > Import Generated Art: icons get their background cut out and go to
Resources/TrinketIcons, Resources/GunIcons and Resources/CardIcons; the title goes to Resources/UI/TitleArt.

Prompts live in Tools/ImageGen/art.json. Standard library only.
"""
import base64
import json
import os
import sys
import time
import urllib.error
import urllib.request
import uuid

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "out")

ICON_MODEL = "@cf/black-forest-labs/flux-1-schnell"   # JSON in, 1024x1024 JPEG out (base64)
TITLE_MODEL = "@cf/black-forest-labs/flux-2-klein-4b"  # multipart in, any size; falls back to schnell


def api(model):
    acct = os.environ.get("CF_ACCOUNT_ID")
    if not acct or not os.environ.get("CF_API_TOKEN"):
        sys.exit("Set CF_ACCOUNT_ID and CF_API_TOKEN first (see the top of this file).")
    return f"https://api.cloudflare.com/client/v4/accounts/{acct}/ai/run/{model}"


def post(url, body, content_type):
    req = urllib.request.Request(url, data=body, method="POST", headers={
        "Authorization": "Bearer " + os.environ["CF_API_TOKEN"],
        "Content-Type": content_type,
        "User-Agent": "imagegen-script",
    })
    try:
        with urllib.request.urlopen(req, timeout=180) as r:
            raw = r.read()
            ctype = r.headers.get("Content-Type", "")
    except urllib.error.HTTPError as e:
        raise RuntimeError(f"HTTP {e.code}: {e.read()[:400].decode('utf-8', 'replace')}")
    if ctype.startswith("image/"):
        return raw
    data = json.loads(raw)
    if not data.get("success", True):
        raise RuntimeError(str(data.get("errors"))[:400])
    result = data.get("result", data)
    img = result.get("image") if isinstance(result, dict) else None
    if not img:
        raise RuntimeError("no image in reply: " + str(data)[:300])
    return base64.b64decode(img)


def schnell(prompt, seed):
    body = json.dumps({"prompt": prompt, "steps": 8}).encode()   # schnell takes no seed
    return post(api(ICON_MODEL), body, "application/json")


def klein(prompt, width, height, seed):
    boundary = uuid.uuid4().hex
    parts = []
    for name, value in (("prompt", prompt), ("width", str(width)), ("height", str(height)), ("seed", str(seed))):
        parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n{value}\r\n')
    body = ("".join(parts) + f"--{boundary}--\r\n").encode()
    return post(api(TITLE_MODEL), body, "multipart/form-data; boundary=" + boundary)


def ext_of(data):
    return ".png" if data[:8] == b"\x89PNG\r\n\x1a\n" else ".jpg"


def save(name, data):
    os.makedirs(OUT, exist_ok=True)
    for old in (".png", ".jpg"):
        p = os.path.join(OUT, name + old)
        if os.path.exists(p):
            os.remove(p)
    path = os.path.join(OUT, name + ext_of(data))
    with open(path, "wb") as f:
        f.write(data)
    print(f"  saved {os.path.relpath(path)} ({len(data) // 1024} KB)")


def exists(name):
    return any(os.path.exists(os.path.join(OUT, name + e)) for e in (".png", ".jpg"))


def main():
    with open(os.path.join(HERE, "art.json"), encoding="utf-8") as f:
        spec = json.load(f)
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    force = "--force" in sys.argv or bool(args)

    groups = {
        "trinkets": [(k, v) for k, v in spec["icons"].items()],
        "guns": [("gun_" + k, v) for k, v in spec.get("guns", {}).items()],
        "cards": [("card_" + k, v) for k, v in spec.get("cards", {}).items()],
        "hud": [("hud_" + k, v) for k, v in spec.get("hud", {}).items()],
    }
    # The title painting is opt-in ("title"): the title screen shows the live harbour by default.
    jobs = groups["trinkets"] + groups["guns"] + groups["cards"] + groups["hud"]
    if any(a.lower() == "title" for a in args):
        jobs = [("TitleArt", None)] + jobs
    if args:
        wanted = set()
        for a in args:
            if a.lower() in groups:
                wanted |= {n for n, _ in groups[a.lower()]}
            else:
                wanted.add("TitleArt" if a.lower() == "title" else a)
        unknown = wanted - {n for n, _ in jobs}
        if unknown:
            sys.exit("unknown: " + ", ".join(sorted(unknown)))
        jobs = [j for j in jobs if j[0] in wanted]
        force = "--force" in sys.argv or not any(a.lower() in groups for a in args)

    for i, (name, subject) in enumerate(jobs):
        if exists(name) and not force:
            print(f"{name}: already there, skipped")
            continue
        seed = 1000 + sum(map(ord, name)) * 7 + (int(time.time()) % 997 if force else 0)
        print(f"{name}: generating...")
        try:
            if subject is None:
                try:
                    data = klein(spec["title"], 1344, 768, seed)
                except RuntimeError as e:
                    print(f"  klein failed ({e}); trying schnell (square)")
                    data = schnell(spec["title"], seed)
            else:
                data = schnell(f"{subject}, {spec['icon_style']}", seed)
            save(name, data)
        except RuntimeError as e:
            print(f"  FAILED: {e}")
        time.sleep(0.5)
    print("Done. In Unity: Naval > Import Generated Art.")


if __name__ == "__main__":
    main()
