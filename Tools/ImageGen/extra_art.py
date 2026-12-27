"""
One-off art that doesn't fit the icon style: the upgrade stopwatch face and the app icon.
Same Cloudflare setup as cf_generate.py. Raw images land in Tools/ImageGen/out/extra.

    python Tools/ImageGen/extra_art.py stopwatch icon      # (re)generate these, a few takes each
"""
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cf_generate as cf

OUT = os.path.join(cf.OUT, "extra")
JOBS = {
    "stopwatch": "an antique brass pocket stopwatch seen exactly front-on, perfectly circular, filling the whole frame edge to edge, "
                 "aged ivory enamel dial with fine black minute ticks and bold black Roman numerals, ornate engraved brass bezel ring, "
                 "small crown and winding button at the top, no hands on the dial, warm soft lighting, hand-painted pirate fantasy game art, "
                 "plain dark background, no text, no logo",
    "icon": "game app icon, a black jackdaw bird with grey nape and pale silver eyes flying straight toward the viewer with wings spread wide, "
            "head-on symmetrical view, filling the frame, behind it far below a pirate galleon seen from directly above on a turquoise sea "
            "with white wake, cream sails, stylised hand-painted look, bold readable shapes, warm rim light, rich colours, square composition, "
            "no text, no logo, no border",
}


def main():
    names = sys.argv[1:] or list(JOBS)
    takes = 3
    os.makedirs(OUT, exist_ok=True)
    for name in names:
        for k in range(takes):
            print(f"{name} take {k + 1}: generating...")
            try:
                data = cf.schnell(JOBS[name], 0)
                path = os.path.join(OUT, f"{name}_{k + 1}{cf.ext_of(data)}")
                with open(path, "wb") as f:
                    f.write(data)
                print("  saved", path)
            except RuntimeError as e:
                print("  FAILED:", e)
            time.sleep(0.5)


if __name__ == "__main__":
    main()
