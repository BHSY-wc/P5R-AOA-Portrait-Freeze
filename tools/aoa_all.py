"""P5R 全角色总攻击立绘替换 —— 一键出包

对每个角色做两样东西：
  0:07  BATTLE/GUI/BKSK_P_BCxxxx.DDS   — 1024² DXT1 + 11 级 mip，红底合成（699,192 字节）
  0:13  BKSK_xxxx_CTE.EPL              — 按 alpha 轮廓切几何，贴 1024 宽 DXT1

用法（默认素材目录 = D:\ModMaker\P5RMod\素材\正式版比目鱼素材）：
  python aoa_all.py                     # 处理素材目录里能认出来的所有角色
  python aoa_all.py --only 霞            # 只做一个
  python aoa_all.py --dir <素材目录>     # 换素材目录
  python aoa_all.py --stage             # 只出到 _tut/out，不复制进 mod 目录

素材文件名包含角色名即可（01_Joker.png、霞.png 都行）。0:13 的构图 = 整张图铺在角色原包围盒上，
0:07 的构图 = 裁掉全透明边后按身高比例贴到红底（与原版一致的 0.78 高、左侧锚点）。
"""
import os
import re
import sys
import shutil
import subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from PIL import Image                     # noqa: E402
import aoa_build                          # noqa: E402
from make_cut import make_cut             # noqa: E402

GFDTOOL = os.path.join(HERE, "gfdtool", "bin", "Debug", "net8.0", "gfdtool.exe")
CTE = os.path.join(HERE, "cte_dec")
OUT = os.path.join(HERE, "out")
MOD = r"D:\downlode\P5RMod\ReLoad2\Mods\p5r.aoa.portrait"          # 0:13 那个 mod
CPK = os.path.join(MOD, "P5REssentials", "CPK", "AOA_PORTRAIT.CPK")
MOD07 = r"D:\downlode\P5RMod\ReLoad2\Mods\p5r.aoa.portrait07"       # 0:07 独立 mod
CPK07 = os.path.join(MOD07, "P5REssentials", "CPK", "AOA_PORTRAIT07.CPK")
PNG07 = r"D:\ModMaker\P5RMod\素材\0-07导出"                          # 0:07 成图 PNG 导出

