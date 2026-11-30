"""按 alpha 生成两样东西（给 gfdtool fit8 做「按轮廓切几何」）：
1) 掩码 bin     —— 头部 b'AOA1' + u32 宽 + u32 高 + 宽*高 字节（1=保留）
2) *_cut.DDS    —— 背景用"邻域膨胀色"填充的 DXT1（避免边缘泛红）

从 2026-11-29 起：**先按 alpha 裁掉四周透明边**，再等比缩放到长边 = n。
原因：素材图里人物只占画布 52%~56% 的面积，直接铺满包围盒会让立绘只有应有大小的六成，
在游戏里就是「立绘太小、位置偏下」。裁边后图形 == 立绘轮廓，包围盒 == 立绘，尺寸才准。
纹理是**非正方形**（宽高比 = 立绘真实宽高比），必须的，否则会被压扁。

用法: python make_cut.py [源PNG] [输出DDS] [掩码bin] [N=1024] [不裁边=0]
也可被 aoa_all.py 当模块 import：make_cut(src, dst, mask, n, crop=True)
"""
import os
import struct
import sys
import numpy as np
from PIL import Image, ImageFilter
from aoa_build import encode_bc1

MASK_MAGIC = b"AOA1"


def dds_header_plain(w, h):
    """单层、无 mip 的 DXT1 头 —— 字段照抄游戏自己 EPL 里内嵌的贴图（mip=0、无 linear size）。"""
    return (b"DDS " + struct.pack("<I", 124) +
            struct.pack("<I", 0x00100007) +          # CAPS|HEIGHT|WIDTH|PIXELFORMAT
            struct.pack("<II", h, w) +
            struct.pack("<I", 0) +                   # pitchOrLinear
            struct.pack("<I", 0) +                   # depth
            struct.pack("<I", 0) +                   # mipmapcount
            b"\0" * 44 +
            struct.pack("<I", 32) + struct.pack("<I", 0x4) + b"DXT1" +
            struct.pack("<I", 0) + b"\0" * 16 +
            struct.pack("<I", 0x001000) +            # TEXTURE
            struct.pack("<I", 0) * 4)


def _fit4(v):
    return max(4, int(round(v / 4.0)) * 4)


def make_cut(src, dst, mask, n=1024, crop=True, sharpen=70, verbose=True):
    """src: 源 PNG；dst: 输出 DDS；mask: 输出掩码；n: 长边像素；crop: 先按 alpha 裁边"""
    img = Image.open(src).convert("RGBA")
    if crop:
        bb = img.getchannel("A").point(lambda v: 255 if v >= 16 else 0).getbbox()
        if bb:
            img = img.crop(bb)
    fw, fh = img.size
    if fw >= fh:
        W, H = n, _fit4(fh * n / fw)
    else:
        W, H = _fit4(fw * n / fh), n
    img = img.resize((W, H), Image.LANCZOS)

    a = np.asarray(img).astype(np.float32)
    rgb = a[:, :, :3].copy()
    alpha = a[:, :, 3].copy() / 255.0

    keep = a[:, :, 3] >= 128
    with open(mask, "wb") as f:
        f.write(MASK_MAGIC + struct.pack("<II", W, H) + keep.astype(np.uint8).flatten().tobytes())

    # ---- 透明区的 RGB 用最近的可见像素颜色填满（迭代膨胀），避免 DXT1 边缘采到背景色
    known = alpha > 0.0
    work = rgb.copy()
    for _ in range(48):
        if known.all():
            break
        acc = np.zeros_like(work)
        cnt = np.zeros(work.shape[:2], np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                sh = np.roll(np.roll(work, dy, axis=0), dx, axis=1)
                k = np.roll(np.roll(known, dy, axis=0), dx, axis=1)
                acc += sh * k[:, :, None]
                cnt += k
        fill = (~known) & (cnt > 0)
        work[fill] = acc[fill] / cnt[fill][:, None]
        known = known | fill

    # ---- 半透明像素按其 alpha 与背后膨胀色混合（几何只保留 alpha>=128 的部分）
    out = rgb * alpha[:, :, None] + work * (1.0 - alpha[:, :, None])
    out = np.clip(out, 0, 255).astype(np.uint8)

    # ---- 轻度锐化：素材里的人物只有 500~600 px，放大到 1024 会发软，UnsharpMask 找回来一点
    if sharpen:
        im = Image.fromarray(out, "RGB").filter(
            ImageFilter.UnsharpMask(radius=1.1, percent=sharpen, threshold=3))
        out = np.asarray(im)

    payload = encode_bc1(out)
    hdr = dds_header_plain(W, H)
    with open(dst, "wb") as f:
        f.write(hdr + payload)
    if verbose:
        print("  裁后 %dx%d → 贴图 %dx%d（%d 字节）；保留 %d px（%.1f%%）"
              % (fw, fh, W, H, len(hdr) + len(payload), int(keep.sum()),
                 keep.sum() * 100.0 / keep.size))
    return dst, mask, (W, H)


if __name__ == "__main__":
    s = sys.argv[1] if len(sys.argv) > 1 else r"D:\ModMaker\P5RMod\素材\Joker1.png"
    d = sys.argv[2] if len(sys.argv) > 2 else r"D:\ModMaker\_tut\_Joker1_cut.DDS"
    m = sys.argv[3] if len(sys.argv) > 3 else r"D:\ModMaker\_tut\_mask.bin"
    nn = int(sys.argv[4]) if len(sys.argv) > 4 else 1024
    cr = not (len(sys.argv) > 5 and sys.argv[5] == "0")
    make_cut(s, d, m, nn, crop=cr)
