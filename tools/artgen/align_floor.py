#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
把场景背景的地面线对齐到统一高度（默认 84.1%，与二楼走廊一致）。

AI 生成的背景地面线经常偏低，角色按统一 FloorY 站上去会浮空。本脚本：
  1) 在 70%–97% 高度区间找亮度突变最强的行，作为地面线
  2) 把图像内容整体上移，使地面线落到目标比例
  3) 底部用原图最后几行拉伸填补，并轻微压暗，避免出现明显条带

    py -3 repo/tools/artgen/align_floor.py --only D225_BG_Stairs_AI.png
    py -3 repo/tools/artgen/align_floor.py            # 扫描 Art/Level 下所有 _AI 背景
    py -3 repo/tools/artgen/align_floor.py --dry-run
"""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
LEVEL_DIR = REPO / "Assets" / "Art" / "Level"

TARGET = 0.841          # 地板线（画面高度百分比，从上往下）
SEARCH = (0.70, 0.97)   # 检测区间
MAX_SHIFT = 0.12        # 超过这个比例就放弃，避免把画面搞坏


def detect_floor_line(img: Image.Image) -> tuple[float, float]:
    """返回 (地面线比例, 该处亮度突变强度)。"""
    small = img.convert("RGB").resize((480, 270), Image.LANCZOS)
    lum = np.asarray(small, dtype=np.float32).mean(axis=(1, 2))
    grad = np.abs(np.diff(lum))
    lo = int(SEARCH[0] * 270)
    hi = int(SEARCH[1] * 270)
    window = grad[lo:hi]
    if window.size == 0:
        return 0.5, 0.0
    idx = int(np.argmax(window)) + lo + 1
    return idx / 270.0, float(grad[idx - 1])


def fill_bottom(img: Image.Image, shift: int, line: float) -> Image.Image:
    """在地板线以下补 shift 像素。

    用「地板区域镜像平铺」而不是拉伸最后几行：拉伸会把地砖网格横向拉长，
    在网格明显的场景里一眼能看出来；镜像平铺能保持砖缝的比例，接缝也基本无感。
    """
    w, h = img.size
    floor_top = max(0, int(line * h))
    floor = img.crop((0, floor_top, w, h))
    filler = Image.new("RGBA", (w, shift), (0, 0, 0, 0))

    if floor.height < 8:
        strip = img.crop((0, h - 4, w, h)).resize((w, shift), Image.LANCZOS)
        filler.paste(strip, (0, 0))
        return filler

    mirrored = floor.transpose(Image.FLIP_TOP_BOTTOM)
    y = 0
    flip = True
    while y < shift:
        piece = mirrored if flip else floor
        take = min(piece.height, shift - y)
        filler.paste(piece.crop((0, 0, w, take)), (0, y))
        y += take
        flip = not flip

    # 轻微压暗，像地板往画面外继续延伸、被暗角吃掉一点
    arr = np.asarray(filler.convert("RGB"), dtype=np.float32)
    fade = np.linspace(0.99, 0.86, shift, dtype=np.float32).reshape(shift, 1, 1)
    arr = arr * fade
    return Image.fromarray(arr.clip(0, 255).astype(np.uint8), "RGB").convert("RGBA")


def align(img: Image.Image, target: float = TARGET, line_override: float | None = None):
    if line_override is not None:
        line, strength = line_override, -1.0
    else:
        line, strength = detect_floor_line(img)
    h = img.height
    shift = int(round((line - target) * h))
    if abs(line - target) < 0.008:
        return img, line, 0
    if shift <= 0 or shift > int(MAX_SHIFT * h):
        return img, line, 0

    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    # 内容上移：丢掉顶部 shift 行
    out.paste(img.crop((0, shift, img.width, h)), (0, 0))
    # 地板区域镜像平铺补底部（比拉伸最后几行干净，地砖网格不会变形）
    out.paste(fill_bottom(img, shift, line), (0, h - shift))
    return out, line, shift


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", help="只处理指定文件名，逗号分隔")
    ap.add_argument("--line", type=float,
                    help="手动指定当前地面线（0-1，如 0.90）；不给则自动检测")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    if args.only:
        files = [LEVEL_DIR / n.strip() for n in args.only.split(",") if n.strip()]
    else:
        files = sorted(LEVEL_DIR.glob("*_AI.png"))

    if not files:
        print("没有找到背景图")
        return 1

    print("目标地面线 %.1f%%（与二楼走廊一致）" % (TARGET * 100))
    for path in files:
        if not path.exists():
            print("  跳过（不存在）%s" % path.name)
            continue
        img = Image.open(path)
        out, line, shift = align(img, TARGET, args.line)
        if shift == 0:
            print("  %-28s 地面线 %.1f%%（差 %.1f%%，不动）"
                  % (path.name, line * 100, (line - TARGET) * 100))
            continue
        if args.dry_run:
            print("  [dry] %-24s 地面线 %.1f%% -> 上移 %d px"
                  % (path.name, line * 100, shift))
            continue
        backup = path.with_name(path.stem + "_before_align.png")
        if not backup.exists():
            img.save(backup, format="PNG")
        out.save(path, format="PNG", optimize=True)
        print("  %-28s 地面线 %.1f%% -> %.1f%%，上移 %d px（原图备份 %s）"
              % (path.name, line * 100, TARGET * 100, shift, backup.name))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