# ------------------------------------------------------------------ 角色表
# bc    : 0:07 的贴图槽（None = 该角色没有 0:07）
# epl   : 0:13 的 EPL 名（不含 BKSK_ / _CTE）
# k     : 角色段在 EPL 里的 GFS0 序号
# keep  : 名字包含它的子树原样保留（不参与定框）
# drop  : 名字包含它的子树删掉（不参与定框）
# strip : 同文件或独立文件里要整段清空的 (文件名, [段号])
# crop  : 0:13 贴图先按 alpha 裁掉透明边（裁边后包围盒 == 立绘，尺寸才准）
# fit_scale / fit_offy / fit_offx : fit8 的缩放与位移（offy=0.1 就是往上挪 10% 平面高度）
#
# 2026-11-29 16:30 校准依据：游戏里截图量出「原版立绘高」和「当前立绘高」，反推平面在屏幕上
# 的高度 F_p = 当前立绘高 / 立绘在素材画布里的占比，再取 scale = 0.96 / F_p、offy = (中心 - 0.48) / 0.96，
# 目标 = 立绘从画面顶到画面底、水平居中在模型原点。
CHARS = [
    # Joker：素材只是把 1024 那张塞进 2048 画布（内容仍是 983×906 像素），
    # 用 crop 把它裁回立绘轮廓、贴图出 1024 —— 与上一版观感一致，且不被画布留白缩小。
    dict(key="Joker",  alias=["joker", "主人公", "主角"], bc="BC0001", epl="HERO",    k=3,
         crop=True, tex=1024),
    # 警戒带+涂鸦：用 keep 而不是「不删」——原样保留、但不参与定框，
    # 否则那两条彩带把包围盒从 29.8 撑到 50.2，立绘会被挤小、往右偏一大截。
    dict(key="龙司",   alias=["竜司", "ryuji"],           bc="BC0002", epl="REIJI",   k=3,
         keep="caution,paint", crop=True, fit_scale=0.724, fit_offy=0.135),
    # 椅子保留：段内的 chair 组「保留且不参与定框」，k2 的椅子底座、独立椅子文件都不动；
    # 只清掉卷状小道具 HAMAKI。
    # 2026-11-29 23:25 用户实测：还是太小 → scale 0.782→1.10（放大约 1.41 倍）。
    # 放大是绕段内包围盒中心长的，下沿会跟着往下掉一半，所以 offy 同步抬回去，
    # 保持「下沿世界坐标不动」= 仍然坐在原来的椅子高度上（下沿 y≈197.9）；
    # offx 按宽度反向折算，保证横向绝对位移不变（仍左移约 2.05）。
    # 2026-11-29 23:55 换「~升级」图（描边版）：need=升级 保证不会退回旧图
    dict(key="摩尔加纳", alias=["モルガナ", "摩根纳", "mona"], need=["升级"], bc="BC0003", epl="MORGANA", k=4,
         keep="chair", crop=True, fit_scale=1.100, fit_offy=0.109, fit_offx=-0.071,
         strip=[("BKSK_MORGANA_HAMAKI_CTE", [1])]),
    # 2026-11-29 23:25 用户实测：再往右一点 → offx 0.07→0.11（右移约 1.1 单位）
    dict(key="杏",     alias=["ann"],                need=["升级"], bc="BC0004", epl="AN",      k=3,
         crop=True, fit_scale=0.729, fit_offy=0.070, fit_offx=0.110),
    # 2026-11-29 23:55 用户实测：偏小 → scale 0.692→0.95（高 17.99→24.70，+37%，半身构图）
    dict(key="祐介",   alias=["yusuke", "佑介", "喜多川"], bc="BC0005", epl="YUGO",    k=3,
         crop=True, fit_scale=0.950, fit_offy=0.083),
    # 2026-11-29 23:55 用户实测：往右 → offx 0→0.07（宽 35.59，右移约 2.5 单位）
    dict(key="真",     alias=["makoto"],                   bc="BC0006", epl="MAKOTO",  k=2,
         crop=True, fit_scale=0.741, fit_offy=0.146, fit_offx=0.070),
    # 椅子+桌子+茶壶都在 k2（同一个段，151 节点），所以不能再 strip k2：
    # 之前「桌子不可见」就是 k2 被整段清空连椅子一起带走了。现在 k2 原样不动，只换 k4 的立绘。
    # 2026-11-29 22:55 用户实测：原版只露上半身喝茶，我们的图露了全身 → 放大 1.52 倍并下移
    # scale 0.758→1.15（平面 33.43→44.5，头高恢复到接近原版人物比例）、offy -0.02→-0.18（下移约 0.16×高）
    dict(key="春",     alias=["haru"],                     bc="BC0007", epl="RANKO",   k=4,
         keep="chair", crop=True, fit_scale=1.150, fit_offy=-0.180, fit_offx=0.050),
    dict(key="明智",   alias=["akechi"], need=[], avoid=["黑暗"], bc="BC0009", epl="AKETI",   k=3,
         crop=True, fit_scale=0.847, fit_offy=0.021),
    dict(key="明智B",  alias=["akechi", "明智"], need=["黑暗"], avoid=[], bc=None, epl="AKETI_B", k=3,
         drop="chain", crop=True, fit_scale=0.847, fit_offy=0.021),
    dict(key="霞",     alias=["kasumi", "uzuki"], need=["升级"], bc="BC0010", epl="UZUKI",   k=4,
         keep="frame_full"),
    # 双叶：**k2 是 3D 模型（从 UFO 上下来那段），k14 才是点阵立绘**。
    # 上一版错换了 k2，所以下场动画里的模型消失、而原本的点阵立绘还在。
    # 现在只换 k14，模型和动画都留着，落地后再切成我们的立绘。
    dict(key="双叶",   alias=["futaba"],             need=["升级"], bc=None,     epl="FUTABA",   k=14,
         crop=True, fit_scale=0.600, fit_offy=0.060, fit_offx=0.35),
]

