"""Draws the Terrarium Fisher icon: a corked jar of pond with a bobber and a fish. Original pixel art."""
import sys
from PIL import Image

INK, CORK, CORK2, CORK3 = "#1B2347", "#C98B4B", "#E0A865", "#9A6232"
SKY, SKY2, SHINE = "#8FD0F2", "#B9E4F8", "#E9FAFF"
W1, W2, W3, W4 = "#3BA3DB", "#2F86C4", "#2968A8", "#244F8C"
RED, REDL, WHITE = "#E5484D", "#FF7A75", "#FFFFFF"
GOLD, GOLDL, GOLDD = "#FFC933", "#FFE68A", "#E2942A"
SAND, SANDD, LEAF, LEAFD = "#E9CF94", "#C9A96A", "#4FBF6B", "#2F8F55"


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5)) + (255,)


def big():
    im = Image.new("RGBA", (32, 32)); p = im.load()

    def put(x, y, c):
        if 0 <= x < 32 and 0 <= y < 32: p[x, y] = rgb(c)

    def rect(x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1): put(x, y, c)

    # jar silhouette: inset of each row from the left edge at x=2 (mirrored on the right)
    inset = {6: 6, 7: 4, 8: 2, 9: 1, 10: 1, 28: 1, 29: 2, 30: 4}
    for y in range(6, 31):
        i = inset.get(y, 0); rect(2 + i, y, 29 - i, y, INK)
    for y in range(7, 30):
        i = max(inset.get(y, 0), inset.get(y - 1, 0) if y < 12 else inset.get(y + 1, 0)) + 1
        for x in range(2 + i, 30 - i):
            c = SKY2 if y < 10 else SKY if y < 14 else SHINE if y == 14 else W1 if y < 18 else W2 if y < 21 else W3 if y < 24 else W4
            if y >= 27: c = SAND if (x * 7 + y * 3) % 5 else SANDD
            put(x, y, c)
    # cork
    rect(8, 1, 23, 6, INK); rect(9, 2, 22, 5, CORK); rect(9, 2, 22, 2, CORK2); rect(9, 5, 22, 5, CORK3)
    for x, y in ((12, 3), (17, 4), (20, 3), (14, 4)): put(x, y, CORK3)
    # line and bobber
    for y in range(7, 12): put(20, y, INK)
    for y, row in enumerate(("..k..", ".rrr.", "rLrrr", "rrrrr", "wwwww", ".www."), 11):
        for x, c in enumerate(row, 18):
            if c != ".": put(x, y, {"k": INK, "r": RED, "L": REDL, "w": WHITE}[c])
    # fish, facing the bobber
    for y, row in enumerate((
            "......dd.....",
            "d...gggggg...",
            "gd.gLLLLggg..",
            "ggggLLLggkgg.",
            "gggggggggggg.",
            "gd.ggggggdd..",
            "d...gggdd....",
            ".....dd......"), 18):
        for x, c in enumerate(row, 7):
            if c != ".": put(x, y, {"g": GOLD, "L": GOLDL, "d": GOLDD, "k": INK}[c])
    # weed
    for x, y, c in ((25, 26, LEAFD), (25, 25, LEAFD), (25, 24, LEAF), (25, 23, LEAF), (25, 22, LEAF), (24, 25, LEAF), (23, 24, LEAF), (26, 24, LEAF), (27, 23, LEAF), (26, 22, LEAF)): put(x, y, c)
    # glass highlight
    for y in range(11, 21): put(5, y, SHINE)
    put(5, 23, SHINE); put(6, 9, WHITE); put(5, 10, WHITE)
    return im


def small():  # redrawn, not shrunk, so it stays readable at 16 pixels
    rows = (
        "....kkkkkkkk....",
        "....kccccccck...".replace("ccccccck", "cccccck."),
        "..kkkkkkkkkkkk..",
        ".kssssssskssssk.".replace("sssssssk", "sssssssk"),
        "ksssssssrrrssssk",
        "ksssssssrrrssssk",
        "k1hhhhhhwwwhhhhk",
        "k11111111111111k",
        "kd11ggggg111111k",
        "kgdgLLgggg11111k",
        "kggggggkgg22222k",
        "kgdggggggg22222k",
        "kd22ggdd2222222k",
        "k33333333333333k",
        ".kaaaaaaaaaaaak.",
        "..kkkkkkkkkkkk..")
    key = {"k": INK, "c": CORK2, "s": SKY, "h": SHINE, "r": RED, "w": WHITE, "1": W1, "2": W2, "3": W3, "g": GOLD, "L": GOLDL, "d": GOLDD, "a": SAND}
    im = Image.new("RGBA", (16, 16)); p = im.load()
    for y, r in enumerate(rows):
        assert len(r) == 16, (y, len(r))
        for x, c in enumerate(r):
            if c != ".": p[x, y] = rgb(key[c])
    return im


def main(out):
    b, s = big(), small()
    up = lambda im, n: im.resize((n, n), Image.NEAREST)
    frames = [s, b, up(s, 48), up(b, 64), up(b, 128), up(b, 256)]
    frames[-1].save(out + ".ico", sizes=[f.size for f in frames], append_images=frames[:-1])
    frames[-1].save(out + ".png")
    return frames


if __name__ == "__main__":
    fr = main(sys.argv[1])
    if len(sys.argv) > 2:  # contact sheet for checking by eye
        sheet = Image.new("RGBA", (760, 300), "#3A3F4B")
        Image.Image.paste(sheet, "#F3F3F3", (380, 0, 760, 300))
        for ox in (0, 380):
            sheet.alpha_composite(fr[5], (ox + 10, 20))
            y = 20
            for f in (fr[0], fr[1], fr[2], fr[3]): sheet.alpha_composite(f, (ox + 290, y)); y += f.height + 12
        sheet.save(sys.argv[2])
        ico = Image.open(sys.argv[1] + ".ico"); print("sizes in icon:", sorted(ico.info["sizes"]))
