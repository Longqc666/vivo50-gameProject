#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
D225 美术资产批量生成工具（OpenAI 兼容 /v1/images/generations）

用法（在 D:\\gameProject 下）：
    py -3 repo/tools/artgen/artgen.py --list
    py -3 repo/tools/artgen/artgen.py --dry-run
    py -3 repo/tools/artgen/artgen.py
    py -3 repo/tools/artgen/artgen.py --only bg_corridor,icon_fuse
    py -3 repo/tools/artgen/artgen.py --category scene --force

密钥从 tools/artgen/.env 读，配置在 tools/artgen/config.json，
清单在 tools/artgen/assets.json。只依赖标准库 + Pillow。
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import json
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone
from pathlib import Path

try:
    from PIL import Image, ImageChops
except ImportError:  # pragma: no cover
    print("需要 Pillow：py -3 -m pip install pillow")
    raise SystemExit(2)

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")

TZ = timezone(timedelta(hours=8))
HERE = Path(__file__).resolve().parent
REPO_DIR = HERE.parents[1]              # ...\repo
WORKSPACE = REPO_DIR.parent             # ...\gameProject

CHROMA = (255, 0, 255)
CHROMA_HINT = ("isolated on a pure flat solid magenta #FF00FF background, "
               "no shadow, no gradient, no floor, hard clean edges around the object")


def now_str() -> str:
    return datetime.now(TZ).strftime("%Y-%m-%d %H:%M:%S")


def log(msg: str) -> None:
    print(msg, flush=True)


# ---------------------------------------------------------------- 配置读取

def load_env(path: Path) -> dict:
    data = {}
    if not path.exists():
        return data
    for raw in path.read_text(encoding="utf-8-sig", errors="replace").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        if line.startswith("export "):
            line = line[7:].strip()
        if "=" not in line:
            continue
        k, v = line.split("=", 1)
        v = v.strip()
        if len(v) >= 2 and v[0] == v[-1] and v[0] in "\"'":
            v = v[1:-1]
        data[k.strip()] = v
    return data


def load_json(path: Path, label: str) -> dict:
    if not path.exists():
        raise SystemExit(f"找不到 {label}：{path}")
    try:
        return json.loads(path.read_text(encoding="utf-8-sig"))
    except json.JSONDecodeError as exc:
        raise SystemExit(f"{label} 不是合法 JSON：{exc}")


def resolve_config(cli_config: Path | None, env: dict) -> tuple[dict, Path]:
    cfg_path = cli_config or (HERE / "config.json")
    if not cfg_path.exists():
        cfg_path = HERE / "config.example.json"
        log(f"[提示] 没有 config.json，临时用 config.example.json（{cfg_path.name}）")
    cfg = load_json(cfg_path, "配置文件")

    if env.get("ARTPROV_BASE_URL"):
        cfg["base_url"] = env["ARTPROV_BASE_URL"]
    if env.get("ARTPROV_MODEL"):
        cfg["model"] = env["ARTPROV_MODEL"]
    return cfg, cfg_path


def resolve_key(cfg: dict, env: dict) -> str:
    key_env = cfg.get("api_key_env", "ARTPROV_API_KEY")
    key = env.get(key_env, "") or ""
    if not key or key.startswith("sk-在这里"):
        raise SystemExit(
            f"缺少 API Key。\n"
            f"  1) 复制 tools/artgen/.env.example 为 tools/artgen/.env\n"
            f"  2) 把 {key_env}=你的key 填进去\n"
            f"  3) 重新运行"
        )
    return key.strip()


# ---------------------------------------------------------------- HTTP

class ApiError(RuntimeError):
    def __init__(self, message: str, status: int | None = None, body: str = ""):
        super().__init__(message)
        self.status = status
        self.body = body


def _build_headers(cfg: dict, key: str, with_json: bool = True) -> dict:
    auth = cfg.get("auth") or {}
    header = auth.get("header", "Authorization")
    scheme = auth.get("scheme", "Bearer")
    headers = {header: f"{scheme} {key}".strip() if scheme else key}
    if with_json:
        headers["Content-Type"] = "application/json"
    return headers


