"""Compare two snapshot folders pixel by pixel.

Usage: python tools/phone/compare.py <dirA> <dirB> [--tolerance N]
Reports every PNG present in only one folder, and for each PNG whose pixels differ: how many pixels differ,
the largest channel difference, and the bounding box. Exit code 0 when no file differs by more than the
tolerance (largest channel difference), 1 otherwise. Files named in the --noisy list (one name per line: pictures that
already differ between two runs of the unchanged game, from WPF's anti-aliasing) may differ in up to --noisy-pixels
pixels (default 10) by any amount.
"""
import sys, pathlib
import numpy as np
from PIL import Image

def main():
    args = sys.argv[1:]
    tol = 0
    noisy, noisy_px = set(), 10
    if '--noisy' in args:
        i = args.index('--noisy'); noisy = set(pathlib.Path(args[i + 1]).read_text().split()); del args[i:i + 2]
    if '--noisy-pixels' in args:
        i = args.index('--noisy-pixels'); noisy_px = int(args[i + 1]); del args[i:i + 2]
    if '--tolerance' in args:
        i = args.index('--tolerance'); tol = int(args[i + 1]); del args[i:i + 2]
    a, b = map(pathlib.Path, args)
    na = {p.name for p in a.glob('*.png')}; nb = {p.name for p in b.glob('*.png')}
    bad = 0
    for n in sorted(na ^ nb):
        print(f'ONLY IN {"A" if n in na else "B"}: {n}'); bad += 1
    same = diff_ok = 0
    for n in sorted(na & nb):
        x = np.asarray(Image.open(a / n).convert('RGBA'), dtype=np.int16)
        y = np.asarray(Image.open(b / n).convert('RGBA'), dtype=np.int16)
        if x.shape != y.shape:
            print(f'SIZE {n}: {x.shape} vs {y.shape}'); bad += 1; continue
        d = np.abs(x - y).max(axis=2)
        if not d.any(): same += 1; continue
        ys, xs = np.nonzero(d)
        line = f'{n}: {len(xs)} px differ, max {d.max()}, box x{xs.min()}-{xs.max()} y{ys.min()}-{ys.max()}'
        if n in noisy and len(xs) <= noisy_px: print('noisy (allowed) ' + line); diff_ok += 1
        elif d.max() > tol: print('DIFF ' + line); bad += 1
        else: print('within tolerance ' + line); diff_ok += 1
    print(f'{same} identical, {diff_ok} within tolerance {tol} or noisy, {bad} problems')
    sys.exit(1 if bad else 0)

main()
