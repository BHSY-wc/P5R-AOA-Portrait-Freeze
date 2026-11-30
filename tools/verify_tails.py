"""校验 EPL 的段结构：段数、每段「到下一段距离 - 声明长度」（段尾差）与原版明文比对。
段尾差是常量偏移（材质块等），只要新旧一致就说明没有错位。

用法: python verify_tails.py [目录]   # 不传 = 直接查 mod 安装目录，可递归
"""
import os
import struct
import sys

CTE = r"D:\downlode\P5RMod\ReLoad2\Mods\p5r.aoa.portrait\P5REssentials\CPK\AOA_PORTRAIT.CPK\BATTLE\EVENT\BCD\GOODBYE"
DEC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cte_dec")


def scan(path):
    data = open(path, "rb").read()
    pos = []
    i = 0
    while True:
        j = data.find(b"GFS0", i)
        if j < 0:
            break
        pos.append(j)
        i = j + 4
    out = []
    for k, s in enumerate(pos):
        end = pos[k + 1] if k + 1 < len(pos) else len(data)
        decl = struct.unpack(">I", data[s - 4:s])[0] if s >= 4 else 0
        out.append(end - s - decl)
    return out


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else CTE
    if os.path.isdir(root) and not any(f.endswith(".EPL") for f in os.listdir(root)):
        files = []
        for dp, _, fns in os.walk(root):
            for fn in fns:
                if fn.upper().endswith(".EPL"):
                    files.append(os.path.join(dp, fn))
        files.sort()
    else:
        files = [os.path.join(root, f) for f in sorted(os.listdir(root)) if f.endswith(".EPL")]

    print("%-34s %-6s %s" % ("文件", "段数", "段尾差 vs 原版"))
    bad = 0
    for p in files:
        f = os.path.basename(p)
        orig = os.path.join(DEC, "BKSK_%s.EPL.dec" % f[5:-4])
        if not os.path.exists(orig):
            print("%-34s %-6s 原版缺失" % (f, "-"))
            continue
        a, b = scan(p), scan(orig)
        if len(a) != len(b):
            print("%-34s %-6s !! 段数不同 新%d 原%d" % (f, "-", len(a), len(b)))
            bad += 1
            continue
        diff = [(i, x, y) for i, (x, y) in enumerate(zip(a, b)) if x != y]
        print("%-34s %-6d %s" % (f, max(0, len(a) - 1), "全部一致" if not diff else "!! %s" % diff[:3]))
        if diff:
            bad += 1
    print("\n问题文件数:", bad)
    return 0 if bad == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