REF_BBOX = {}   # 每个 0:07 槽位的原版剪影框缓存
H07_SCALE = 0.85   # 0:07 卡片的整体缩放（2026-11-30 用户要求全体缩小一档）
# 每个素材「鼻底」（鼻子下缘、嘴上方那条线）在 alpha≥128 裁切框里的高度占比。
# 2026-11-30 用户定的统一基准：Joker 卡上鼻底正好压在卡片中线，观感最好，
# 所以九张一律把鼻底钉在 y=512。比例是在成品卡（1024 方）上用 5% 刻度尺逐张量出来、
# 再按 r_new = r_old + (鼻底卡内占比 - 0.5) * 1024 / th 反算的。
NOSE_CY = {
    "BC0001": 0.320,  # Joker   （用户实测「完美」，不动）
    "BC0002": 0.413,  # 龙司
    "BC0003": 0.258,  # 摩尔加纳
    "BC0004": 0.370,  # 杏
    "BC0005": 0.377,  # 祐介
    "BC0006": 0.360,  # 真
    "BC0007": 0.241,  # 春
    "BC0009": 0.283,  # 明智
    "BC0010": 0.363,  # 霞
}
# 人脸中心的横向位置（占图片宽度比例）。head_anchor 只认「上沿那条宽带的中位 x」，
# 明智那张右手横向伸出，会被当成头的一部分，算出来偏左 350px，所以手填。
FACE_CX = {
    "BC0009": 0.670,  # 明智：脸在源图 65% 宽处（右手伸向画面左侧干扰了自动检测）
}
# 横向微调（卡片像素，正=右移）
X07 = {}


def orig_silhouette(slot):
    """从原版 DDS 里抠出人物剪影框：红底 → 非红像素 → 去掉贴边 3px 噪点 → 0.5/99.5 分位。"""
    if slot in REF_BBOX:
        return REF_BBOX[slot]
    import numpy as np
    path = os.path.join(HERE, "gui_dec", "BKSK_P_%s.DDS.dec" % slot)
    a = np.array(Image.open(path).convert("RGB")).astype(np.int32)
    red = (a[:, :, 0] > 150) & (a[:, :, 1] < 90) & (a[:, :, 2] < 90)
    m = ~red
    m[:3, :] = False; m[-3:, :] = False; m[:, :3] = False; m[:, -3:] = False
    ys, xs = np.where(m)
    x1, x2 = np.percentile(xs, [0.5, 99.5])
    y1, y2 = np.percentile(ys, [0.5, 99.5])
    REF_BBOX[slot] = (float(x1), float(y1), float(x2), float(y2))
    return REF_BBOX[slot]


def find_image(folder, entry):
    """按文件名匹配素材。need 全部命中、avoid 一个都不许命中，才算匹配。"""
    names = [entry["key"]] + entry.get("alias", [])
    need = [w.lower() for w in entry.get("need", []) or []]
    avoid = [w.lower() for w in entry.get("avoid", []) or []]
    cands = []
    for f in sorted(os.listdir(folder)):
        if not f.lower().endswith(".png"):
            continue
        low = f.lower()
        if not any(n.lower() in low for n in names):
            continue
        if any(w not in low for w in need):
            continue
        if any(w in low for w in avoid):
            continue
        cands.append(f)
    if len(cands) > 1:
        print("   ?? %s 匹配到多张: %s（取第一张）" % (entry["key"], ", ".join(cands)))
    return os.path.join(folder, cands[0]) if cands else None


def head_anchor(fg):
    """在裁好的立绘上找「头」：从最上面往下扫，第一行宽度达到整体宽 35% 的地方算头顶，
    再往下取 15% 高度这一带的像素 x 中位数当作头部中心。抬起来的手/鞭子很窄，会被跳过。"""
    import numpy as np
    a = np.array(fg.getchannel("A"))
    m = a > 40
    if not m.any():
        return fg.size[0] / 2.0, 0
    W = fg.size[0]
    cols = np.where(m.any(0))[0]
    fig_w = cols[-1] - cols[0] + 1
    rows = m.sum(1)
    top = int(np.where(m.any(1))[0][0])
    head_top = top
    for y in range(top, m.shape[0]):
        if rows[y] >= 0.35 * fig_w:
            head_top = y
            break
    y2 = min(m.shape[0], head_top + max(8, int(0.15 * m.shape[0])))
    band = m[head_top:y2, :]
    ys, xs = np.where(band)
    cx = float(np.median(xs)) if len(xs) else W / 2.0
    return cx, head_top