_OPENERS: list = []


def configure_http(cfg: dict) -> None:
    """决定走不走代理。

    proxy: "none"（默认，直连；直连失败会再试系统代理）
           "system"（跟随系统/环境变量代理）
           "http://127.0.0.1:7890"（指定代理）
    很多机器的系统代理会 MITM 证书，而 Python 自带的 CA 不认，直连反而最稳。
    """
    global _OPENERS
    mode = str(cfg.get("proxy", "none")).strip().lower()
    if mode == "system":
        _OPENERS = [urllib.request.build_opener()]
    elif mode in ("", "none", "off", "false"):
        _OPENERS = [
            urllib.request.build_opener(urllib.request.ProxyHandler({})),
            urllib.request.build_opener(),
        ]
    else:
        _OPENERS = [urllib.request.build_opener(
            urllib.request.ProxyHandler({"http": mode, "https": mode}))]


def _opener_open(url: str, data: bytes | None, headers: dict, timeout: int):
    last: Exception | None = None
    for op in (_OPENERS or [urllib.request.build_opener()]):
        req = urllib.request.Request(
            url, data=data, headers=headers, method="POST" if data is not None else "GET")
        try:
            return op.open(req, timeout=timeout)
        except urllib.error.HTTPError:
            raise                      # 4xx/5xx 是业务错误，换代理也没用
        except urllib.error.URLError as exc:
            last = exc
    raise last or urllib.error.URLError("no usable network path")


def post_json(url: str, payload: dict, headers: dict, timeout: int,
              retries: int, label: str = "") -> dict:
    body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
    attempt = 0
    while True:
        attempt += 1
        try:
            with _opener_open(url, body, headers, timeout) as resp:
                raw = resp.read()
            try:
                return json.loads(raw.decode("utf-8", "replace"))
            except json.JSONDecodeError:
                raise ApiError(f"接口返回的不是 JSON：{raw[:300]!r}", status=200)
        except urllib.error.HTTPError as exc:
            text = ""
            try:
                text = exc.read().decode("utf-8", "replace")
            except Exception:
                pass
            if exc.code in (408, 409, 425, 429, 500, 502, 503, 504) and attempt <= retries:
                wait = min(5 * (2 ** (attempt - 1)), 60)
                log(f"    ! HTTP {exc.code}，{wait}s 后重试（{attempt}/{retries}）: {text[:160]}")
                time.sleep(wait)
                continue
            raise ApiError(f"HTTP {exc.code} {exc.reason}", status=exc.code, body=text)
        except urllib.error.URLError as exc:
            if attempt <= retries:
                wait = min(5 * (2 ** (attempt - 1)), 60)
                log(f"    ! 网络错误 {exc.reason}，{wait}s 后重试（{attempt}/{retries}）")
                time.sleep(wait)
                continue
            raise ApiError(f"网络错误：{exc.reason}")


def http_get_bytes(url: str, timeout: int) -> bytes:
    with _opener_open(url, None, {"User-Agent": "D225-artgen/1.0"}, timeout) as resp:
        return resp.read()


def encode_multipart(fields: dict, files: list[tuple[str, str, bytes, str]]):
    """files: [(字段名, 文件名, 内容, content-type)]"""
    boundary = uuid.uuid4().hex
    parts: list[bytes] = []
    for k, v in fields.items():
        parts.append(
            f'--{boundary}\r\nContent-Disposition: form-data; name="{k}"\r\n\r\n{v}\r\n'.encode())
    for name, filename, content, ctype in files:
        parts.append(
            (f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"; '
             f'filename="{filename}"\r\nContent-Type: {ctype}\r\n\r\n').encode())
        parts.append(content)
        parts.append(b"\r\n")
    parts.append(f"--{boundary}--\r\n".encode())
    return b"".join(parts), boundary


