#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
离线自检：起一个本地假的 /v1/images/generations 接口，跑通「请求 → 取图 →
裁剪缩放 → 落盘 → 写 manifest 和记录文档」全链路，不消耗真实 API 额度。

    py -3 repo/tools/artgen/selftest.py
"""

from __future__ import annotations

import base64
import io
import json
import sys
import tempfile
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from PIL import Image, ImageDraw  # noqa: E402

import artgen  # noqa: E402

HERE = Path(__file__).resolve().parent


def make_png(w: int, h: int, magenta: bool) -> bytes:
    bg = (255, 0, 255) if magenta else (24, 32, 44)
    img = Image.new("RGB", (w, h), bg)
    d = ImageDraw.Draw(img)
    d.ellipse((w * 0.25, h * 0.25, w * 0.75, h * 0.75), fill=(120, 170, 200))
    d.rectangle((w * 0.1, h * 0.1, w * 0.2, h * 0.2), fill=(200, 160, 90))
    buf = io.BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


# 注意：本机 Python 3.14 预览版 + Pillow 在多线程里绘图会崩（access violation），
# 所以图片统一在主线程预生成，handler 线程只做字节搬运。
PREBUILT: dict[tuple[str, bool], bytes] = {}


def prebuild() -> None:
    for size in ("1536x1024", "1024x1024", "1024x1536"):
        w, h = (int(x) for x in size.split("x"))
        for magenta in (True, False):
            PREBUILT[(size, magenta)] = make_png(w, h, magenta)


class Handler(BaseHTTPRequestHandler):
    calls: list[dict] = []

    def log_message(self, *args):  # 静音
        pass

    def do_POST(self):
        length = int(self.headers.get("Content-Length", 0))
        payload = json.loads(self.rfile.read(length).decode("utf-8"))
        Handler.calls.append(payload)
        if not self.headers.get("Authorization", "").startswith("Bearer "):
            self.send_response(401)
            self.end_headers()
            self.wfile.write(b'{"error":"missing auth"}')
            return
        key = (payload.get("size", "1536x1024"), payload.get("background") == "transparent")
        png = PREBUILT.get(key) or PREBUILT[("1536x1024", False)]
        body = json.dumps({"created": int(time.time()),
                           "data": [{"b64_json": base64.b64encode(png).decode()}]}).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


def main() -> int:
    prebuild()
    srv = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    port = srv.server_address[1]
    threading.Thread(target=srv.serve_forever, daemon=True).start()

    tmp = Path(tempfile.mkdtemp(prefix="artgen-selftest-"))
    cfg = {
        "base_url": f"http://127.0.0.1:{port}",
        "endpoint_path": "/v1/images/generations",
        "model": "selftest-model",
        "api_key_env": "SELFTEST_KEY",
        "auth": {"header": "Authorization", "scheme": "Bearer"},
        "request_timeout_sec": 30,
        "download_timeout_sec": 30,
        "retries": 1,
        "size_profiles": {"landscape": "1536x1024", "square": "1024x1024",
                          "portrait": "1024x1536"},
        "transparent_mode": "api",
        "extra_body": {},
        "supports_response_format": False,
        "output_root": str(tmp / "out"),
        "write_meta": True,
        "manifest_path": str(tmp / "manifest.json"),
        "record_doc": str(tmp / "record.md"),
    }
    (tmp / "config.json").write_text(json.dumps(cfg, ensure_ascii=False), encoding="utf-8")
    (tmp / ".env").write_text("SELFTEST_KEY=sk-selftest\n", encoding="utf-8")

    argv = sys.argv
    sys.argv = ["artgen.py", "--config", str(tmp / "config.json"), "--env", str(tmp / ".env"),
                "--only", "bg_stairs,icon_key", "--force"]
    try:
        rc = artgen.main()
    finally:
        sys.argv = argv
        srv.shutdown()

    out_root = tmp / "out"
    bg = out_root / "Assets/Art/Level/D225_BG_Stairs_AI.png"
    icon = out_root / "Assets/Art/Items/D225_Icon_StairKey.png"
    ok = True
    for label, path, want in (("场景背景", bg, (1920, 1080)), ("图标", icon, (512, 512))):
        if not path.exists():
            print(f"[FAIL] {label} 没生成：{path}")
            ok = False
            continue
        got = Image.open(path).size
        print(f"[{'OK' if got == want else 'FAIL'}] {label} 尺寸 {got[0]}x{got[1]}（期望 {want[0]}x{want[1]}）")
        ok &= got == want

    if icon.exists():
        im = Image.open(icon).convert("RGBA")
        alpha = im.getchannel("A")
        hist = alpha.histogram()
        transparent_ratio = hist[0] / (im.size[0] * im.size[1])
        good = transparent_ratio > 0.3
        print(f"[{'OK' if good else 'FAIL'}] 图标透明像素占比 {transparent_ratio:.0%}（洋红底已抠掉）")
        ok &= good

    doc = tmp / "record.md"
    man = tmp / "manifest.json"
    if doc.exists() and man.exists():
        text = doc.read_text(encoding="utf-8")
        items = json.loads(man.read_text(encoding="utf-8")).get("items", {})
        good = len(items) >= 2 and "提示词全文" in text and "bg_stairs" in text
        print(f"[{'OK' if good else 'FAIL'}] manifest {len(items)} 条 / 记录文档 {len(text)} 字符")
        ok &= good
    else:
        print("[FAIL] manifest 或记录文档没生成")
        ok = False

    print(f"[{'OK' if Handler.calls else 'FAIL'}] 假接口收到 {len(Handler.calls)} 次请求"
          f"（model={Handler.calls[0]['model'] if Handler.calls else '-'}）")
    ok &= bool(Handler.calls)

    print(f"\n临时目录：{tmp}")
    print("自检通过 ✔" if ok else "自检失败 ✘")
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