def build_07(src, dst, slot, hscale=1.0, dx=0, head_frac=0.15, center_head=True, max_frac=0.94):
    """0:07：裁掉全透明边 → 缩放到「原版剪影高 × hscale」→ **鼻底对准画布中线 y=512**、
    头部水平居中 x=512 → 贴到纯红 1024 画布，DXT1 + 11 mip

    纵向锚点用「鼻底」而不是「脸心/头顶留白」：游戏里这些卡片是碎片四边形，靠上的
    那几张卡片顶边本身在屏幕外，头顶留白再多也照样被切；Joker 卡实测鼻底压在卡片
    中线时观感最好，因此九张统一用这条基准（用户 2026-11-30 定的）。"""
    fg = Image.open(src).convert("RGBA")
    # 阈值用 128：祐介那张原图上有大片 alpha 8~60 的残留，按 >8 裁会把整块画布都算进来
    bb = fg.getchannel("A").point(lambda v: 255 if v >= 128 else 0).getbbox()
    if bb:
        fg = fg.crop(bb)
    fw, fh = fg.size
    hcx, htop = head_anchor(fg)
    x1, y1, x2, y2 = orig_silhouette(slot)
    h0, cx0 = y2 - y1, (x1 + x2) / 2.0
    th = max(1, int(round(h0 * hscale)))
    # 卡片是 1024 方的，横构图（双手张开那种）按高度缩放会从左右切出去，
    # 所以宽度也设上限：先按高度算，超了就反过来按最大宽度定高。
    maxw = int(1024 * max_frac)
    if fw * th / fh > maxw:
        th = max(1, int(round(maxw * fh / fw)))
    th = min(th, 1024)
    tw = max(1, int(round(fw * th / fh)))
    xadj = X07.get(slot, 0)
    fx = FACE_CX.get(slot, (hcx / fw) if fw else 0.5)
    # 脸居中之后两侧都不能出画：脸偏在一侧时，可用宽度被「离中线更远的那一半」限制
    if center_head and 0.02 < fx < 0.98:
        twmax = 500.0 / max(fx, 1.0 - fx)
        if tw > twmax:
            th = max(1, int(round(twmax * fh / fw)))
            tw = max(1, int(round(fw * th / fh)))
    fg = fg.resize((tw, th), Image.LANCZOS)
    canvas = Image.new("RGB", (1024, 1024), aoa_build.RED)
    if center_head:
        x = int(round(1024 / 2.0 - fx * tw + dx)) + xadj
    else:
        x = int(round(cx0 - tw / 2.0 + dx)) + xadj
    x = max(0, min(1024 - tw, x)) if slot not in FACE_CX else x
    # 鼻底比例来自 NOSE_CY；查不到就退回「头顶 + 7.5% 图高」
    if slot in NOSE_CY:
        hcy = NOSE_CY[slot] * fh
    else:
        hcy = htop + head_frac * fh / 2.0
    y = int(round(512 - hcy * th / fh))
    y = max(0, y)
    canvas.paste(fg, (x, y), fg)
    size, mips = aoa_build.write_dds(dst, canvas, max_mips=11)
    over_l = max(0, -x)
    over_r = max(0, x + tw - 1024)
    print("  参考框 宽%d 高%d 中心x=%d → 贴图 %dx%d @(%d,%d) 头心=(%.0f,%.0f) 左切%d 右切%d 下切%d"
          % (x2 - x1, h0, cx0, tw, th, x, y, hcx * tw / fw, y + hcy * th / fh, over_l, over_r,
             max(0, y + th - 1024)))
    return size, mips


def run(cmd):
    # .NET 在管道里的输出用的是系统 ANSI 代码页（中文系统 = GBK/936），不是 UTF-8
    r = subprocess.run(cmd, capture_output=True)
    def dec(b):
        for enc in ("gbk", "utf-8"):
            try:
                return b.decode(enc)
            except UnicodeDecodeError:
                continue
        return b.decode("gbk", "replace")
    if r.returncode != 0:
        print("   !! 命令失败:", " ".join(cmd))
    return dec(r.stdout) + dec(r.stderr)


