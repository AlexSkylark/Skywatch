#!/usr/bin/env bash
# Compare a suite's results with the baseline kept in .autotest-baseline/ (docs/specs/v0.1-quality-pass.md).
#   bash tools/autotest-compare.sh <suite> [--threshold <fraction of changed pixels>, default 0.05; two identical runs differ by up to 3.3% (clouds, terrain, shadows)]
# - result.txt must be identical, minus the volatile lines (below).
# - golden/ files must be identical (the Skywatch node of each dev save, the shape of the other saves, the sampled skies).
# - screenshots with the same name are compared pixel by pixel (a channel difference over 24 counts as changed); the areas
#   listed in tools/autotest-compare.masks ("<name substring> <x0> <y0> <x1> <y1>", fractions of the image) are ignored.
# Volatile lines: the timing and measuring lines ("perf:", "group <name>: N s"), which differ on every run by nature.
# Exit 0: nothing differs. Exit 1: differences, listed.
set -u
cd "$(dirname "$0")/.."
SUITE="${1:?usage: bash tools/autotest-compare.sh <suite> [--threshold N]}"
THRESHOLD=0.05
[ "${2:-}" = "--threshold" ] && THRESHOLD="${3:?}"
NEW="${AUTOTEST_NEW:-.autotest/$SUITE}"
OLD=".autotest-baseline/$SUITE"
[ -d "$NEW" ] || { echo "No results in $NEW" >&2; exit 2; }
[ -d "$OLD" ] || { echo "No baseline in $OLD" >&2; exit 2; }
python - "$OLD" "$NEW" "$THRESHOLD" tools/autotest-compare.masks <<'PY'
import os, re, sys
from PIL import Image, ImageChops

old, new, threshold, maskfile = sys.argv[1], sys.argv[2], float(sys.argv[3]), sys.argv[4]
VOLATILE = [re.compile(p) for p in (r'perf:', r'^\s*group [\w-]+: \d+ s$', r'^\s*\(cycle \d+,', r'^\s*\(window took',
                                  r'^\s*(\| )?offer \w+:')]  # Mission Control draws random contracts
DIGITS = re.compile(r'\d+(\.\d+)?')
problems = []

def lines(path):
    with open(path, encoding='utf-8', errors='replace') as f:
        # Numbers in a line (frame counts, sizes, rolls) vary between runs; the words of a check and its pass or fail do not.
        out, in_offers = [], False
        for l in f:
            l = l.rstrip('\n')
            if any(p.search(l) for p in VOLATILE): continue
            # The titles listed under "N offers" are contracts the game draws at random.
            if re.match(r'ok\s+#?\d* offers', l) or re.match(r'ok\s+\d+ offers', l): in_offers = True; out.append(DIGITS.sub('#', l)); continue
            if in_offers and l.startswith('      | '): continue
            in_offers = False
            # Bureaucracy adds a random event to the same dialog now and then.
            l = re.sub(r' \| Accidental Consequences.*$', '', l)
            out.append(DIGITS.sub('#', l))
        return out

import gzip

def golden_lines(path):
    """Golden files: a new game's seed and the outcome of rolls seeded by it differ per run; sampled orbits differ at the 14th digit."""
    opener = gzip.open if path.endswith('.gz') else open
    with opener(path, 'rt', encoding='utf-8', errors='replace') as f:
        text = f.read().split('\n')
    name = os.path.basename(path)
    if name.startswith('save-'): text = [l for l in text if 'gameSeed' not in l]
    if name.startswith('shape-'): text = [l for l in text if '/REPORT/' not in l and '/HISTORY/' not in l]
    if name.endswith('.gz'):  # round the numbers to 9 significant digits
        text = [re.sub(r'-?\d+\.\d+(?:E[+-]?\d+)?', lambda m: '%.9g' % float(m.group(0)), l) for l in text]
    return text

a, b = lines(os.path.join(old, 'result.txt')), lines(os.path.join(new, 'result.txt'))
if a != b:
    import difflib
    diff = [l for l in difflib.unified_diff(a, b, 'baseline', 'now', lineterm='', n=0) if not l.startswith(('---', '+++', '@@'))]
    problems.append('result.txt differs (%d lines):' % len(diff))
    problems.extend('  ' + l for l in diff[:60])
    if len(diff) > 60: problems.append('  ... %d more' % (len(diff) - 60))

golden_old, golden_new = os.path.join(old, 'golden'), os.path.join(new, 'golden')
if os.path.isdir(golden_old):
    for name in sorted(os.listdir(golden_old)):
        other = os.path.join(golden_new, name)
        if not os.path.exists(other): problems.append('golden file missing now: ' + name); continue
        if golden_lines(os.path.join(golden_old, name)) != golden_lines(other): problems.append('golden file differs: ' + name)

masks = []
if os.path.exists(maskfile):
    for l in open(maskfile, encoding='utf-8'):
        p = l.split()
        if len(p) == 5 and not l.startswith('#'): masks.append((p[0], *map(float, p[1:])))

def changed(pa, pb, name):
    ia, ib = Image.open(pa).convert('RGB'), Image.open(pb).convert('RGB')
    if ia.size != ib.size: return -1.0  # another screen size: not comparable
    diff = ImageChops.difference(ia, ib).convert('L').point(lambda v: 255 if v > 24 else 0)
    w, h = diff.size
    for key, x0, y0, x1, y1 in masks:
        if key in name: diff.paste(0, (int(x0 * w), int(y0 * h), int(x1 * w), int(y1 * h)))
    return sum(1 for v in diff.getdata() if v) / float(w * h)

shots = [n for n in sorted(os.listdir(old)) if n.endswith('.png')]
over = 0
for n in shots:
    other = os.path.join(new, n)
    if not os.path.exists(other): problems.append('screenshot missing now: ' + n); continue
    fraction = changed(os.path.join(old, n), other, n)
    if fraction < 0: print('note: screenshot %s has another size than the baseline (screen size changed); not compared' % n); continue
    if fraction > threshold: over += 1; problems.append('screenshot %s: %.2f%% of the pixels changed' % (n, fraction * 100))
for n in sorted(os.listdir(new)):
    if n.endswith('.png') and n not in shots: problems.append('screenshot with no baseline: ' + n)
print('compared result.txt, %d golden files, %d screenshots (%d over %.2f%%)' % (
    len(os.listdir(golden_old)) if os.path.isdir(golden_old) else 0, len(shots), over, threshold * 100))
if problems:
    print('\n'.join(problems)); sys.exit(1)
print('identical')
PY
