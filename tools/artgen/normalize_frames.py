#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
把角色帧统一到同一人物高度、同一条脚底线、同一水平中心，输出到
Assets/Art/Characters/Anim/，方便 Unity 里直接播帧动画。

    py -3 repo/tools/artgen/normalize_frames.py
    py -3 repo/tools/artgen/normalize_frames.py --dry-run
"""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

from PIL import Image

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
SRC = REPO / "Assets" / "Art" / "Characters"
DST = SRC / "Anim"

CANVAS = (1440, 1536)
BOTTOM_PAD = 28

# 主角与鬼怪的设定身高不同：鬼怪更高更瘦
GROUPS = {
    "player": {
        "target_height": 1180,
        "frames": [
            ("D225_Char_Player_Side.png", "D225_Player_Idle.png", "站立"),
            ("D225_Char_Player_Walk1.png", "D225_Player_Walk1.png", "走·左腿前"),
            ("D225_Char_Player_Walk3.png", "D225_Player_Walk3.png", "走·右腿抬过"),
            ("D225_Char_Player_Walk2.png", "D225_Player_Walk2.png", "走·右腿前"),
            ("D225_Char_Player_Walk4.png", "D225_Player_Walk4.png", "走·左腿抬过"),
            ("D225_Char_Player_Run1.png", "D225_Player_Run1.png", "跑·起脚"),
            ("D225_Char_Player_Run2.png", "D225_Player_Run2.png", "跑·跨出"),
            ("D225_Char_Player_Run3.png", "D225_Player_Run3.png", "跑·换脚"),
            ("D225_Char_Player_Run4.png", "D225_Player_Run4.png", "跑·腾空"),
        ],
    },
    "enemy": {
        "target_height": 1345,
        "frames": [
            ("D225_Char_Enemy_Patrol.png", "D225_Enemy_Idle.png", "巡逻站姿"),
            ("D225_Char_Enemy_Walk1.png", "D225_Enemy_Walk1.png", "走·左腿前"),
            ("D225_Char_Enemy_Walk3.png", "D225_Enemy_Walk3.png", "走·右腿抬过"),
            ("D225_Char_Enemy_Walk2.png", "D225_Enemy_Walk2.png", "走·右腿前"),
            ("D225_Char_Enemy_Walk4.png", "D225_Enemy_Walk4.png", "走·左腿抬过"),
            ("D225_Char_Enemy_Chase.png", "D225_Enemy_Chase.png", "追逐·1"),
            ("D225_Char_Enemy_Chase2.png", "D225_Enemy_Chase2.png", "追逐·2"),
            ("D225_Char_Enemy_Lunge.png", "D225_Enemy_Lunge.png", "扑击"),
        ],
    },
}


def alpha_bbox(img: Image.Image, threshold: int = 24):
    """忽略极淡的噪点/残留雾，只按"实心人物"算包围盒。"""
    mask = img.convert("RGBA").getchannel("A").point(
        lambda v: 255 if v > threshold else 0)
    return mask.getbbox()


def normalize(img: Image.Image, scale: float) -> Image.Image:
    """按给定缩放系数缩放（系数由同组站姿帧决定），再脚底对齐、水平居中。"""
    img = img.convert("RGBA")
    box = alpha_bbox(img)
    if not box:
        raise ValueError("整张图全透明")
    cropped = img.crop(box)
    new_w = max(1, round(cropped.width * scale))
    new_h = max(1, round(cropped.height * scale))
    resized = cropped.resize((new_w, new_h), Image.LANCZOS)

    canvas = Image.new("RGBA", CANVAS, (0, 0, 0, 0))
    x = (CANVAS[0] - new_w) // 2
    y = CANVAS[1] - BOTTOM_PAD - new_h
    if new_w > CANVAS[0] or y < 0:
        raise ValueError(f"缩放后 {new_w}x{new_h} 放不进画布 {CANVAS}")
    canvas.paste(resized, (x, y), resized)
    return canvas


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()

    DST.mkdir(parents=True, exist_ok=True)
    print("画布 %dx%d，底边留白 %d px" % (CANVAS[0], CANVAS[1], BOTTOM_PAD))

    for group, cfg in GROUPS.items():
        target = cfg["target_height"]
        # 用组内第一帧（站姿）定统一缩放系数，其余帧沿用，
        # 这样前倾/腾空的帧不会被放大，人物「身高」保持一致。
        base_name = cfg["frames"][0][0]
        base_box = alpha_bbox(Image.open(SRC / base_name))
        if not base_box:
            print("[%s] 基准帧 %s 全透明，跳过" % (group, base_name))
            continue
        scale = target / (base_box[3] - base_box[1])
        print("\n[%s] 基准帧 %s 高 %d px -> 统一缩放 %.3f（目标身高 %d）"
              % (group, base_name, base_box[3] - base_box[1], scale, target))
        for src_name, out_name, label in cfg["frames"]:
            src = SRC / src_name
            if not src.exists():
                print("  跳过（缺文件）%-28s %s" % (src_name, label))
                continue
            img = Image.open(src)
            box = alpha_bbox(img)
            try:
                out = normalize(img, scale)
            except ValueError as exc:
                print("  失败 %-28s %s" % (src_name, exc))
                continue
            info = "原bbox %dx%d -> 输出高 %d" % (
                box[2] - box[0], box[3] - box[1],
                round((box[3] - box[1]) * scale))
            if args.dry_run:
                print("  [dry] %-34s %-12s %s" % (src_name, label, info))
                continue
            dst = DST / out_name
            out.save(dst, format="PNG", optimize=True)
            print("  ok    %-34s %-12s %s" % (out_name, label, info))

    if not args.dry_run:
        print("\n输出目录：%s" % DST)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