def do_char(entry, src, stage_only):
    key, epl = entry["key"], entry["epl"]
    dec = os.path.join(CTE, "BKSK_%s_CTE.EPL.dec" % epl)
    if not os.path.exists(dec):
        print("[%s] 跳过：找不到 %s" % (key, dec))
        return False
    print("\n===== %s（%s）=====" % (key, os.path.basename(src)))
    d = os.path.join(OUT, epl)
    os.makedirs(d, exist_ok=True)
    # 清掉上一轮的产物：否则取消掉的 strip 文件（比如椅子）会继续被复制进 mod
    for f in os.listdir(d):
        if f.upper().endswith((".EPL", ".DDS", ".BIN")):
            os.remove(os.path.join(d, f))

    # ---- 0:07
    if entry.get("bc"):
        dst07 = os.path.join(d, "BKSK_P_%s.DDS" % entry["bc"])
        size, mips = build_07(src, dst07, entry["bc"], entry.get("h07", H07_SCALE),
                              entry.get("x07", 0))
        flag = "OK" if size == 699192 else "!! 字节数不是 699,192"
        print("  0:07 %s  %d 字节  %d 级 mip  %s" % (os.path.basename(dst07), size, mips, flag))

    # ---- 0:13
    # 贴图名必须每个角色都不一样：所有 EPL 都叫 _art.dds 时，引擎按名字全局取贴图，
    # 结果每个角色都显示同一张（上一轮 7 个角色全是 Joker 立绘就是这个原因）。
    cut = os.path.join(d, "_art_%s.dds" % epl)
    mask = os.path.join(d, "_mask.bin")
    # 0:13 的贴图长边。素材换成 2048² 后默认也出 2048（DXT1 2MB/张）；
    # 顶点数不成问题（1024→2048 时杏 1325→2751 个四边形，上限是 16383）。
    make_cut(src, cut, mask, entry.get("tex", 2048), crop=entry.get("crop", False), verbose=False)
    out13 = os.path.join(d, "BKSK_%s_CTE.EPL" % epl)
    sc = "%.3f" % entry["fit_scale"] if entry.get("fit_scale") else "1"
    offx = "%.3f" % entry.get("fit_offx", 0)
    offy = "%.3f" % entry.get("fit_offy", 0)
    if entry.get("fill"):
        # 把图片里的剪影铺满包围盒：包围盒高 / 剪影在画布里的占比
        bb = Image.open(src).convert("RGBA").getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox()
        sc = "%.3f" % (1024.0 / max(1, bb[3] - bb[1]))
    log = run([GFDTOOL, "fit8", dec, cut, mask, out13, sc, offx, offy,
               str(entry["k"]), entry.get("keep", ""), entry.get("drop", ""),
               "1" if entry.get("cluster") else "0"])
    for line in log.splitlines():
        if re.search(r"选中段 k=|center=|比例|摘掉|写出|掩码", line):
            print("  " + line.strip())
    if not os.path.exists(out13):
        print("  !! 0:13 没生成")
        return False

    # ---- 清空指定段（同文件的桌子/椅子底座、独立道具文件）
    for fname, ks in entry.get("strip", []):
        cur = os.path.join(d, "%s.EPL" % fname)
        if not os.path.exists(cur):
            src_s = os.path.join(CTE, "%s.EPL.dec" % fname)
            if not os.path.exists(src_s):
                print("  !! 缺少 %s" % src_s)
                continue
            shutil.copyfile(src_s, cur)
        tmp = cur + ".tmp"
        log = run([GFDTOOL, "stripseg", cur, tmp, ",".join(str(x) for x in ks)])
        if os.path.exists(tmp):
            os.replace(tmp, cur)
            for line in log.splitlines():
                if "段 k=" in line or "写出" in line:
                    print("  " + line.strip())

    if stage_only:
        print("  已出到 %s（未复制）" % d)
        return True

    # ---- 复制进 mod（0:07 与 0:13 已经拆成两个 mod）
    gui = os.path.join(CPK07, "BATTLE", "GUI")
    cte_dir = os.path.join(CPK, "BATTLE", "EVENT", "BCD", "GOODBYE")
    os.makedirs(gui, exist_ok=True)
    os.makedirs(cte_dir, exist_ok=True)
    os.makedirs(PNG07, exist_ok=True)
    for f in os.listdir(d):
        if f.startswith("BKSK_P_") and f.endswith(".DDS"):
            shutil.copyfile(os.path.join(d, f), os.path.join(gui, f))
            # 顺手导一份 PNG，方便直接看图 / 做预览
            im = Image.open(os.path.join(d, f))
            im.load()
            im.convert("RGB").save(os.path.join(PNG07, f.replace(".DDS", ".png")))
        elif f.startswith("BKSK_") and f.endswith(".EPL"):
            shutil.copyfile(os.path.join(d, f), os.path.join(cte_dir, f))
    print("  已复制进 %s / %s" % (cte_dir, gui))
    return True