def post_multipart(url: str, fields: dict, files: list, headers: dict,
                   timeout: int, retries: int) -> dict:
    """带参考图的 images/edits 请求。"""
    body, boundary = encode_multipart(fields, files)
    hdrs = dict(headers)
    hdrs["Content-Type"] = f"multipart/form-data; boundary={boundary}"
    attempt = 0
    while True:
        attempt += 1
        try:
            with _opener_open(url, body, hdrs, timeout) as resp:
                raw = resp.read()
            try:
                return json.loads(raw.decode("utf-8", "replace"))
            except json.JSONDecodeError:
                raise ApiError(f"接口返回的不是 JSON：{raw[:300]!r}", status=200)
        except urllib.error.HTTPError as exc:
            text = ""
            try:
                text = exc.read().decode("utf-8", "replace")
            except Exception:
                pass
            if exc.code in (408, 409, 425, 429, 500, 502, 503, 504) and attempt <= retries:
                wait = min(5 * (2 ** (attempt - 1)), 60)
                log(f"    ! HTTP {exc.code}，{wait}s 后重试（{attempt}/{retries}）: {text[:160]}")
                time.sleep(wait)
                continue
            raise ApiError(f"HTTP {exc.code} {exc.reason}", status=exc.code, body=text)
        except urllib.error.URLError as exc:
            if attempt <= retries:
                wait = min(5 * (2 ** (attempt - 1)), 60)
                log(f"    ! 网络错误 {exc.reason}，{wait}s 后重试（{attempt}/{retries}）")
                time.sleep(wait)
                continue
            raise ApiError(f"网络错误：{exc.reason}")


def extract_image(resp: dict) -> tuple[str, str]:
    """返回 ("b64", 数据串) 或 ("url", 地址)。"""
    data = resp.get("data") or resp.get("images") or []
    if isinstance(data, dict):
        data = [data]
    if not data:
        raise ApiError("响应里没有图片数据：" + json.dumps(resp, ensure_ascii=False)[:400])
    item = data[0]
    if isinstance(item, str):
        return "b64", item.split(",", 1)[-1]
    # 有的中转把 task 结果放在 task_data / result 里
    for alt in ("task_data", "result", "output"):
        if isinstance(item.get(alt), dict):
            item = item[alt]
            break
    for field in ("b64_json", "b64", "image_base64", "base64"):
        if item.get(field):
            return "b64", str(item[field]).split(",", 1)[-1]
    for field in ("url", "image_url"):
        val = item.get(field)
        if isinstance(val, dict):
            val = val.get("url")
        if val:
            return "url", str(val)
    raise ApiError("无法识别的图片字段：" + json.dumps(item, ensure_ascii=False)[:300])


# ---------------------------------------------------------------- 图像处理

