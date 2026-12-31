"""Builds the compact model file for LayoutFix from two word lists.

usage: train.py DATA_DIR OUT_FILE [--holdout FILE]
  DATA_DIR holds en_50k.txt and ru_50k.txt from https://github.com/hermitdave/FrequencyWords (content/2018)
  --holdout FILE leaves every tenth rare word out of the model and writes those words to FILE,
  so that a test can use words the model has never seen.

File layout (all inside one raw deflate stream), for English and then for Russian:
  u8  alphabet size A (index 0 is the word edge)
  A*A*A bytes, minus log P(c | a b) times 16
  u32 number of words, then for every word in sorted order:
  u8 shared prefix length, u8 rest length, rest as alphabet indexes, u8 minus log P(word) times 8
"""
import hashlib, math, os, re, struct, sys, zlib

EN = "abcdefghijklmnopqrstuvwxyz'"
RU = "абвгдежзийклмнопрстуфхцчшщъыьэюя"
LEVEL = {1: 1e-6, 2: 8e-6, 3: 4e-5}
here = os.path.dirname(os.path.abspath(__file__))


def read_list(path, abc):
    words = {}
    for line in open(path, encoding="utf-8"):
        p = line.split()
        if len(p) != 2: continue
        w = p[0].lower().replace("ё", "е")
        if abc is RU:
            for part in w.split("-"):
                if part and all(c in abc for c in part): words[part] = words.get(part, 0) + int(p[1])
        elif all(c in abc for c in w): words[w] = words.get(w, 0) + int(p[1])
    return words


def read_extra(path, abc):
    out = {}
    for line in open(path, encoding="utf-8"):
        if line.startswith("#"): continue
        for item in line.split():
            w, _, lv = item.partition("=")
            w = w.lower().replace("ё", "е")
            if w and all(c in abc for c in w): out[w] = LEVEL[int(lv or 2)]
    return out


def held(w, n): return len(w) >= 4 and n < 5000 and hashlib.md5(w.encode("utf-8")).digest()[0] % 10 == 0


def english_short_forms(words):
    # the list keeps "don" and "'t" apart, people type them together
    t = words.get("'t", 0)
    stems = "don can didn won isn doesn wasn couldn wouldn haven ain aren shouldn hasn hadn weren mustn needn".split()
    total = sum(words.get(s, 0) for s in stems) or 1
    for s in stems:
        n = words.get(s, 0)
        if n: words[s + "'t"] = int(min(n, t * n / total)) + 1
    for s in stems:
        if s not in ("can", "won", "don"): words[s] = max(1, words.get(s, 0) // 50)
    for w in [w for w in words if w[0] == "'"]: del words[w]
    # subtitles were read by machine: "lf" and "ln" there are "If" and "In" with a wrong first letter
    for w in "lf ln lt ls ll lm lv lsn lnto lts lve lam jr ye".split(): words[w] = max(1, words.get(w, 0) // 500)


def trigrams(words, abc, total):
    a = len(abc) + 1
    ix = {c: i + 1 for i, c in enumerate(abc)}
    c3 = [0.0] * (a * a * a); c2 = [0.0] * (a * a); c1 = [0.0] * a; t3 = [0] * (a * a); t2 = [0] * a
    for w, n in words.items():
        k = math.log(1.5 + n)
        s = [0, 0] + [ix[c] for c in w] + [0]
        for i in range(2, len(s)):
            x, y, z = s[i - 2], s[i - 1], s[i]
            if c3[(x * a + y) * a + z] == 0: t3[x * a + y] += 1
            if c2[y * a + z] == 0: t2[y] += 1
            c3[(x * a + y) * a + z] += k; c2[y * a + z] += k; c1[z] += k
    s1 = sum(c1); out = bytearray(a * a * a); unit = math.log(1.5 + 300)
    for x in range(a):
        for y in range(a):
            n3 = sum(c3[(x * a + y) * a: (x * a + y) * a + a]); k3 = unit * (t3[x * a + y] or 1)
            n2 = sum(c2[y * a: y * a + a]); k2 = unit * (t2[y] or 1)
            for z in range(a):
                p1 = (c1[z] + unit) / (s1 + unit * a)
                p2 = (c2[y * a + z] + k2 * p1) / (n2 + k2)
                p3 = (c3[(x * a + y) * a + z] + k3 * p2) / (n3 + k3)
                out[(x * a + y) * a + z] = min(255, max(0, round(-math.log(p3) * 16)))
    return bytes(out)


def pack(words, extra, abc):
    a = len(abc) + 1; total = sum(words.values())
    out = bytearray([a]) + trigrams(words, abc, total)
    p = {w: n / total for w, n in words.items()}
    for w, v in extra.items(): p[w] = max(p.get(w, 0), v)
    ix = {c: i + 1 for i, c in enumerate(abc)}
    keys = sorted((tuple(ix[c] for c in w), w) for w in p if len(w) < 40)
    out += struct.pack("<I", len(keys)); prev = ()
    for k, w in keys:
        same = 0
        while same < len(k) and same < len(prev) and k[same] == prev[same]: same += 1
        out += bytes([same, len(k) - same]) + bytes(k[same:]) + bytes([min(255, max(0, round(-math.log(p[w]) * 8)))])
        prev = k
    return bytes(out), len(keys)


def main():
    data, dst = sys.argv[1], sys.argv[2]
    hold = sys.argv[4] if len(sys.argv) > 4 and sys.argv[3] == "--holdout" else None
    blob = b""; left = []
    for name, abc, tag in (("en_50k.txt", EN, "en"), ("ru_50k.txt", RU, "ru")):
        words = read_list(os.path.join(data, name), abc)
        if abc is EN: english_short_forms(words)
        extra = read_extra(os.path.join(here, "extra_%s.txt" % tag), abc)
        if hold:
            out = [w for w, n in words.items() if held(w, n) and w not in extra]
            for w in out: left.append(tag + " " + w); del words[w]
        b, n = pack(words, extra, abc); blob += b
        print(tag, "words", n, "raw bytes", len(b))
    z = zlib.compressobj(9, zlib.DEFLATED, -15)
    packed = z.compress(blob) + z.flush()
    open(dst, "wb").write(packed)
    print("model bytes", len(packed))
    if hold:
        open(hold, "w", encoding="utf-8", newline="\n").write("\n".join(left) + "\n"); print("held out words", len(left))


main()