def only_07(folder, only, stage_only=False):
    """只重出 0:07 的卡片（不动 0:13 的 EPL），方便调卡片构图。"""
    gui = os.path.join(CPK07, "BATTLE", "GUI")
    os.makedirs(gui, exist_ok=True)
    os.makedirs(PNG07, exist_ok=True)
    done = []
    for entry in CHARS:
        if not entry.get("bc"):
            continue
        if only and only not in entry["key"] and only not in entry.get("alias", []):
            continue
        src = find_image(folder, entry)
        if not src:
            print("[%s] 没找到图片" % entry["key"])
            continue
        print("\n===== %s（%s）=====" % (entry["key"], os.path.basename(src)))
        dst = os.path.join(OUT, entry["epl"], "BKSK_P_%s.DDS" % entry["bc"])
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        size, mips = build_07(src, dst, entry["bc"], entry.get("h07", H07_SCALE), entry.get("x07", 0))
        flag = "OK" if size == 699192 else "!! 字节数不是 699,192"
        print("  0:07 %s  %d 字节  %d 级 mip  %s" % (os.path.basename(dst), size, mips, flag))
        if not stage_only:
            shutil.copyfile(dst, os.path.join(gui, os.path.basename(dst)))
            im = Image.open(dst); im.load()
            im.convert("RGB").save(os.path.join(PNG07, os.path.basename(dst).replace(".DDS", ".png")))
        done.append(entry["key"])
    print("\n0:07 完成 %d 个: %s" % (len(done), "、".join(done)))


def main():
    args = sys.argv[1:]
    folder = r"D:\ModMaker\P5RMod\素材\正式版比目鱼素材"
    only = None
    stage_only = False
    list_only = False
    only07 = False
    i = 0
    while i < len(args):
        if args[i] == "--dir":
            folder = args[i + 1]; i += 2
        elif args[i] == "--only":
            only = args[i + 1]; i += 2
        elif args[i] == "--list":
            list_only = True; i += 1
        elif args[i] == "--only07":
            only07 = True; i += 1
        elif args[i] == "--stage":
            stage_only = True; i += 1
        else:
            i += 1

    print("素材目录:", folder)
    if list_only:
        used = set()
        print("\n%-8s %-8s %-28s %s" % ("角色", "槽/段", "匹配到的文件", "备注"))
        print("-" * 78)
        for entry in CHARS:
            src = find_image(folder, entry)
            if src:
                used.add(os.path.basename(src))
            slot = ("%s / k%d" % (entry.get("bc") or "无0:07", entry["k"]))
            note = "集群过滤定框" if entry.get("cluster") else ""
            print("%-8s %-8s %-28s %s" % (entry["key"], slot,
                                          os.path.basename(src) if src else "—— 没找到 ——", note))
        allpng = [f for f in sorted(os.listdir(folder)) if f.lower().endswith(".png")]
        left = [f for f in allpng if f not in used]
        print("-" * 78)
        print("未匹配的图:", "、".join(left) if left else "无")
        return

    done, skipped = [], []
    if only07:
        only_07(folder, only, stage_only)
        return
    for entry in CHARS:
        if only and only not in entry["key"] and only not in entry.get("alias", []):
            continue
        if entry.get("skip"):
            skipped.append((entry["key"], entry["skip"]))
            continue
        src = find_image(folder, entry)
        if not src:
            skipped.append((entry["key"], "没找到图片"))
            continue
        if do_char(entry, src, stage_only):
            done.append(entry["key"])
        else:
            skipped.append((entry["key"], "生成失败"))

    print("\n================ 汇总 ================")
    print("完成 %d 个: %s" % (len(done), "、".join(done) if done else "无"))
    for k, why in skipped:
        print("  跳过 %-6s %s" % (k, why))


if __name__ == "__main__":
    main()
