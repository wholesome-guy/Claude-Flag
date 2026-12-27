"""Builds Docs/Glossary.pdf: a dark-mode picture glossary of the game's on-screen parts and their names.

Each page is one screenshot with numbered markers, followed by a table: number, the term to use,
what it is, and the name in code. Spec in glossary.json next to this script.
Run:  python Tools/Glossary/build_glossary.py
"""
import json, os, sys
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib.colors import HexColor, black, white
from reportlab.pdfgen import canvas
from reportlab.lib.utils import ImageReader, simpleSplit

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
SPEC = os.path.join(HERE, "glossary.json")
OUT = os.path.join(ROOT, "Docs", "Glossary.pdf")

PAGE = landscape(A4)
W, H = PAGE
M = 28
# Heading colours by section kind (colour-coded headings, as asked).
KIND = {
    "hud": HexColor("#F2C94C"),      # yellow: on-screen HUD
    "menu": HexColor("#56CCF2"),     # blue: menus and panels
    "world": HexColor("#6FCF97"),    # green: things in the world
    "enemy": HexColor("#EB5757"),    # red: enemies and targets
    "moment": HexColor("#BB6BD9"),   # purple: moments and effects
}
GREY = HexColor("#9A9A9A")
ROW = HexColor("#151515")


def wrap(c, text, x, y, width, font, size, colour, lead=None):
    lead = lead or size * 1.3
    c.setFont(font, size); c.setFillColor(colour)
    for line in simpleSplit(text, font, size, width):
        c.drawString(x, y, line); y -= lead
    return y


def page_bg(c):
    c.setFillColor(black); c.rect(0, 0, W, H, fill=1, stroke=0)


def cover(c, spec):
    page_bg(c)
    c.setFillColor(white); c.setFont("Helvetica-Bold", 34)
    c.drawString(M * 2, H - 120, spec["title"])
    y = wrap(c, spec["subtitle"], M * 2, H - 160, W - M * 4, "Helvetica", 14, GREY)
    y -= 30
    c.setFont("Helvetica-Bold", 13); c.setFillColor(white); c.drawString(M * 2, y, "Heading colours"); y -= 24
    for k, label in spec["legend"].items():
        c.setFillColor(KIND[k]); c.rect(M * 2, y - 3, 14, 14, fill=1, stroke=0)
        c.setFillColor(white); c.setFont("Helvetica", 12); c.drawString(M * 2 + 24, y, label); y -= 22
    y -= 16
    c.setFont("Helvetica-Bold", 13); c.setFillColor(white); c.drawString(M * 2, y, "Pages"); y -= 22
    for p in spec["pages"]:
        c.setFillColor(KIND[p["kind"]]); c.setFont("Helvetica-Bold", 11); c.drawString(M * 2, y, p["title"])
        y -= 17
    c.showPage()


def marker(c, x, y, n, colour):
    c.setFillColor(black); c.circle(x, y, 10.5, fill=1, stroke=0)
    c.setFillColor(colour); c.circle(x, y, 9, fill=1, stroke=0)
    c.setFillColor(black); c.setFont("Helvetica-Bold", 10)
    c.drawCentredString(x, y - 3.5, str(n))


def terms_height(terms, tw, f):
    h = 0.0
    for t in terms:
        h += len(simpleSplit(t["term"], "Helvetica-Bold", 11.5 * f, tw - 26)) * 11.5 * f * 1.3
        h += 1 + len(simpleSplit(t["what"], "Helvetica", 9.2 * f, tw - 26)) * 11.5 * f
        if t.get("code"):
            h += 1 + len(simpleSplit("code: " + t["code"], "Courier", 8 * f, tw - 26)) * 10 * f
        h += 9 * f
    return h


def shot_page(c, p):
    page_bg(c)
    col = KIND[p["kind"]]
    c.setFillColor(col); c.setFont("Helvetica-Bold", 20); c.drawString(M, H - M - 14, p["title"])
    if p.get("intro"):
        wrap(c, p["intro"], M, H - M - 34, W - 2 * M, "Helvetica", 10.5, GREY)
    img_path = os.path.join(ROOT, p["image"])
    img = ImageReader(img_path)
    iw, ih = img.getSize()
    # Image on the left 62%, terms on the right.
    box_w, box_h = (W - 3 * M) * 0.62, H - 2 * M - 70
    s = min(box_w / iw, box_h / ih)
    dw, dh = iw * s, ih * s
    ix, iy = M, H - M - 60 - dh
    c.drawImage(img, ix, iy, dw, dh)
    c.setStrokeColor(HexColor("#333333")); c.rect(ix, iy, dw, dh, fill=0, stroke=1)
    for i, t in enumerate(p["terms"], 1):
        if "at" in t:
            fx, fy = t["at"]
            marker(c, ix + fx * dw, iy + (1 - fy) * dh, i, col)
    # Terms column: shrink the type until every term fits.
    tx = ix + dw + M
    tw = W - tx - M
    for f in (1.0, 0.92, 0.85, 0.78, 0.72, 0.66):
        if terms_height(p["terms"], tw, f) <= H - 2 * M - 70:
            break
    y = H - M - 70
    for i, t in enumerate(p["terms"], 1):
        marker(c, tx + 10, y + 3, i, col)
        y2 = wrap(c, t["term"], tx + 26, y, tw - 26, "Helvetica-Bold", 11.5 * f, white)
        y2 = wrap(c, t["what"], tx + 26, y2 - 1, tw - 26, "Helvetica", 9.2 * f, HexColor("#D0D0D0"), 11.5 * f)
        if t.get("code"):
            y2 = wrap(c, "code: " + t["code"], tx + 26, y2 - 1, tw - 26, "Courier", 8 * f, GREY, 10 * f)
        y = y2 - 9 * f
    c.showPage()


def table_page(c, p):
    page_bg(c)
    col = KIND[p["kind"]]
    c.setFillColor(col); c.setFont("Helvetica-Bold", 20); c.drawString(M, H - M - 14, p["title"])
    y = H - M - 34
    if p.get("intro"):
        y = wrap(c, p["intro"], M, y, W - 2 * M, "Helvetica", 10.5, GREY) - 6
    colw = (W - 3 * M) / 2
    cols = [M, M * 2 + colw]
    ci, top = 0, y
    for t in p["terms"]:
        lines = simpleSplit(t["what"], "Helvetica", 9.2, colw - 150)
        need = max(16, len(lines) * 11.5) + 8
        if y - need < M:
            ci += 1; y = top
            if ci > 1:
                c.showPage(); page_bg(c); ci, y, top = 0, H - M - 20, H - M - 20
        x = cols[ci]
        c.setFillColor(ROW); c.rect(x - 4, y - need + 10, colw + 8, need, fill=1, stroke=0)
        wrap(c, t["term"], x, y, 140, "Helvetica-Bold", 10.5, col)
        wrap(c, t["what"], x + 146, y, colw - 150, "Helvetica", 9.2, HexColor("#D0D0D0"), 11.5)
        y -= need + 3
    c.showPage()


def main():
    spec = json.load(open(SPEC, encoding="utf-8"))
    c = canvas.Canvas(OUT, pagesize=PAGE)
    c.setTitle(spec["title"])
    cover(c, spec)
    for p in spec["pages"]:
        (table_page if p.get("table") else shot_page)(c, p)
    c.save()
    print("wrote", OUT)


if __name__ == "__main__":
    sys.exit(main())