def fit_image(img: Image.Image, size: list[int], mode: str) -> Image.Image:
    if not size or mode == "none":
        return img
    tw, th = int(size[0]), int(size[1])
    if img.size == (tw, th):
        return img
    if mode == "contain":
        # 不透明图（背景/UI）等比缩放后铺在黑色画布上，避免出现透明边
        if img.mode != "RGBA":
            canvas = Image.new("RGB", (tw, th), (0, 0, 0))
            copy = img.copy()
            copy.thumbnail((tw, th), Image.LANCZOS)
            canvas.paste(copy, ((tw - copy.width) // 2, (th - copy.height) // 2))
            return canvas
        canvas = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
        copy = img.copy()
        copy.thumbnail((tw, th), Image.LANCZOS)
        canvas.paste(copy, ((tw - copy.width) // 2, (th - copy.height) // 2), copy)
        return canvas
    # cover：等比放大到盖满，再居中裁剪
    scale = max(tw / img.width, th / img.height)
    new = img.resize((max(1, round(img.width * scale)), max(1, round(img.height * scale))),
                     Image.LANCZOS)
    left = (new.width - tw) // 2
    top = (new.height - th) // 2
    return new.crop((left, top, left + tw, top + th))


def chroma_key(img: Image.Image, tol: int = 60, feather: int = 40) -> Image.Image:
    """把接近洋红(CHROMA)的像素抠成透明，带一点边缘羽化。"""
    rgba = img.convert("RGBA")
    px = rgba.load()
    w, h = rgba.size
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            dist = max(abs(r - CHROMA[0]), abs(g - CHROMA[1]), abs(b - CHROMA[2]))
            if dist <= tol:
                px[x, y] = (r, g, b, 0)
            elif dist <= tol + feather:
                t = (dist - tol) / feather
                px[x, y] = (r, g, b, int(a * t))
    return rgba


def has_alpha(img: Image.Image, threshold: int = 250) -> bool:
    """图里是否真的存在透明像素。"""
    if img.mode != "RGBA":
        return False
    return img.getchannel("A").getextrema()[0] < threshold


def save_png(img: Image.Image, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    if img.mode == "P":
        img = img.convert("RGBA")
    img.save(path, format="PNG", optimize=True)


def file_sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


META_SPRITE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def write_meta(png_path: Path) -> None:
    import uuid
    meta = png_path.with_suffix(png_path.suffix + ".meta")
    if meta.exists():
        return
    guid = uuid.uuid4().hex
    meta.write_text(META_SPRITE.format(guid=guid), encoding="utf-8")


# ---------------------------------------------------------------- 生成流程

def build_prompt(assets: dict, entry: dict) -> str:
    parts = [assets.get("global_style", "").strip()]
    cat_style = entry.get("style_override") or (assets.get("category_style") or {}).get(
        entry.get("category", ""), "")
    parts.append(str(cat_style).strip())
    parts.append(entry.get("prompt", "").strip())
    if entry.get("transparent") and entry.get("_chroma"):
        parts.append(CHROMA_HINT)
    entry_neg = (entry.get("negative") or "").strip()
    # negative_mode = "replace"：允许条目自带文字（比如写着数字的纸条），
    # 不再叠加全局的 no text 限制
    if entry.get("negative_mode") == "replace":
        neg = entry_neg
    else:
        neg = ", ".join(x for x in [assets.get("global_negative", "").strip(),
                                    entry_neg] if x)
    if neg:
        parts.append("Avoid: " + neg + ".")
    return ". ".join(p for p in parts if p)


def build_payload(cfg: dict, entry: dict, prompt: str, with_optionals: bool) -> dict:
    profile = entry.get("profile", "landscape")
    sizes = cfg.get("size_profiles", {})
    size = entry.get("request_size") or sizes.get(profile) or "1024x1024"
    payload = {
        "model": cfg.get("model", "gpt-image-1"),
        "prompt": prompt,
        "n": int(entry.get("n", 1)),
        "size": size,
    }
    if cfg.get("supports_response_format"):
        payload["response_format"] = cfg.get("response_format", "b64_json")

    if with_optionals and entry.get("transparent"):
        mode = cfg.get("transparent_mode", "api")
        if mode == "api":
            payload["background"] = "transparent"
            payload["output_format"] = "png"
    payload.update(cfg.get("extra_body") or {})
    return payload


def generate_one(cfg: dict, assets: dict, entry: dict, key: str, args) -> dict:
    eid = entry["id"]
    prompt = build_prompt(assets, entry)
    out_path = (WORKSPACE / cfg.get("output_root", "repo") / entry["output"]).resolve()
    rel_path = out_path.relative_to(WORKSPACE / cfg.get("output_root", "repo")).as_posix()

    if out_path.exists() and not args.force:
        log(f"[skip] {eid:<22} 已存在：{rel_path}")
        return {"id": eid, "skipped": True, "file": rel_path, "abs": str(out_path)}

    url = cfg["base_url"].rstrip("/") + cfg.get("endpoint_path", "/v1/images/generations")
    headers = _build_headers(cfg, key)
    t0 = time.time()

    reference = entry.get("reference")
    if reference:
        url = cfg["base_url"].rstrip("/") + cfg.get("edits_path", "/v1/images/edits")

    if args.dry_run:
        log(f"[dry]  {eid:<22} {url}" + (f"  (参考图 {reference})" if reference else ""))
        log(f"        payload = {json.dumps(build_payload(cfg, entry, prompt, True), ensure_ascii=False)}")
        log(f"        output  = {rel_path}")
        return {"id": eid, "dry_run": True, "file": rel_path}

    payload = build_payload(cfg, entry, prompt, True)
    log(f"[{eid}] 请求中 ... model={payload['model']} size={payload['size']}"
        + (f" 参考图={Path(reference).name}" if reference else ""))
    try:
        if reference:
            ref_path = (WORKSPACE / cfg.get("output_root", "repo") / reference).resolve()
            if not ref_path.exists():
                log(f"[{eid}] 参考图不存在：{ref_path}")
                return {"id": eid, "error": f"reference missing: {ref_path}"}
            files = [("image", ref_path.name, ref_path.read_bytes(), "image/png")]
            fields = {k: str(v) for k, v in payload.items()}
            resp = post_multipart(url, fields, files, headers,
                                  cfg.get("request_timeout_sec", 300), cfg.get("retries", 3))
        else:
            try:
                resp = post_json(url, payload, headers, cfg.get("request_timeout_sec", 300),
                                 cfg.get("retries", 3), eid)
            except ApiError as exc:
                # 中转站常常不认 background / output_format：去掉可选参数再试一次
                if exc.status == 400 and "background" in payload:
                    log("    ! 400 且带 transparent 参数，去掉 background/output_format 重试")
                    payload.pop("background", None)
                    payload.pop("output_format", None)
                    resp = post_json(url, payload, headers, cfg.get("request_timeout_sec", 300),
                                     cfg.get("retries", 3), eid)
                else:
                    raise
    except ApiError as exc:
        detail = (exc.body or "").strip()
        log(f"[{eid}] 失败：{exc}" + (f"\n  接口返回：{detail[:800]}" if detail else ""))
        return {"id": eid, "error": str(exc), "body": detail[:2000]}

    try:
        kind, val = extract_image(resp)
    except ApiError as exc:
        log(f"[{eid}] 解析失败：{exc}")
        return {"id": eid, "error": str(exc)}

    if kind == "url":
        try:
            blob = http_get_bytes(val, cfg.get("download_timeout_sec", 120))
        except Exception as dlexc:
            log(f"[{eid}] 下载图片失败：{dlexc}（URL: {val[:120]}）")
            return {"id": eid, "error": f"download failed: {dlexc}"}
    else:
        try:
            blob = base64.b64decode(val)
        except Exception as exc:
            log(f"[{eid}] base64 解码失败：{exc}")
            return {"id": eid, "error": f"bad base64: {exc}"}

    import io
    src = Image.open(io.BytesIO(blob))
    src.load()
    src_size = src.size
    img = src

    if entry.get("transparent"):
        img = img.convert("RGBA")
        mode = cfg.get("transparent_mode", "api")
        if mode == "chroma":
            img = chroma_key(img)
            if not has_alpha(img):
                log("    ! 抠图后仍全不透明：确认接口返回的是纯洋红(#FF00FF)背景")
        elif not has_alpha(img):
            # 中转站常常不支持 background=transparent，拿回来是不透明图，兜底抠洋红
            keyed = chroma_key(img)
            if has_alpha(keyed):
                img = keyed
                log("    · 接口返回的是不透明图，已按洋红背景自动抠图")
            else:
                log("    ! 接口返回不透明图且背景不是洋红，透明底无法自动处理："
                    "把 config.json 的 transparent_mode 改成 \"chroma\" 再 --force 重跑")

    img = fit_image(img, entry.get("size"), entry.get("fit", "cover"))
    if not entry.get("transparent"):
        img = img.convert("RGB")

    save_png(img, out_path)
    if cfg.get("write_meta"):
        write_meta(out_path)

    elapsed = time.time() - t0
    sha = file_sha256(out_path)
    mb = out_path.stat().st_size / 1024 / 1024
    log(f"[{eid}] ok  {src_size[0]}x{src_size[1]} -> {img.width}x{img.height}"
        f"  {mb:.2f} MB  {elapsed:.1f}s  -> {rel_path}")

    return {
        "id": eid,
        "category": entry.get("category", ""),
        "file": rel_path,
        "abs": str(out_path),
        "prompt": prompt,
        "model": payload["model"],
        "base_url": cfg["base_url"],
        "request_size": payload["size"],
        "final_size": [img.width, img.height],
        "sha256": sha,
        "created_at": now_str(),
        "elapsed_sec": round(elapsed, 1),
        "notes": entry.get("notes", ""),
    }


# ---------------------------------------------------------------- 记录

def load_manifest(path: Path) -> dict:
    if path.exists():
        try:
            return json.loads(path.read_text(encoding="utf-8"))
        except Exception:
            pass
    return {"items": {}}


def render_record(manifest: dict, path: Path) -> None:
    items = [v for v in manifest.get("items", {}).values() if v.get("sha256")]
    items.sort(key=lambda x: x.get("created_at", ""))
    lines = [
        "# AI 生成素材记录",
        "",
        "> 本文件由 `tools/artgen/artgen.py` 自动生成，请勿手改；重新生成资产后会整体刷新。",
        "> 课程要求「AI 生成素材需说明使用方式和人工复核」（策划案 §13），本表用于登记。",
        "> 复核人一栏仍需成员5 / 美术负责人人工填写，并核对画面内容与提示词一致。",
        "",
        f"- 最近更新：{now_str()}",
        f"- 生成模型：`{manifest.get('model', '')}`",
        f"- 接口地址：`{manifest.get('base_url', '')}`",
        f"- 资产条数：{len(items)}",
        "",
        "## 1. 汇总",
        "",
        "| # | ID | 文件 | 类别 | 最终尺寸 | 生成时间 | SHA256（前 12） |",
        "|---|---|---|---|---|---|---|",
    ]
    for i, it in enumerate(items, 1):
        size = it.get("final_size") or ["", ""]
        lines.append(
            f"| {i} | `{it['id']}` | `{it['file']}` | {it.get('category', '')} | "
            f"{size[0]}×{size[1]} | {it.get('created_at', '')} | `{str(it.get('sha256', ''))[:12]}` |"
        )
    lines += ["", "## 2. 提示词全文", ""]
    for it in items:
        lines += [
            f"### `{it['id']}`",
            "",
            f"- 文件：`{it['file']}`",
            f"- 请求尺寸：{it.get('request_size', '')} → 输出："
            f"{(it.get('final_size') or ['', ''])[0]}×{(it.get('final_size') or ['', ''])[1]}",
            f"- 模型：`{it.get('model', '')}`",
            f"- 生成时间：{it.get('created_at', '')}",
            f"- 用途：{it.get('notes', '') or '—'}",
            "- 提示词：",
            "",
            "```text",
            it.get("prompt", ""),
            "```",
            "",
            f"- 人工复核：待填（复核人：____；是否可用于当前场景：是/否；修改说明：____）",
            "",
        ]
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("\n".join(lines), encoding="utf-8")


# ---------------------------------------------------------------- 入口

def select_entries(assets: dict, args) -> list[dict]:
    entries = [e for e in assets.get("entries", []) if e.get("enabled", True)]
    if args.category:
        wanted = {c.strip() for c in args.category.split(",") if c.strip()}
        entries = [e for e in entries if e.get("category") in wanted]
    if args.only:
        wanted = {x.strip() for raw in args.only for x in raw.split(",") if x.strip()}
        unknown = wanted - {e["id"] for e in assets.get("entries", [])}
        if unknown:
            raise SystemExit(f"--only 里有不存在的 id：{', '.join(sorted(unknown))}")
        entries = [e for e in assets.get("entries", []) if e["id"] in wanted]
    return entries


def print_list(assets: dict) -> None:
    entries = assets.get("entries", [])
    print(f"{'ID':<24}{'类别':<12}{'输出文件':<52}{'尺寸':<12}状态")
    print("-" * 108)
    for e in entries:
        size = e.get("size") or []
        size_s = f"{size[0]}x{size[1]}" if size else "-"
        path = (WORKSPACE / "repo" / e["output"])
        state = "已存在" if path.exists() else "待生成"
        if not e.get("enabled", True):
            state = "已禁用"
        print(f"{e['id']:<24}{e.get('category', ''):<12}{e['output']:<52}{size_s:<12}{state}")
    print(f"\n共 {len(entries)} 条；已存在 "
          f"{sum(1 for e in entries if (WORKSPACE / 'repo' / e['output']).exists())} 条")


def main() -> int:
    ap = argparse.ArgumentParser(description="D225 美术资产批量生成（OpenAI 兼容接口）")
    ap.add_argument("--config", type=Path, help="配置文件，默认 tools/artgen/config.json")
    ap.add_argument("--assets", type=Path, default=HERE / "assets.json", help="资产清单")
    ap.add_argument("--env", type=Path, default=HERE / ".env", help="密钥文件")
    ap.add_argument("--only", action="append", help="只生成指定 id，逗号分隔，可重复")
    ap.add_argument("--category", help="只生成某类别：scene,icon,character,ui")
    ap.add_argument("--force", action="store_true", help="已存在也重新生成（会花钱）")
    ap.add_argument("--dry-run", action="store_true", help="只打印请求，不真正调用")
    ap.add_argument("--list", action="store_true", help="列出资产与状态")
    ap.add_argument("--write-meta", action="store_true", help="同时生成 Unity .meta（PPU 100）")
    args = ap.parse_args()

    assets = load_json(args.assets, "资产清单").copy()
    if not assets:
        raise SystemExit(f"资产清单没有有效内容：{args.assets}")

    if args.list:
        print_list(assets)
        return 0

    env = load_env(args.env)
    cfg, cfg_path = resolve_config(args.config, env)
    if args.dry_run and not env.get(cfg.get("api_key_env", "ARTPROV_API_KEY")):
        key = "DRY-RUN-NO-KEY"
    else:
        key = resolve_key(cfg, env)
    if args.write_meta:
        cfg["write_meta"] = True
    configure_http(cfg)

    entries = select_entries(assets, args)
    if not entries:
        raise SystemExit("没有选中任何条目，检查 --only / --category")

    log(f"配置：{cfg_path}")
    log(f"接口：{cfg['base_url'].rstrip('/')}{cfg.get('endpoint_path')}  model={cfg.get('model')}")
    log(f"待处理 {len(entries)} 条" + ("（dry-run，不发送请求）" if args.dry_run else "")
        + ("（--force 覆盖已有）" if args.force else ""))

    results = []
    for idx, entry in enumerate(entries, 1):
        log(f"\n--- [{idx}/{len(entries)}] {entry['id']} ---")
        results.append(generate_one(cfg, assets, entry, key, args))

    if args.dry_run:
        log("\ndry-run 结束，未改动任何文件。")
        return 0

    manifest_path = REPO_DIR / cfg.get("manifest_path", "tools/artgen/manifest.json")
    manifest = load_manifest(manifest_path)
    manifest["model"] = cfg.get("model", "")
    manifest["base_url"] = cfg.get("base_url", "").rstrip("/")
    manifest.setdefault("items", {})
    ok = 0
    for res in results:
        if res.get("sha256"):
            manifest["items"][res["id"]] = res
            ok += 1
    manifest["updated_at"] = now_str()
    manifest_path.parent.mkdir(parents=True, exist_ok=True)
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")

    record_path = REPO_DIR / cfg.get("record_doc", "docs/AI素材生成记录.md")
    render_record(manifest, record_path)

    failed = [r for r in results if r.get("error")]
    skipped = [r for r in results if r.get("skipped")]
    log(f"\n完成：新生成 {ok} 张，跳过 {len(skipped)} 张，失败 {len(failed)} 张")
    log(f"记录：{record_path}")
    log(f"清单：{manifest_path}")
    if failed:
        for r in failed:
            log(f"  - {r['id']}: {r.get('error')}")
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
