// AOA 总攻击立绘（0:13 TAKING OVER HERE）替换工具
// 用 GFD Studio 的 GFDLibrary 0.10.3 读写 BKSK_<角色>_CTE.EPL
//
// 用法：
//   dotnet run -- build  <贴图.DDS> [输出.EPL]     把 blk1（人物立绘）换成一个贴图 quad
//   dotnet run -- verify <EPL>                     打印五个 GFS0 块的偏移
//   dotnet run -- dump   <EPL 或 GFS 块>           打印模型树、材质、网格
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using GFDLibrary;
using GFDLibrary.Models;
using GFDLibrary.Materials;
using GFDLibrary.Textures;
using GFDLibrary.Common;

class Aoa
{
    const string SRC = @"D:\ModMaker\_tut\_orig_goodbye\BATTLE\EVENT\BCD\GOODBYE\BKSK_HERO_CTE.EPL";
    const string SPLIT = @"D:\ModMaker\_tut\_eplsplit";
    static readonly int[] Offs = { 0, 134347, 286442, 287869, 289424 };

    static void Main(string[] a)
    {
        var mode = a.Length > 0 ? a[0] : "build";
        if (mode == "verify") { Verify(a[1]); return; }
        if (mode == "dump") { Dump(Resource.Load<ModelPack>(a[1])); return; }
        if (mode == "cam") { CamDump(a[1]); return; }
        if (mode == "info") { Info(a[1]); return; }
        if (mode == "meta") { Meta(); return; }
        if (mode == "alltypes")
        {
            var asm = typeof(Resource).Assembly;
            foreach (var t in asm.GetTypes().OrderBy(x => x.FullName))
                Console.WriteLine(t.FullName);
            return;
        }
        if (mode == "arch")
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
            foreach (var name in new[] { "GFDLibrary.Common.Archive", "GFDLibrary.Common.ArchiveEntry", "GFDLibrary.Common.ArchiveBuilder", "GFDLibrary.Common.ArchiveReader", "GFDLibrary.Common.ArchiveWriter" })
            {
                var t = typeof(Resource).Assembly.GetType(name);
                Console.WriteLine("=== " + name + (t == null ? "  (null)" : ""));
                if (t == null) continue;
                foreach (var c in t.GetConstructors(F))
                    Console.WriteLine("  ctor(" + string.Join(", ", Array.ConvertAll(c.GetParameters(), x => x.ParameterType.Name + " " + x.Name)) + ")");
                foreach (var f in t.GetFields(F)) Console.WriteLine("  field " + f.FieldType.Name + " " + f.Name);
                foreach (var pr in t.GetProperties(F)) Console.WriteLine("  prop  " + pr.PropertyType.Name + " " + pr.Name);
                foreach (var m in t.GetMethods(F))
                    if (!m.IsSpecialName)
                        Console.WriteLine("  " + m.ReturnType.Name + " " + m.Name + "(" + string.Join(", ", Array.ConvertAll(m.GetParameters(), x => x.ParameterType.Name + " " + x.Name)) + ")");
            }
            return;
        }
        if (mode == "rt")
        {
            var src = a[1]; var dst = a[2];
            Resource res;
            try { res = Resource.Load<ModelPack>(src); Console.WriteLine("loaded as ModelPack"); }
            catch (Exception e) { Console.WriteLine("ModelPack fail: " + e.GetType().Name + " " + e.Message); res = null; }
            if (res != null)
            {
                res.Save(dst);
                var b = File.ReadAllBytes(dst);
                int n = 0; for (int i = 0; i + 3 < b.Length; i++) if (b[i]=='G'&&b[i+1]=='F'&&b[i+2]=='S'&&b[i+3]=='0') n++;
                Console.WriteLine("saved " + dst + " " + b.Length + " bytes, GFS0 x" + n);
            }
            return;
        }
        if (mode == "epl")
        {
            var src = a[1];
            Console.WriteLine("== Resource.Load（自动判类型）");
            var any = Resource.Load(src);
            Console.WriteLine("   类型 = " + (any == null ? "null" : any.GetType().FullName) + "  version=0x" + any?.Version.ToString("X"));
            Console.WriteLine("== Resource.Load<Epl>");
            try
            {
                var epl = Resource.Load<GFDLibrary.Effects.Epl>(src);
                Console.WriteLine("   ok  type=" + epl.GetType().FullName + " version=0x" + epl.Version.ToString("X"));
                foreach (var pr in epl.GetType().GetProperties())
                {
                    object v = null; try { v = pr.GetValue(epl); } catch { }
                    string d = "";
                    if (v is System.Collections.ICollection c) d = " count=" + c.Count;
                    else if (v != null) d = " = " + v;
                    Console.WriteLine("   prop " + pr.PropertyType.Name + " " + pr.Name + d);
                }
                if (a.Length > 2)
                {
                    epl.Save(a[2]);
                    var b = File.ReadAllBytes(a[2]);
                    int n = 0; for (int i = 0; i + 3 < b.Length; i++) if (b[i]=='G'&&b[i+1]=='F'&&b[i+2]=='S'&&b[i+3]=='0') n++;
                    Console.WriteLine("   saved " + b.Length + " bytes, GFS0 x" + n);
                }
            }
            catch (Exception e) { Console.WriteLine("   Epl 失败: " + e.GetType().Name + " " + e.Message); }
            return;
        }
        if (mode == "rt1")
        {
            var mp = Resource.Load<ModelPack>(a[1]);
            mp.Save(a[2]);
            var saved = File.ReadAllBytes(a[2]);
            var orig = File.ReadAllBytes(Path.Combine(SPLIT, "blk1.GFS"));
            Console.WriteLine($"saved {saved.Length}  orig {orig.Length}");
            int cmp = Math.Min(saved.Length, orig.Length);
            int diff = 0, first = -1;
            for (int i = 0; i < cmp; i++) if (saved[i] != orig[i]) { diff++; if (first < 0) first = i; }
            Console.WriteLine($"前 {cmp} 字节差异 {diff} 处，首个 @{first}");
            if (first >= 0)
            {
                int s0 = Math.Max(0, first - 8);
                Console.WriteLine("  orig: " + BitConverter.ToString(orig, s0, 24));
                Console.WriteLine("  save: " + BitConverter.ToString(saved, s0, 24));
            }
            return;
        }
        if (mode == "mats")
        {
            var mp = Resource.Load<ModelPack>(a.Length > 1 ? a[1] : Path.Combine(SPLIT, "blk1.GFS"));
            foreach (var kv in mp.Materials)
            {
                var m = kv.Value;
                var lp = m.LegacyParameters;
                Console.WriteLine($"{m.Name,-14} shader=0x{(uint)m.ShaderId:X8} flags=0x{(uint)m.Flags:X8} draw={m.DrawMethod} cull={(m.DisableBackfaceCulling==0?"on":"off")} diff={(m.DiffuseMap?.Name ?? "-")} tex={(m.DiffuseMap!=null?"y":"n")}");
                Console.WriteLine($"    diffuse=({lp.DiffuseColor.X:F2},{lp.DiffuseColor.Y:F2},{lp.DiffuseColor.Z:F2},{lp.DiffuseColor.W:F2}) ambient=({lp.AmbientColor.X:F2},{lp.AmbientColor.Y:F2},{lp.AmbientColor.Z:F2}) specular={lp.SpecularColor.X:F2}");
            }
            foreach (var kv in mp.Textures)
                Console.WriteLine($"TEX {kv.Key} len={kv.Value.Data?.Length}");
            return;
        }
        if (mode == "matfull")
        {
            var mp = Resource.Load<ModelPack>(a.Length > 1 ? a[1] : Path.Combine(SPLIT, "blk1.GFS"));
            foreach (var kv in mp.Materials)
            {
                var m = kv.Value;
                Console.WriteLine($"{m.Name,-14} flags=0x{(uint)m.Flags:X8} flags2=0x{(uint)m.Flags2:X8} draw={m.DrawMethod} " +
                                  $"blend(src={m.BlendSourceColor},dst={m.BlendDestinationColor},sa={m.SourceAlpha},da={m.DestinationAlpha}) " +
                                  $"clip={m.AlphaClip}/{(int)m.AlphaClipMode} sort={m.SortPriority} cull={m.DisableBackfaceCulling} " +
                                  $"shader={m.ShaderId} map={(m.DiffuseMap?.Name ?? "-")} uvflag={m.TexCoordFlags0:X8}");
            }
            foreach (var kv in mp.Textures)
            {
                var d = kv.Value.Data;
                string fmt = "?";
                if (d != null && d.Length > 128)
                {
                    uint fourcc = BitConverter.ToUInt32(d, 84);
                    int h = BitConverter.ToInt32(d, 12), w = BitConverter.ToInt32(d, 16);
                    uint pf = BitConverter.ToUInt32(d, 80);
                    fmt = $"DDS {w}x{h} pf=0x{pf:X} fourcc={(fourcc == 0 ? "-" : System.Text.Encoding.ASCII.GetString(d, 84, 4))} len={d.Length}";
                }
                Console.WriteLine($"TEX {kv.Key} {fmt}");
            }
            return;
        }
        if (mode == "anim")
        {
            var mp = Resource.Load<ModelPack>(Path.Combine(SPLIT, "blk1.GFS"));
            var ap = mp.AnimationPack;
            Console.WriteLine("nodes=" + mp.Model.Nodes.Count() + " anims=" + ap?.Animations?.Count);
            foreach (var an in ap.Animations)
            {
                Console.WriteLine("  anim dur=" + an.Duration + " ctrl=" + an.Controllers?.Count);
                int i = 0;
                foreach (var c in an.Controllers)
                {
                    var t = c.GetType();
                    var tgt = t.GetProperty("Target")?.GetValue(c);
                    string extra = "";
                    if (tgt != null)
                    {
                        var tt = tgt.GetType();
                        var kind = tt.GetProperty("TargetKind")?.GetValue(tgt) ?? tt.GetProperty("Kind")?.GetValue(tgt);
                        var idx = tt.GetProperty("TargetIndex")?.GetValue(tgt) ?? tt.GetProperty("Index")?.GetValue(tgt);
                        var nm = tt.GetProperty("TargetName")?.GetValue(tgt) ?? tt.GetProperty("Name")?.GetValue(tgt);
                        extra = " kind=" + kind + " idx=" + idx + " name=" + nm;
                    }
                    Console.WriteLine("    [" + i + "] " + t.Name + extra);
                    if (++i >= 12) { Console.WriteLine("    ... 共 " + an.Controllers.Count); break; }
                }
            }
            return;
        }
        if (mode == "ls")
        {
            using (var ar = new GFDLibrary.Common.Archive(a[1]))
            {
                Console.WriteLine("archive: " + a[1]);
                foreach (var f in ar.EnumerateFiles())
                    Console.WriteLine("  " + f);
                var dict = typeof(GFDLibrary.Common.Archive)
                    .GetField("mEntryMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .GetValue(ar) as System.Collections.IDictionary;
                var en2 = dict.GetEnumerator();
                while (en2.MoveNext())
                {
                    var v = en2.Value;
                    var t = v.GetType();
                    Console.WriteLine(string.Format("   key={0} name={1} len={2} pos=0x{3:X}",
                        en2.Key,
                        t.GetField("FileName").GetValue(v),
                        t.GetField("Length").GetValue(v),
                        t.GetField("DataPosition").GetValue(v)));
                }
            }
            return;
        }
        if (mode == "uvstat")
        {
            var mp = Resource.Load<ModelPack>(a[1]);
            foreach (var m in mp.Model.Meshes)
            {
                var uv = m.TexCoordsChannel0;
                if (uv == null) { Console.WriteLine("  " + m.MaterialName + "  (no uv) v=" + m.Vertices.Length); continue; }
                int bad = 0;
                float mn = 1e9f, mx = -1e9f;
                foreach (var v in uv)
                {
                    if (float.IsNaN(v.X) || float.IsNaN(v.Y) || float.IsInfinity(v.X) || float.IsInfinity(v.Y)) bad++;
                    mn = Math.Min(mn, Math.Min(v.X, v.Y));
                    mx = Math.Max(mx, Math.Max(v.X, v.Y));
                }
                Console.WriteLine(string.Format("  {0,-8} n={1,-5} bad={2,-4} range=[{3:F3},{4:F3}]", m.MaterialName, uv.Length, bad, mn, mx));
            }
            return;
        }
        if (mode == "uvbox") { UvBox(); return; }
        if (mode == "tint")
        {
            BuildTint(a.Length > 1 ? a[1] : @"D://ModMaker//_tut//_matcolors.csv",
                      a.Length > 2 ? a[2] : @"D://ModMaker//_tut//_BKSK_HERO_CTE_tint.EPL");
            return;
        }
        if (mode == "tintall")
        {
            BuildTintAll(a.Length > 1 ? a[1] : @"D:\ModMaker\_tut\_BKSK_HERO_CTE_greenall.EPL");
            return;
        }
        if (mode == "fit6")
        {
            BuildFit6(a.Length > 1 ? a[1] : @"D:\ModMaker\_tut\_Joker1_512.DDS",
                      a.Length > 2 ? a[2] : @"D:\ModMaker\_tut\_BKSK_HERO_CTE_fit6.EPL");
            return;
        }
        if (mode == "fit7")
        {
            BuildFit7(a.Length > 1 ? a[1] : @"D:\ModMaker\_tut\_Joker1_512_cut.DDS",
                      a.Length > 2 ? a[2] : @"D:\ModMaker\_tut\_mask512.bin",
                      a.Length > 3 ? a[3] : @"D:\ModMaker\_tut\_BKSK_HERO_CTE_fit7.EPL");
            return;
        }
        if (mode == "stripseg")
        {
            StripSegments(a.Length > 1 ? a[1] : null,
                          a.Length > 2 ? a[2] : null,
                          a.Length > 3 ? a[3].Split(',').Select(int.Parse).ToArray() : null);
            return;
        }
        if (mode == "fit8")
        {
            BuildFit8(a.Length > 1 ? a[1] : null,
                      a.Length > 2 ? a[2] : null,
                      a.Length > 3 ? a[3] : null,
                      a.Length > 4 ? a[4] : null,
                      a.Length > 5 ? float.Parse(a[5]) : 1f,
                      a.Length > 6 ? float.Parse(a[6]) : 0f,
                      a.Length > 7 ? float.Parse(a[7]) : 0f,
                      a.Length > 8 ? int.Parse(a[8]) : -1,
                      a.Length > 9 ? a[9] : null,
                      a.Length > 10 ? a[10] : null,
                      a.Length > 11 && a[11] != null && a[11] != "0" && a[11].Length > 0);
            return;
        }
        if (mode == "segs")
        {
            DumpSegs(a.Length > 1 ? a[1] : null);
            return;
        }
        if (mode == "mesprops")
        {
            var mp0 = Resource.Load<ModelPack>(a[1]);
            var m0 = mp0.Model.Meshes.First();
            foreach (var pr in m0.GetType().GetProperties())
            {
                object v = null; try { v = pr.GetValue(m0); } catch { }
                string s0 = v == null ? "null" : v.GetType().IsArray ? $"array[{((Array)v).Length}]" : v.ToString();
                Console.WriteLine($"  prop {pr.PropertyType.Name,-24} {pr.Name,-22} = {s0}");
            }
            foreach (var fl in m0.GetType().GetFields())
            {
                object v = null; try { v = fl.GetValue(m0); } catch { }
                Console.WriteLine($"  fld  {fl.FieldType.Name,-24} {fl.Name,-22} = {v}");
            }
            return;
        }
        if (mode == "nb")
        {
            NodeBoxes(a.Length > 1 ? a[1] : null);
            return;
        }
        if (mode == "preview")
        {
            BuildPreview(a.Length > 1 ? a[1] : null, a.Length > 2 ? a[2] : @"D:\ModMaker\_tut\_preview.ppm",
                         a.Length > 3 ? int.Parse(a[3]) : -1);
            return;
        }
        if (mode == "matprops")
        {
            var mp = Resource.Load<ModelPack>(Path.Combine(SPLIT, "blk1.GFS"));
            var m = mp.Materials.Values.First();
            foreach (var pr in m.GetType().GetProperties())
                Console.WriteLine($"  prop {pr.PropertyType.Name} {pr.Name}");
            foreach (var f in m.GetType().GetFields())
                Console.WriteLine($"  field {f.FieldType.Name} {f.Name}");
            Console.WriteLine("-- LegacyParameters --");
            var lp = m.LegacyParameters;
            foreach (var pr in lp.GetType().GetProperties())
                Console.WriteLine($"  lp {pr.PropertyType.Name} {pr.Name} = {pr.GetValue(lp)}");
            return;
        }
        if (mode == "matdump")
        {
            var mp = Resource.Load<ModelPack>(a[1]);
            string want = a.Length > 2 ? a[2] : null;
            var m = want == null ? mp.Materials.Values.First()
                                 : (mp.Materials.ContainsKey(want) ? mp.Materials[want] : mp.Materials.Values.First());
            Console.WriteLine($"== Material '{m.Name}' 方法 ==");
            foreach (var mi in m.GetType().GetMethods().Where(x => !x.IsSpecialName))
                Console.WriteLine($"   {mi.ReturnType.Name} {mi.Name}({string.Join(", ", mi.GetParameters().Select(x => x.ParameterType.Name + " " + x.Name))})");
            Console.WriteLine("== 属性值 ==");
            foreach (var pr in m.GetType().GetProperties())
            {
                object v = null; try { v = pr.GetValue(m); } catch (Exception ex) { v = "ERR:" + ex.GetType().Name; }
                if (v is TextureMap tm)
                {
                    Console.WriteLine($"  {pr.Name} = TextureMap{{Name='{tm.Name}'}}");
                    foreach (var tp in tm.GetType().GetProperties())
                    {
                        object tv = null; try { tv = tp.GetValue(tm); } catch { }
                        string s2 = tv == null ? "null" : tv.GetType().IsArray ? $"array[{((Array)tv).Length}]" : tv.ToString();
                        Console.WriteLine($"      .{tp.Name} ({tp.PropertyType.Name}) = {s2}");
                    }
                }
                else if (v is System.Collections.IEnumerable en && !(v is string))
                {
                    var list = en.Cast<object>().ToList();
                    Console.WriteLine($"  {pr.Name} = [{list.Count}]");
                    foreach (var it in list.Take(40))
                    {
                        Console.WriteLine($"      - {(it == null ? "null" : it.GetType().Name + ": " + it)}");
                        if (it != null) foreach (var ap in it.GetType().GetProperties())
                        {
                            object av = null; try { av = ap.GetValue(it); } catch { }
                            if (av != null && !(av is System.Collections.IEnumerable && !(av is string)))
                                Console.WriteLine($"           .{ap.Name} = {av}");
                        }
                    }
                }
                else Console.WriteLine($"  {pr.Name} ({pr.PropertyType.Name}) = {v}");
            }
            return;
        }
        if (mode == "refl")
        {
            var t = typeof(Resource);
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
            Console.WriteLine("== fields ==");
            foreach (var f in t.GetFields(F)) Console.WriteLine($"  {f.FieldType.Name} {f.Name}");
            Console.WriteLine("== props ==");
            foreach (var p in t.GetProperties(F)) Console.WriteLine($"  {p.PropertyType.Name} {p.Name}");
            Console.WriteLine("== methods ==");
            foreach (var m in t.GetMethods(F))
                Console.WriteLine($"  {m.ReturnType.Name} {m.Name}({string.Join(", ", Array.ConvertAll(m.GetParameters(), x => x.ParameterType.Name + " " + x.Name))})");
            return;
        }
        if (mode == "flat")
        {
            BuildFlat(a.Length > 1 ? a[1] : @"D:\ModMaker\_tut\_Joker1.DDS",
                      a.Length > 2 ? a[2] : @"D:\ModMaker\_tut\_BKSK_HERO_CTE_flat.EPL");
            return;
        }
        if (mode == "uvonly")
        {
            BuildH(a.Length > 1 ? a[1] : @"D:\ModMaker\_tut\_Joker1.DDS",
                   a.Length > 2 ? a[2] : @"D:\ModMaker\_tut\_BKSK_HERO_CTE_uv.EPL", true);
            return;
        }
        if (mode == "fit5")
        {
            BuildFit5(a.Length > 1 ? a[1] : @"D://ModMaker//_tut//_Joker1_512.DDS",
                      a.Length > 2 ? a[2] : @"D://ModMaker//_tut//_BKSK_HERO_CTE_fit5.EPL");
            return;
        }
        if (mode == "fit4")
        {
            BuildFit4(a.Length > 1 ? a[1] : @"D://ModMaker//_tut//_Joker1_512.DDS",
                      a.Length > 2 ? a[2] : @"D://ModMaker//_tut//_BKSK_HERO_CTE_fit4.EPL");
            return;
        }
        if (mode == "fit3")
        {
            BuildFit3(a.Length > 1 ? a[1] : @"D://ModMaker//_tut//_Joker1_512.DDS",
                      a.Length > 2 ? a[2] : @"D://ModMaker//_tut//_BKSK_HERO_CTE_fit3.EPL");
            return;
        }
        if (mode == "fit")
        {
            BuildFit(a.Length > 1 ? a[1] : @"D://ModMaker//_tut//_Joker1_512.DDS",
                     a.Length > 2 ? a[2] : @"D://ModMaker//_tut//_BKSK_HERO_CTE_fit.EPL", false);
            return;
        }
        if (mode == "fit2")
        {
            BuildFit(a.Length > 1 ? a[1] : @"D://ModMaker//_tut//_Joker1_512.DDS",
                     a.Length > 2 ? a[2] : @"D://ModMaker//_tut//_BKSK_HERO_CTE_fit2.EPL", true);
            return;
        }
        if (mode == "h")
        {
            BuildH(a.Length > 1 ? a[1] : @"D:\ModMaker\_tut\_Joker1.DDS",
                   a.Length > 2 ? a[2] : @"D:\ModMaker\_tut\_BKSK_HERO_CTE_h.EPL");
            return;
        }
        Build(a.Length > 1 ? a[1] : @"D:\ModMaker\_tut\_Joker1.DDS",
              a.Length > 2 ? a[2] : @"D:\ModMaker\_tut\_BKSK_HERO_CTE.EPL");
    }

    // ---------------------------------------------------------------- build
    static void Build(string texPath, string outPath)
    {
        var mp = Resource.Load<ModelPack>(Path.Combine(SPLIT, "blk1.GFS"));
        var root = mp.Model.RootNode;

        // 1) 取原立绘全部顶点，拟合平面
        var pts = new List<Vector3>();
        void Col(Node n)
        {
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null);
        var right = PI(C, new[] { up });
        var nrm = PI(C, new[] { up, right });

        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x);
            a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }
        var center = mean + V(up) * (float)((a1 + b1) / 2) + V(right) * (float)((a2 + b2) / 2);
        double hUp = b1 - a1, wRt = b2 - a2;
        Console.WriteLine($"平面 center={center} 高={hUp:F2} 宽={wRt:F2} 法向={V(nrm)}");

        var U = V(up); var R = V(right); var N = V(nrm);
        var tl = center + U * (float)(hUp / 2) - R * (float)(wRt / 2);
        var tr = center + U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var br = center - U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var bl = center - U * (float)(hUp / 2) - R * (float)(wRt / 2);

        // 2) quad 网格
        var srcMesh = mp.Model.Meshes.First();
        // 【坑】原模型是**蒙皮网格**（Flags 带 HasVertexWeights）。照抄 Flags 却给不出权重数组，
        // 存盘时 Mesh.WriteCore 会对 null 的 VertexWeights 抛 NRE（双叶就是这样崩的）。
        // 我们的四边形是挂在根节点下的静态面片，不需要权重，所以把这一位去掉。
        var newFlags = srcMesh.Flags & ~GeometryFlags.HasVertexWeights;
        Console.WriteLine($"网格 flags 原=0x{(uint)srcMesh.Flags:X} → 新=0x{(uint)newFlags:X}（去掉蒙皮位）");
        var mesh = new Mesh
        {
            Field14 = srcMesh.Field14,
            Unk_StrideType = srcMesh.Unk_StrideType,
            Unk_VertexWeight = 0,
            Flags = newFlags,
            VertexAttributeFlags = VertexAttributeFlags.Position | VertexAttributeFlags.Normal | VertexAttributeFlags.TexCoord0,
            Vertices = new[] { tl, tr, br, bl },
            Normals = new[] { N, N, N, N },
            TexCoordsChannel0 = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
            Triangles = new[] { new Triangle(0, 1, 2), new Triangle(0, 2, 3) },
            TriangleIndexFormat = TriangleIndexFormat.UInt16,
            MaterialName = "art",
        };
        var vmin = Vector3.Min(Vector3.Min(tl, tr), Vector3.Min(br, bl));
        var vmax = Vector3.Max(Vector3.Max(tl, tr), Vector3.Max(br, bl));
        var ctr = (vmin + vmax) / 2;
        mesh.BoundingBox = new BoundingBox(vmin, vmax);
        mesh.BoundingSphere = new BoundingSphere(ctr, Math.Max((float)hUp, (float)wRt) / 2);

        // 3) 材质：克隆 white（白描边，diffuse 0.933 白、无贴图），加 HasDiffuseMap
        var src = mp.Materials["white"];
        var mat = new Material("art");
        foreach (var p in typeof(Material).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite) continue;
            if (p.Name == "Name" || p.Name == "ResourceType" || p.Name == "Version") continue;
            if (p.PropertyType.Name.StartsWith("TextureMap")) continue;
            try { p.SetValue(mat, p.GetValue(src)); } catch { }
        }
        mat.Name = "art";
        mat.Flags = src.Flags | MaterialFlags.HasDiffuseMap;
        mat.DiffuseMap = new TextureMap("portrait.dds");
        mat.DisableBackfaceCulling = 1;
        mat.DrawMethod = MaterialDrawMethod.Opaque;

        // 4) 贴图
        var tex = new Texture("portrait.dds", TextureFormat.DDS, File.ReadAllBytes(texPath));

        // 5) 组装
        var model = new Model();
        var nRoot = new Node("RootNode");
        var nArt = new Node("art");
        nArt.Attachments.Add(new NodeMeshAttachment(mesh));
        nRoot.AddChildNode(nArt);
        model.RootNode = nRoot;
        model.BoundingBox = new BoundingBox(vmin, vmax);
        model.BoundingSphere = new BoundingSphere(ctr, Math.Max((float)hUp, (float)wRt) / 2);

        var pack = new ModelPack { Model = model, Materials = new MaterialDictionary(), Textures = new TextureDictionary() };
        pack.Materials.Add(mat);
        pack.Textures.Add(tex);
        var tmp = Path.Combine(SPLIT, "blk1_new.GFS");
        pack.Save(tmp);
        Console.WriteLine($"blk1_new {new FileInfo(tmp).Length} 字节, 贴图 {tex.Data.Length} 字节");

        var re = Resource.Load<ModelPack>(tmp);
        Console.WriteLine($"回读 nodes={re.Model.Nodes.Count()} meshes={re.Model.Meshes.Count()} mats={re.Materials.Count} tex={re.Textures.Count}");

        // 6) 拆块 → 换 blk1 → 拼回
        var orig = File.ReadAllBytes(SRC);
        var parts = new List<byte[]>();
        for (int i = 0; i < Offs.Length; i++)
        {
            int end = i + 1 < Offs.Length ? Offs[i + 1] : orig.Length;
            var seg = new byte[end - Offs[i]];
            Array.Copy(orig, Offs[i], seg, 0, seg.Length);
            parts.Add(seg);
        }
        parts[1] = File.ReadAllBytes(tmp);
        using (var fs = File.Create(outPath)) foreach (var p in parts) fs.Write(p, 0, p.Length);
        Console.WriteLine($"拼回 {outPath} {new FileInfo(outPath).Length} 字节 (原 {orig.Length})");
        Verify(outPath);
    }


    // -------------------------------------------------------------- buildfit
    // 目标：新的 blk1 区段长度与原版**完全一致**（151,853 数据 + 226 材料尾 + 16 记录 = 152,095），
    // 这样 EPL 容器里的段记录（大端长度）与后续所有段的偏移都不需要改动。
    static void BuildFit(string texPath, string outPath, bool keepAnim = false)
    {
        const int BLK1_DECL = 151853;   // 原版段记录里写死的长度
        const int TAIL = 226;           // 段尾材料数据（EMPTY / M-3D0）
        const int REC = 16;             // 下一段的 16 字节记录
        int segLen = BLK1_DECL + TAIL + REC;   // 152,095

        var mp = Resource.Load<ModelPack>(Path.Combine(SPLIT, "blk1.GFS"));
        var root = mp.Model.RootNode;
        var pts = new List<Vector3>();
        void Col(Node n)
        {
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null); var right = PI(C, new[] { up }); var nrm = PI(C, new[] { up, right });
        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x); a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }
        var center = mean + V(up) * (float)((a1 + b1) / 2) + V(right) * (float)((a2 + b2) / 2);
        double hUp = b1 - a1, wRt = b2 - a2;
        var U = V(up); var R = V(right); var N = V(nrm);
        var tl = center + U * (float)(hUp / 2) - R * (float)(wRt / 2);
        var tr = center + U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var br = center - U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var bl = center - U * (float)(hUp / 2) - R * (float)(wRt / 2);
        Console.WriteLine($"平面 center={center} 高={hUp:F2} 宽={wRt:F2}");

        var srcMesh = mp.Model.Meshes.First();
        var mesh = new Mesh
        {
            Field14 = srcMesh.Field14,
            Unk_StrideType = srcMesh.Unk_StrideType,
            Unk_VertexWeight = 0,
            Flags = srcMesh.Flags,
            VertexAttributeFlags = VertexAttributeFlags.Position | VertexAttributeFlags.Normal | VertexAttributeFlags.TexCoord0,
            Vertices = new[] { tl, tr, br, bl },
            Normals = new[] { N, N, N, N },
            TexCoordsChannel0 = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
            Triangles = new[] { new Triangle(0, 1, 2), new Triangle(0, 2, 3) },
            TriangleIndexFormat = TriangleIndexFormat.UInt16,
            MaterialName = "art",
        };
        var vmin = Vector3.Min(Vector3.Min(tl, tr), Vector3.Min(br, bl));
        var vmax = Vector3.Max(Vector3.Max(tl, tr), Vector3.Max(br, bl));
        var ctr = (vmin + vmax) / 2;
        mesh.BoundingBox = new BoundingBox(vmin, vmax);
        mesh.BoundingSphere = new BoundingSphere(ctr, Math.Max((float)hUp, (float)wRt) / 2);

        var src = mp.Materials["white"];
        var mat = new Material("art");
        foreach (var p in typeof(Material).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite) continue;
            if (p.Name == "Name" || p.Name == "ResourceType" || p.Name == "Version") continue;
            if (p.PropertyType.Name.StartsWith("TextureMap")) continue;
            try { p.SetValue(mat, p.GetValue(src)); } catch { }
        }
        mat.Name = "art";
        mat.Flags = src.Flags | MaterialFlags.HasDiffuseMap;
        mat.DiffuseMap = new TextureMap("portrait.dds");
        mat.DisableBackfaceCulling = 1;
        mat.DrawMethod = MaterialDrawMethod.Opaque;

        var tex = new Texture("portrait.dds", TextureFormat.DDS, File.ReadAllBytes(texPath));

        var model = new Model();
        var nRoot = new Node("RootNode");
        var nArt = new Node("art");
        nArt.Attachments.Add(new NodeMeshAttachment(mesh));
        nRoot.AddChildNode(nArt);
        model.RootNode = nRoot;
        model.BoundingBox = new BoundingBox(vmin, vmax);
        model.BoundingSphere = new BoundingSphere(ctr, Math.Max((float)hUp, (float)wRt) / 2);

        var pack = new ModelPack { Model = model, Materials = new MaterialDictionary(), Textures = new TextureDictionary() };
        pack.Materials.Add(mat);
        pack.Textures.Add(tex);
        if (keepAnim)
        {
            pack.AnimationPack = mp.AnimationPack;
            pack.ChunkType000100F8 = mp.ChunkType000100F8;
            pack.ChunkType000100F9 = mp.ChunkType000100F9;
            Console.WriteLine($"保留动画包 anims={mp.AnimationPack?.Animations?.Count} chunkF8={mp.ChunkType000100F8 != null} chunkF9={mp.ChunkType000100F9 != null}");
        }
        var tmp = Path.Combine(SPLIT, keepAnim ? "blk1_fit2.GFS" : "blk1_fit.GFS");
        pack.Save(tmp);
        var gfs = File.ReadAllBytes(tmp);
        Console.WriteLine($"GFD 存出 blk1 = {gfs.Length} 字节，目标 {BLK1_DECL}，余量 {BLK1_DECL - gfs.Length}");
        if (gfs.Length > BLK1_DECL)
        {
            Console.WriteLine("!! 超长，必须换更小的贴图");
            return;
        }
        var padded = new byte[BLK1_DECL];
        Array.Copy(gfs, padded, gfs.Length);
        if (gfs.Length < BLK1_DECL) Console.WriteLine($"   尾部补零 {BLK1_DECL - gfs.Length} 字节");

        var orig = File.ReadAllBytes(SRC);
        var parts = new List<byte[]>();
        for (int i = 0; i < Offs.Length; i++)
        {
            int end = i + 1 < Offs.Length ? Offs[i + 1] : orig.Length;
            var seg = new byte[end - Offs[i]];
            Array.Copy(orig, Offs[i], seg, 0, seg.Length);
            parts.Add(seg);
        }
        // parts[1] 重建为：数据(151,853) + 原版材料尾(226) + 原版记录(16)
        var newSeg = new byte[segLen];
        Array.Copy(padded, 0, newSeg, 0, BLK1_DECL);
        Array.Copy(orig, 134347 + BLK1_DECL, newSeg, BLK1_DECL, TAIL + REC);
        parts[1] = newSeg;
        Console.WriteLine($"parts[1] = {newSeg.Length} (原 {286442 - 134347})");

        using (var fs = File.Create(outPath)) foreach (var p in parts) fs.Write(p, 0, p.Length);
        var total = new FileInfo(outPath).Length;
        Console.WriteLine($"拼回 {outPath} {total} 字节 (原 {orig.Length})  尺寸一致={total == orig.Length}");
    }


    // ------------------------------------------------------------- buildfit3
    // 与 fit2 相同的「等尺寸」外壳，但材质/贴图字典完全沿用原版：
    //   - 不新建材质，直接用原版 dot01（flags=0x001000C3，本来就带贴图指针）
    //   - 只把 dot01 引用的 syuzinkou_dot2.dds 的数据换成 512x512 图，名字不变
    //   - 材质数 12、贴图数 3 与原版一致，没有任何原版不存在的 flags 组合
    static void BuildFit3(string texPath, string outPath)
    {
        const int BLK1_DECL = 151853;
        const int TAIL = 226;
        const int REC = 16;
        int segLen = BLK1_DECL + TAIL + REC;

        var mp = Resource.Load<ModelPack>(Path.Combine(SPLIT, "blk1.GFS"));
        var root = mp.Model.RootNode;
        var pts = new List<Vector3>();
        void Col(Node n)
        {
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null); var right = PI(C, new[] { up }); var nrm = PI(C, new[] { up, right });
        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x); a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }
        var center = mean + V(up) * (float)((a1 + b1) / 2) + V(right) * (float)((a2 + b2) / 2);
        double hUp = b1 - a1, wRt = b2 - a2;
        var U = V(up); var R = V(right); var N = V(nrm);

        // 用原版网格的世界法线平均值决定朝向，避免背面剔除把立绘剔掉
        var avgN = Vector3.Zero; int nrmCnt = 0;
        void ColN(Node n)
        {
            var m4 = n.WorldTransform;
            foreach (var me in n.Meshes)
                if (me.Normals != null)
                    foreach (var v in me.Normals) { avgN += Vector3.Normalize(Vector3.TransformNormal(v, m4)); nrmCnt++; }
            foreach (var c in n.Children) ColN(c);
        }
        ColN(root);
        if (nrmCnt > 0) avgN /= nrmCnt;
        bool flip = Vector3.Dot(N, avgN) < 0;
        Console.WriteLine($"平面 center={center} 高={hUp:F2} 宽={wRt:F2}  平均法线={avgN} flip={flip}");

        var tl = center + U * (float)(hUp / 2) - R * (float)(wRt / 2);
        var tr = center + U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var br = center - U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var bl = center - U * (float)(hUp / 2) - R * (float)(wRt / 2);

        var srcMesh = mp.Model.Meshes.First();
        Vector3[] verts; Vector2[] uvs;
        if (!flip)
        {
            verts = new[] { tl, tr, br, bl };
            uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        }
        else
        {
            verts = new[] { tr, tl, bl, br };
            uvs = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) };
        }
        var mesh = new Mesh
        {
            Field14 = srcMesh.Field14,
            Unk_StrideType = srcMesh.Unk_StrideType,
            Unk_VertexWeight = 0,
            Flags = srcMesh.Flags,
            VertexAttributeFlags = VertexAttributeFlags.Position | VertexAttributeFlags.Normal | VertexAttributeFlags.TexCoord0,
            Vertices = verts,
            Normals = new[] { N, N, N, N },
            TexCoordsChannel0 = uvs,
            Triangles = new[] { new Triangle(0, 1, 2), new Triangle(0, 2, 3) },
            TriangleIndexFormat = TriangleIndexFormat.UInt16,
            MaterialName = "dot01",
        };
        var vmin = Vector3.Min(Vector3.Min(tl, tr), Vector3.Min(br, bl));
        var vmax = Vector3.Max(Vector3.Max(tl, tr), Vector3.Max(br, bl));
        var ctr = (vmin + vmax) / 2;
        mesh.BoundingBox = new BoundingBox(vmin, vmax);
        mesh.BoundingSphere = new BoundingSphere(ctr, Math.Max((float)hUp, (float)wRt) / 2);

        // 贴图：沿用原名，只换数据
        const string texKey = "syuzinkou_dot2.dds";
        mp.Textures[texKey] = new Texture(texKey, TextureFormat.DDS, File.ReadAllBytes(texPath));

        var model = new Model();
        var nRoot = new Node("RootNode");
        var nArt = new Node("art");
        nArt.Attachments.Add(new NodeMeshAttachment(mesh));
        nRoot.AddChildNode(nArt);
        model.RootNode = nRoot;
        model.BoundingBox = new BoundingBox(vmin, vmax);
        model.BoundingSphere = new BoundingSphere(ctr, Math.Max((float)hUp, (float)wRt) / 2);
        mp.Model = model;

        Console.WriteLine($"材质 {mp.Materials.Count} 个（沿用原版），贴图 {mp.Textures.Count} 张，动画 {mp.AnimationPack?.Animations?.Count}");
        foreach (var kv in mp.Materials)
            Console.WriteLine($"   {kv.Value.Name,-14} flags=0x{(uint)kv.Value.Flags:X8} diff={kv.Value.DiffuseMap?.Name ?? "-"}");

        var tmp = Path.Combine(SPLIT, "blk1_fit3.GFS");
        mp.Save(tmp);
        var gfs = File.ReadAllBytes(tmp);
        Console.WriteLine($"GFD 存出 blk1 = {gfs.Length}，目标 {BLK1_DECL}，余量 {BLK1_DECL - gfs.Length}");
        if (gfs.Length > BLK1_DECL) { Console.WriteLine("!! 超长"); return; }
        var padded = new byte[BLK1_DECL];
        Array.Copy(gfs, padded, gfs.Length);

        var orig = File.ReadAllBytes(SRC);
        var parts = new List<byte[]>();
        for (int i = 0; i < Offs.Length; i++)
        {
            int end = i + 1 < Offs.Length ? Offs[i + 1] : orig.Length;
            var seg = new byte[end - Offs[i]];
            Array.Copy(orig, Offs[i], seg, 0, seg.Length);
            parts.Add(seg);
        }
        var newSeg = new byte[segLen];
        Array.Copy(padded, 0, newSeg, 0, BLK1_DECL);
        Array.Copy(orig, 134347 + BLK1_DECL, newSeg, BLK1_DECL, TAIL + REC);
        parts[1] = newSeg;

        using (var fs = File.Create(outPath)) foreach (var p in parts) fs.Write(p, 0, p.Length);
        var total = new FileInfo(outPath).Length;
        Console.WriteLine($"拼回 {outPath} {total} 字节 (原 {orig.Length})  尺寸一致={total == orig.Length}");
    }


    // ------------------------------------------------------------- buildfit4
    // 等尺寸外壳 + **保留原版全部 36 个节点**（动画控制器 1:1 对应节点，不能少），
    // 只把每个节点的网格摘掉（不渲染），再在根节点下挂一个带贴图的四边面。
    static void BuildFit4(string texPath, string outPath)
    {
        const int BLK1_DECL = 151853;
        const int TAIL = 226;
        const int REC = 16;
        int segLen = BLK1_DECL + TAIL + REC;

        var mp = Resource.Load<ModelPack>(Path.Combine(SPLIT, "blk1.GFS"));
        var root = mp.Model.RootNode;

        var pts = new List<Vector3>();
        void Col(Node n)
        {
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null); var right = PI(C, new[] { up }); var nrm = PI(C, new[] { up, right });
        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x); a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }
        var center = mean + V(up) * (float)((a1 + b1) / 2) + V(right) * (float)((a2 + b2) / 2);
        double hUp = b1 - a1, wRt = b2 - a2;
        var U = V(up); var R = V(right); var N = V(nrm);
        var avgN = Vector3.Zero; int nrmCnt = 0;
        void ColN(Node n)
        {
            var m4 = n.WorldTransform;
            foreach (var me in n.Meshes)
                if (me.Normals != null)
                    foreach (var v in me.Normals) { avgN += Vector3.Normalize(Vector3.TransformNormal(v, m4)); nrmCnt++; }
            foreach (var c in n.Children) ColN(c);
        }
        ColN(root);
        if (nrmCnt > 0) avgN /= nrmCnt;
        bool flip = Vector3.Dot(N, avgN) < 0;
        Console.WriteLine($"平面 center={center} 高={hUp:F2} 宽={wRt:F2} 平均法线={avgN} flip={flip}");
        var tl = center + U * (float)(hUp / 2) - R * (float)(wRt / 2);
        var tr = center + U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var br = center - U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var bl = center - U * (float)(hUp / 2) - R * (float)(wRt / 2);

        var srcMesh = mp.Model.Meshes.First();
        Vector3[] verts; Vector2[] uvs;
        if (!flip)
        {
            verts = new[] { tl, tr, br, bl };
            uvs = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        }
        else
        {
            verts = new[] { tr, tl, bl, br };
            uvs = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) };
        }
        var mesh = new Mesh
        {
            Field14 = srcMesh.Field14,
            Unk_StrideType = srcMesh.Unk_StrideType,
            Unk_VertexWeight = 0,
            Flags = srcMesh.Flags,
            VertexAttributeFlags = VertexAttributeFlags.Position | VertexAttributeFlags.Normal | VertexAttributeFlags.TexCoord0,
            Vertices = verts,
            Normals = new[] { N, N, N, N },
            TexCoordsChannel0 = uvs,
            Triangles = new[] { new Triangle(0, 1, 2), new Triangle(0, 2, 3) },
            TriangleIndexFormat = TriangleIndexFormat.UInt16,
            MaterialName = "dot01",
        };
        var vmin = Vector3.Min(Vector3.Min(tl, tr), Vector3.Min(br, bl));
        var vmax = Vector3.Max(Vector3.Max(tl, tr), Vector3.Max(br, bl));
        var ctr = (vmin + vmax) / 2;
        mesh.BoundingBox = new BoundingBox(vmin, vmax);
        mesh.BoundingSphere = new BoundingSphere(ctr, Math.Max((float)hUp, (float)wRt) / 2);

        // 摘掉所有网格，保留节点树与变换
        int removed = 0;
        void Strip(Node n)
        {
            removed += n.Attachments.Count;
            n.Attachments.Clear();
            foreach (var c in n.Children) Strip(c);
        }
        Strip(root);
        Console.WriteLine($"摘掉 {removed} 个网格附件，保留节点 {mp.Model.Nodes.Count()} 个");

        var nArt = new Node("art_quad");
        nArt.Attachments.Add(new NodeMeshAttachment(mesh));
        root.AddChildNode(nArt);
        Console.WriteLine($"加入四边面节点后 节点 {mp.Model.Nodes.Count()} / 网格 {mp.Model.Meshes.Count()}");

        const string texKey = "syuzinkou_dot2.dds";
        mp.Textures[texKey] = new Texture(texKey, TextureFormat.DDS, File.ReadAllBytes(texPath));
        Console.WriteLine($"贴图 {texKey} = {mp.Textures[texKey].Data.Length} 字节；贴图数 {mp.Textures.Count}，材质数 {mp.Materials.Count}，动画 {mp.AnimationPack?.Animations?.Count}");

        var tmp = Path.Combine(SPLIT, "blk1_fit4.GFS");
        mp.Save(tmp);
        var gfs = File.ReadAllBytes(tmp);
        Console.WriteLine($"GFD 存出 blk1 = {gfs.Length}，目标 {BLK1_DECL}，余量 {BLK1_DECL - gfs.Length}");
        if (gfs.Length > BLK1_DECL) { Console.WriteLine("!! 超长，需要更小的贴图"); return; }
        var padded = new byte[BLK1_DECL];
        Array.Copy(gfs, padded, gfs.Length);

        var orig = File.ReadAllBytes(SRC);
        var parts = new List<byte[]>();
        for (int i = 0; i < Offs.Length; i++)
        {
            int end = i + 1 < Offs.Length ? Offs[i + 1] : orig.Length;
            var seg = new byte[end - Offs[i]];
            Array.Copy(orig, Offs[i], seg, 0, seg.Length);
            parts.Add(seg);
        }
        var newSeg = new byte[segLen];
        Array.Copy(padded, 0, newSeg, 0, BLK1_DECL);
        Array.Copy(orig, 134347 + BLK1_DECL, newSeg, BLK1_DECL, TAIL + REC);
        parts[1] = newSeg;

        using (var fs = File.Create(outPath)) foreach (var p in parts) fs.Write(p, 0, p.Length);
        var total = new FileInfo(outPath).Length;
        Console.WriteLine($"拼回 {outPath} {total} 字节 (原 {orig.Length})  尺寸一致={total == orig.Length}");
    }

    // ------------------------------------------------------------- buildfit6
    // 【v15】明文基线版：blk1 保留 36 节点 / 36 动画控制器，摘掉全部 32 个网格，
    // 在根节点挂一张贴 Joker 图的四边形（材质复用 dot01，开双面）。
    // 其余 4 段逐字节原版；段尾 242 字节（材料块 EMPTY / M-3D0 + 引用记录）原样保留。
    static void BuildFit6(string texPath, string outPath)
    {
        const int TAIL = 242;
        const string DECPATH = @"D:\ModMaker\_tut\cpkout\BKSK_HERO_CTE.EPL.dec";
        const int S1 = 134347, S2 = 286442;

        var dec = File.ReadAllBytes(DECPATH);
        var blk1Raw = new byte[S2 - S1];
        Array.Copy(dec, S1, blk1Raw, 0, blk1Raw.Length);

        var tmpIn = Path.Combine(SPLIT, "blk1_dec_in.gfs");
        File.WriteAllBytes(tmpIn, blk1Raw);
        var mp = Resource.Load<ModelPack>(tmpIn);
        var root = mp.Model.RootNode;
        Console.WriteLine($"原 blk1: 节点 {mp.Model.Nodes.Count()} 网格 {mp.Model.Meshes.Count()} 材质 {mp.Materials.Count} 贴图 {mp.Textures.Count} 动画 {mp.AnimationPack?.Animations?.Count}");
        Console.WriteLine($"root.WorldTransform = {root.WorldTransform}");

        // ---- 点云（世界坐标）PCA 求正对相机的平面
        var pts = new List<Vector3>();
        void Col(Node n)
        {
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null); var right = PI(C, new[] { up }); var nrm = PI(C, new[] { up, right });
        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x);
            a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }
        var center = mean + V(up) * (float)((a1 + b1) / 2) + V(right) * (float)((a2 + b2) / 2);
        double hUp = b1 - a1, wRt = b2 - a2;
        var U = V(up); var R = V(right); var N = V(nrm);
        Console.WriteLine($"平面 center={center} 高={hUp:F2} 宽={wRt:F2} 法线={N}");

        var tl = center + U * (float)(hUp / 2) - R * (float)(wRt / 2);
        var tr = center + U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var br = center - U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var bl = center - U * (float)(hUp / 2) - R * (float)(wRt / 2);

        // ---- 挂 root 下需要局部坐标：用 root 世界变换的逆
        Matrix4x4 inv;
        if (!Matrix4x4.Invert(root.WorldTransform, out inv)) { Console.WriteLine("!! root 变换不可逆"); return; }
        var ltl = Vector3.Transform(tl, inv); var ltr = Vector3.Transform(tr, inv);
        var lbr = Vector3.Transform(br, inv); var lbl = Vector3.Transform(bl, inv);
        var lN = Vector3.Normalize(Vector3.TransformNormal(N, inv));
        Console.WriteLine($"局部四角: {ltl} {ltr} {lbr} {lbl}");

        var srcMesh = mp.Model.Meshes.First();
        var mesh = new Mesh
        {
            Field14 = srcMesh.Field14,
            Unk_StrideType = srcMesh.Unk_StrideType,
            Unk_VertexWeight = 0,
            Flags = srcMesh.Flags,
            VertexAttributeFlags = VertexAttributeFlags.Position | VertexAttributeFlags.Normal | VertexAttributeFlags.TexCoord0,
            Vertices = new[] { ltl, ltr, lbr, lbl },
            Normals = new[] { lN, lN, lN, lN },
            TexCoordsChannel0 = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
            Triangles = new[] { new Triangle(0, 1, 2), new Triangle(0, 2, 3) },
            TriangleIndexFormat = TriangleIndexFormat.UInt16,
            MaterialName = "dot01",
        };
        var vmin = Vector3.Min(Vector3.Min(ltl, ltr), Vector3.Min(lbr, lbl));
        var vmax = Vector3.Max(Vector3.Max(ltl, ltr), Vector3.Max(lbr, lbl));
        mesh.BoundingBox = new BoundingBox(vmin, vmax);
        mesh.BoundingSphere = new BoundingSphere((vmin + vmax) / 2, Math.Max((float)hUp, (float)wRt) / 2);

        // ---- 材质：dot01 开双面，diffuse 纯白（让贴图原样呈现）
        var mat = mp.Materials.Values.First(m => m.Name == "dot01");
        mat.DisableBackfaceCulling = 1;
        mat.LegacyParameters.DiffuseColor = new Vector4(1f, 1f, 1f, 1f);
        mat.LegacyParameters.AmbientColor = new Vector4(1f, 1f, 1f, 1f);
        Console.WriteLine($"材质 dot01 flags=0x{(uint)mat.Flags:X8} 双面={mat.DisableBackfaceCulling} 原贴图={mat.DiffuseMap?.Name}");
        Console.WriteLine($"  TexCoordFlags0=0x{mat.TexCoordFlags0:X8} TexCoordFlags1=0x{mat.TexCoordFlags1:X8} AlphaClip={mat.AlphaClip} DrawMethod={mat.DrawMethod} ShaderId={mat.ShaderId}");
        Console.WriteLine($"  DiffuseMap={mat.DiffuseMap?.Name}");
        // 网点材质原本可能带 UV 滚动，贴静态图时必须关掉
        mat.Flags &= ~MaterialFlags.HasUVAnimation;
        Console.WriteLine($"  去 UV 动画后 flags=0x{(uint)mat.Flags:X8}");

        // ---- 摘掉所有网格附件，保留节点树与变换
        int removed = 0;
        void Strip(Node n)
        {
            removed += n.Attachments.Count;
            n.Attachments.Clear();
            foreach (var c in n.Children) Strip(c);
        }
        Strip(root);

        var nArt = new Node("art_quad");
        nArt.Attachments.Add(new NodeMeshAttachment(mesh));
        root.AddChildNode(nArt);
        Console.WriteLine($"摘掉 {removed} 个网格附件；现节点 {mp.Model.Nodes.Count()} 网格 {mp.Model.Meshes.Count()}");

        const string texKey = "syuzinkou_dot2.dds";
        mp.Textures[texKey] = new Texture(texKey, TextureFormat.DDS, File.ReadAllBytes(texPath));
        Console.WriteLine($"贴图 {texKey} = {mp.Textures[texKey].Data.Length} 字节；贴图数 {mp.Textures.Count}，动画 {mp.AnimationPack?.Animations?.Count}");

        var tmp = Path.Combine(SPLIT, "blk1_fit6.gfs");
        mp.Save(tmp);
        var gfs = File.ReadAllBytes(tmp);
        Console.WriteLine($"GFD 存出 blk1 = {gfs.Length}（原段 {blk1Raw.Length}，尾部另拼 {TAIL}）");

        // ---- 拼回明文基线：前 4 段原样 + 新 blk1 + 原段尾 242 + 后续段
        var outp = new List<byte>();
        outp.AddRange(dec.AsSpan(0, S1).ToArray());
        outp.AddRange(gfs);
        outp.AddRange(dec.AsSpan(S2 - TAIL, TAIL).ToArray());
        outp.AddRange(dec.AsSpan(S2).ToArray());
        var od = outp.ToArray();

        // ★ 关键：段记录头里的 GFD 长度字段（大端 u32，位于 GFS0 起点前 4 字节）必须同步更新，
        // 否则引擎仍按原长度读取，会把后面的段吞进来，整份效果错位 → 演出不推进。
        int lenOff = S1 - 4;
        int oldLen = (od[lenOff] << 24) | (od[lenOff + 1] << 16) | (od[lenOff + 2] << 8) | od[lenOff + 3];
        od[lenOff] = (byte)(gfs.Length >> 24);
        od[lenOff + 1] = (byte)(gfs.Length >> 16);
        od[lenOff + 2] = (byte)(gfs.Length >> 8);
        od[lenOff + 3] = (byte)gfs.Length;
        Console.WriteLine($"段长度字段 @{lenOff}: {oldLen} -> {gfs.Length}");

        File.WriteAllBytes(outPath, od);
        Console.WriteLine($"写出 {outPath} {od.Length} 字节（原 {dec.Length}，差 {od.Length - dec.Length}）");

        // 回读校验：所有段的记录头长度是否与实际 GFD 起点吻合
        var pos = new List<int>();
        for (int i = 0; i + 4 <= od.Length; i++) if (od[i] == 0x47 && od[i + 1] == 0x46 && od[i + 2] == 0x53 && od[i + 3] == 0x30) pos.Add(i);
        Console.WriteLine($"GFS0 at {string.Join(",", pos)}");
        foreach (var p in pos)
        {
            if (p < 4) continue;
            int L = (od[p - 4] << 24) | (od[p - 3] << 16) | (od[p - 2] << 8) | od[p - 1];
            var nxt = pos.Where(x => x > p).DefaultIfEmpty(od.Length).First();
            Console.WriteLine($"  段@{p} 声明长度={L} 到下一段={nxt - p} 差={nxt - p - L}");
        }
    }

    // -------------------------------------------------------------- preview
    // 离线预览：把模型段的三角面沿平面法线正交投影渲染成 PPM（黑底），
    // 并用绿框画出 fit8 将要使用的四边形范围。用于在进游戏前确认构图。
    /// <summary>逐节点打印网格数 / 顶点数 / 世界包围盒（用来从场景里挑出角色那棵子树）</summary>
    static void NodeBoxes(string gfsPath)
    {
        if (gfsPath == null) { Console.WriteLine("用法: nb <seg.gfs>"); return; }
        var mp = Resource.Load<ModelPack>(gfsPath);
        void Walk(Node n, int depth)
        {
            var pts = new List<Vector3>();
            foreach (var m in n.Meshes)
            {
                var wt = n.WorldTransform;
                foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            }
            if (n.Meshes.Count() > 0 || n.Children.Count > 0)
            {
                string info = "";
                if (pts.Count > 0)
                {
                    var mn = new Vector3(1e9f); var mx = new Vector3(-1e9f);
                    foreach (var q in pts) { mn = Vector3.Min(mn, q); mx = Vector3.Max(mx, q); }
                    var sz = mx - mn; var ct = (mn + mx) * 0.5f;
                    info = $"mesh={n.Meshes.Count()} v={pts.Count} box={sz.X:F0}x{sz.Y:F0}x{sz.Z:F0} c=({ct.X:F0},{ct.Y:F0},{ct.Z:F0})";
                }
                else info = $"mesh=0 v=0 kids={n.Children.Count}";
                Console.WriteLine($"{new string(' ', depth * 2)}[{n.Name}] {info}");
            }
            foreach (var c in n.Children) Walk(c, depth + 1);
        }
        Walk(mp.Model.RootNode, 0);
    }

    static void DumpSegs(string eplPath)
    {
        if (eplPath == null) { Console.WriteLine("用法: segs <epl_dec>"); return; }
        var dec = File.ReadAllBytes(eplPath);
        var pos = new List<int>();
        for (int i = 0; i + 4 <= dec.Length; i++)
            if (dec[i] == 0x47 && dec[i + 1] == 0x46 && dec[i + 2] == 0x53 && dec[i + 3] == 0x30) pos.Add(i);
        Console.WriteLine($"{Path.GetFileName(eplPath)} {dec.Length} GFS0={string.Join(",", pos)}");
        for (int k = 1; k < pos.Count; k++)
        {
            int st = pos[k];
            int end = k + 1 < pos.Count ? pos[k + 1] : dec.Length;
            int span = end - st;
            if (span < 4096) continue;
            try
            {
                var tmpP = Path.Combine(SPLIT, "_probe.gfs");
                var buf = new byte[span];
                Array.Copy(dec, st, buf, 0, span);
                File.WriteAllBytes(tmpP, buf);
                var t = Resource.Load<ModelPack>(tmpP);
                var pts = new List<Vector3>();
                void C2(Node n) { var wt = n.WorldTransform; foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt)); foreach (var c in n.Children) C2(c); }
                C2(t.Model.RootNode);
                var mn = new Vector3(1e9f); var mx = new Vector3(-1e9f);
                foreach (var q in pts) { mn = Vector3.Min(mn, q); mx = Vector3.Max(mx, q); }
                var sz = mx - mn;
                var mats = string.Join("/", t.Materials.Keys.Take(8));
                var texs = string.Join("/", t.Textures.Keys.Take(8));
                Console.WriteLine($"  [k={k}] @{st} span={span} nodes={t.Model.Nodes.Count()} meshes={t.Model.Meshes.Count()} anim={t.AnimationPack?.Animations?.Count ?? 0} verts={pts.Count} box={sz.X:F0}x{sz.Y:F0}x{sz.Z:F0}");
                Console.WriteLine($"        mats: {mats}");
                Console.WriteLine($"        tex : {texs}");
            }
            catch { Console.WriteLine($"  [k={k}] @{st} span={span} 解析失败"); }
        }
    }

    static void BuildPreview(string eplPath, string outPath, int forceK = -1)
    {
        const int W = 640, H = 640;
        var dec = File.ReadAllBytes(eplPath);
        var pos = new List<int>();
        for (int i = 0; i + 4 <= dec.Length; i++)
            if (dec[i] == 0x47 && dec[i + 1] == 0x46 && dec[i + 2] == 0x53 && dec[i + 3] == 0x30) pos.Add(i);

        int bestStart = -1, bestSpan = 0, bestScore = -1;
        ModelPack mp = null;
        for (int k = 1; k < pos.Count; k++)
        {
            if (forceK >= 0 && k != forceK) continue;
            int s = pos[k];
            int end = k + 1 < pos.Count ? pos[k + 1] : dec.Length;
            int span = end - s;
            if (span < 4096) continue;
            try
            {
                var tmpP = Path.Combine(SPLIT, "_probe.gfs");
                var buf = new byte[span];
                Array.Copy(dec, s, buf, 0, span);
                File.WriteAllBytes(tmpP, buf);
                var t = Resource.Load<ModelPack>(tmpP);
                int score = t.Model.Nodes.Count() + 3 * t.Model.Meshes.Count() + (t.AnimationPack?.Animations?.Count > 0 ? 20 : 0);
                if (forceK >= 0) { bestScore = score; bestStart = s; bestSpan = span; mp = t; break; }
                if (score > bestScore) { bestScore = score; bestStart = s; bestSpan = span; mp = t; }
            }
            catch { }
        }
        if (mp == null) { Console.WriteLine("!! 无模型段"); return; }
        var root = mp.Model.RootNode;

        var pts = new List<Vector3>();
        void Col(Node n)
        {
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var a1 = PI(C, null); var a2 = PI(C, new[] { a1 }); var a3 = PI(C, new[] { a1, a2 });
        var Nrm = V(a3); if (Nrm.Z < 0) Nrm = -Nrm;
        var Yw = new Vector3(0, 1, 0);
        var up0 = Yw - Nrm * Vector3.Dot(Nrm, Yw);
        if (up0.Length() < 0.1f) up0 = V(a1);
        var U = Vector3.Normalize(up0);
        var R = Vector3.Normalize(Vector3.Cross(U, Nrm));

        float u1 = 1e9f, u2 = -1e9f, r1 = 1e9f, r2 = -1e9f;
        foreach (var p in pts)
        {
            var d = p - mean;
            float a = Vector3.Dot(d, U), b = Vector3.Dot(d, R);
            u1 = Math.Min(u1, a); u2 = Math.Max(u2, a);
            r1 = Math.Min(r1, b); r2 = Math.Max(r2, b);
        }
        float hUp = u2 - u1, wRt = r2 - r1;
        var ctr = mean + U * ((u1 + u2) / 2) + R * ((r1 + r2) / 2);
        float half = Math.Max(hUp, wRt) / 2 * 1.06f;

        // 屏幕坐标：x 向右 = +R，y 向下 = -U
        Func<Vector3, (float, float)> scr = p =>
        {
            var d = p - ctr;
            float x = (Vector3.Dot(d, R) / half) * (W / 2) + W / 2;
            float y = (-Vector3.Dot(d, U) / half) * (H / 2) + H / 2;
            return (x, y);
        };

        var buf3 = new byte[W * H * 3];
        for (int i = 0; i < W * H; i++) { buf3[i * 3] = 12; buf3[i * 3 + 1] = 12; buf3[i * 3 + 2] = 16; }

        void FillTri(float x0, float y0, float x1, float y1, float x2, float y2, byte r, byte g, byte b)
        {
            int minx = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2))));
            int maxx = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2))));
            int miny = Math.Max(0, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2))));
            int maxy = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2))));
            float d = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2);
            if (Math.Abs(d) < 1e-6f) return;
            for (int y = miny; y <= maxy; y++)
                for (int x = minx; x <= maxx; x++)
                {
                    float a = ((y1 - y2) * (x - x2) + (x2 - x1) * (y - y2)) / d;
                    float bb = ((y2 - y0) * (x - x2) + (x0 - x2) * (y - y2)) / d;
                    float c = 1 - a - bb;
                    if (a < 0 || bb < 0 || c < 0) continue;
                    int o = (y * W + x) * 3;
                    buf3[o] = r; buf3[o + 1] = g; buf3[o + 2] = b;
                }
        }

        int triCount = 0;
        void Draw(Node n)
        {
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes)
            {
                byte cr = 170, cg = 170, cb = 180;
                if (m.MaterialName != null && mp.Materials.ContainsKey(m.MaterialName))
                {
                    var dc = mp.Materials[m.MaterialName].LegacyParameters.DiffuseColor;
                    cr = (byte)Math.Clamp(dc.X * 255, 0, 255);
                    cg = (byte)Math.Clamp(dc.Y * 255, 0, 255);
                    cb = (byte)Math.Clamp(dc.Z * 255, 0, 255);
                }
                foreach (var tri in m.Triangles)
                {
                    var p0 = scr(Vector3.Transform(m.Vertices[(int)tri.A], wt));
                    var p1 = scr(Vector3.Transform(m.Vertices[(int)tri.B], wt));
                    var p2 = scr(Vector3.Transform(m.Vertices[(int)tri.C], wt));
                    FillTri(p0.Item1, p0.Item2, p1.Item1, p1.Item2, p2.Item1, p2.Item2, cr, cg, cb);
                    triCount++;
                }
            }
            foreach (var c in n.Children) Draw(c);
        }
        Draw(root);

        // 绿框：fit8 的四边形
        var q = new[]
        {
            Vector3.Transform(ctr + U * (hUp / 2) - R * (wRt / 2), Matrix4x4.Identity),
            Vector3.Transform(ctr + U * (hUp / 2) + R * (wRt / 2), Matrix4x4.Identity),
            Vector3.Transform(ctr - U * (hUp / 2) + R * (wRt / 2), Matrix4x4.Identity),
            Vector3.Transform(ctr - U * (hUp / 2) - R * (wRt / 2), Matrix4x4.Identity),
        };
        for (int i = 0; i < 4; i++)
        {
            var p0 = scr(q[i]); var p1 = scr(q[(i + 1) % 4]);
            int steps = 2000;
            for (int t = 0; t <= steps; t++)
            {
                float x = p0.Item1 + (p1.Item1 - p0.Item1) * t / steps;
                float y = p0.Item2 + (p1.Item2 - p0.Item2) * t / steps;
                int xi = (int)Math.Round(x), yi = (int)Math.Round(y);
                if (xi < 0 || yi < 0 || xi >= W || yi >= H) continue;
                int o = (yi * W + xi) * 3;
                buf3[o] = 0; buf3[o + 1] = 255; buf3[o + 2] = 80;
            }
        }

        using (var fs = File.Create(outPath))
        {
            var hdr = System.Text.Encoding.ASCII.GetBytes($"P6\n{W} {H}\n255\n");
            fs.Write(hdr, 0, hdr.Length);
            fs.Write(buf3, 0, buf3.Length);
        }
        Console.WriteLine($"预览 {outPath} 三角形 {triCount}；高={hUp:F2} 宽={wRt:F2}");
    }

    // -------------------------------------------------------------- stripseg
    // 把指定段（GFS0 序号 k）里的网格全部清空、骨架/动画/材质原样留下。
    // 用途：去掉同文件里别的段承载的道具（春的桌子在 k=2、摩根纳的椅子底座在 k=2），
    // 或者单独清理一个独立道具文件（BKSK_MORGANA_HAMAKI_CTE.EPL 之类）。
    // 清空后该段没有任何几何，自然不可见；段记录头的长度字段会同步。
    static void StripSegments(string eplPath, string outPath, int[] ks)
    {
        if (eplPath == null || outPath == null || ks == null || ks.Length == 0)
        {
            Console.WriteLine("用法: stripseg <epl_dec> <out.epl> <k1,k2,...>");
            return;
        }
        var dec = File.ReadAllBytes(eplPath);
        var pos = new List<int>();
        for (int i = 0; i + 4 <= dec.Length; i++)
            if (dec[i] == 0x47 && dec[i + 1] == 0x46 && dec[i + 2] == 0x53 && dec[i + 3] == 0x30) pos.Add(i);
        Console.WriteLine($"{Path.GetFileName(eplPath)} {dec.Length} 字节；GFS0 位置 {string.Join(",", pos)}");

        var outp = new List<byte>();
        int cur = 0;
        foreach (var k in ks.Distinct().OrderBy(x => x))
        {
            if (k < 1 || k >= pos.Count) { Console.WriteLine($"!! 段号 {k} 越界（可用 1..{pos.Count - 1}）"); continue; }
            int S1 = pos[k];
            int S2 = k + 1 < pos.Count ? pos[k + 1] : dec.Length;
            if (S1 < cur) { Console.WriteLine($"!! 段 {k} 与上一段重叠，跳过"); continue; }
            int declLen = (dec[S1 - 4] << 24) | (dec[S1 - 3] << 16) | (dec[S1 - 2] << 8) | dec[S1 - 1];
            int TAIL = S2 - S1 - declLen;
            if (TAIL < 0) { Console.WriteLine($"!! 段 {k} 声明长度 {declLen} 超过到下一段距离，跳过"); continue; }

            var buf = new byte[declLen];
            Array.Copy(dec, S1, buf, 0, declLen);
            var tmpIn = Path.Combine(SPLIT, "_strip_in.gfs");
            var tmpOut = Path.Combine(SPLIT, "_strip_out.gfs");
            File.WriteAllBytes(tmpIn, buf);
            var mp = Resource.Load<ModelPack>(tmpIn);
            int removed = 0;
            void Strip(Node n)
            {
                removed += n.Attachments.Count;
                n.Attachments.Clear();
                foreach (var c in n.Children) Strip(c);
            }
            Strip(mp.Model.RootNode);
            mp.Save(tmpOut);
            var gfs = File.ReadAllBytes(tmpOut);

            outp.AddRange(dec.AsSpan(cur, S1 - cur).ToArray());
            int lenAt = outp.Count - 4;
            outp.AddRange(gfs);
            outp.AddRange(dec.AsSpan(S1 + declLen, TAIL).ToArray());
            outp[lenAt] = (byte)(gfs.Length >> 24);
            outp[lenAt + 1] = (byte)(gfs.Length >> 16);
            outp[lenAt + 2] = (byte)(gfs.Length >> 8);
            outp[lenAt + 3] = (byte)gfs.Length;
            cur = S2;
            Console.WriteLine($"  段 k={k} 清掉 {removed} 个网格，GFD {declLen}→{gfs.Length}");
        }
        outp.AddRange(dec.AsSpan(cur).ToArray());
        var od = outp.ToArray();
        File.WriteAllBytes(outPath, od);
        Console.WriteLine($"写出 {outPath} {od.Length} 字节（原 {dec.Length}，差 {od.Length - dec.Length}）");

        // ---- 校验
        var pos2 = new List<int>();
        for (int i = 0; i + 4 <= od.Length; i++)
            if (od[i] == 0x47 && od[i + 1] == 0x46 && od[i + 2] == 0x53 && od[i + 3] == 0x30) pos2.Add(i);
        Console.WriteLine($"  校验：{pos2.Count} 段");
        foreach (var p in pos2)
        {
            if (p < 4) continue;
            int L = (od[p - 4] << 24) | (od[p - 3] << 16) | (od[p - 2] << 8) | od[p - 1];
            var nxt = pos2.Where(x => x > p).DefaultIfEmpty(od.Length).First();
            if (nxt - p - L != 242 && nxt - p - L != 478 && nxt - p - L != 156 && nxt - p - L != 157 && nxt - p - L != 158)
                Console.WriteLine($"  !! 段@{p} 声明={L} 到下一段={nxt - p} 差={nxt - p - L}");
        }
    }

    // -------------------------------------------------------------- dot01 模板
    // 取 HERO 段（第 4 个 GFS0）里带贴图的 dot 材质当模板。
    // 只读不写，进程内缓存；HERO 的 ModelPack 不会被保存，所以复用它的材质对象是安全的。
    static Material _dotTmpl;
    static bool _dotTried;
    static Material DotTemplate()
    {
        if (_dotTried) return _dotTmpl;
        _dotTried = true;
        try
        {
            var epl = @"D:\ModMaker\_tut\cte_dec\BKSK_HERO_CTE.EPL.dec";
            if (!File.Exists(epl)) return null;
            var dec = File.ReadAllBytes(epl);
            var pos = new List<int>();
            for (int i = 0; i + 4 <= dec.Length; i++)
                if (dec[i] == 0x47 && dec[i + 1] == 0x46 && dec[i + 2] == 0x53 && dec[i + 3] == 0x30) pos.Add(i);
            if (pos.Count < 4) return null;
            int s = pos[3], e2 = pos.Count > 4 ? pos[4] : dec.Length;
            var tmp = Path.Combine(SPLIT, "_hero_seg3.gfs");
            File.WriteAllBytes(tmp, dec.AsSpan(s, e2 - s).ToArray());
            var hp = Resource.Load<ModelPack>(tmp);
            _dotTmpl = hp.Materials.Values
                .FirstOrDefault(x => x.DiffuseMap != null && x.Name.ToLower().Contains("dot"))
                ?? hp.Materials.Values.FirstOrDefault(x => x.DiffuseMap != null);
            if (_dotTmpl == null) Console.WriteLine("!! HERO 段里没有带贴图的材质");
            return _dotTmpl;
        }
        catch (Exception ex)
        {
            Console.WriteLine("!! 读 dot01 模板失败: " + ex.Message);
            return null;
        }
    }

    // -------------------------------------------------------------- buildfit8
    // 【通用版】对任意角色的 *_CTE.EPL 做「立绘替换」：
    //   1) 自动按 GFS0 切段，试读每段，挑出节点/网格/动画最多的那个（= 角色模型段）
    //   2) 用「世界 +Y 投影到平面」求朝向（比 PCA 主轴次序稳定，不会上下颠倒/镜像）
    //   3) 按 alpha 掩码逐行切四边形，材质自动选一个带 DiffuseMap 的（优先名字含 dot）
    //   4) 只替换该材质引用的贴图条目，不新增条目
    //   5) 段记录头的长度字段自动同步
    static void BuildFit8(string eplPath, string texPath, string maskPath, string outPath,
                          float scale = 1f, float offx = 0f, float offy = 0f, int forceK = -1, string keepName = null, string dropName = null, bool clusterOnly = false)
    {
        if (eplPath == null || texPath == null || maskPath == null || outPath == null)
        {
            Console.WriteLine("用法: fit8 <epl_dec> <dds> <mask.bin> <out.epl> [scale] [offx] [offy] [segK] [保留名,逗号] [排除名,逗号] [cl=1]");
            return;
        }

        var dec = File.ReadAllBytes(eplPath);
        var pos = new List<int>();
        for (int i = 0; i + 4 <= dec.Length; i++)
            if (dec[i] == 0x47 && dec[i + 1] == 0x46 && dec[i + 2] == 0x53 && dec[i + 3] == 0x30) pos.Add(i);
        Console.WriteLine($"{Path.GetFileName(eplPath)} {dec.Length} 字节；GFS0 位置 {string.Join(",", pos)}");
        if (pos.Count < 2) { Console.WriteLine("!! 找不到段"); return; }

        // ---- 找模型段
        // 【坑】背景段（bg_dot / bg_ribbon 等）的节点与网格数常常比角色段还多，只看 score 会误选背景。
        // 实测角色段 bbox 最大边 20~180 单位，背景段 1500~2400，所以先按 bbox 最大边过滤，再挑 score 最高。
        // 需要强制指定时传第 8 个参数 segK（= GFS0 序号 k）。
        var cands = new List<(int k, int s, int span, int score, float maxdim, ModelPack pack)>();
        for (int k = 1; k < pos.Count; k++)
        {
            int s = pos[k];
            int end = k + 1 < pos.Count ? pos[k + 1] : dec.Length;
            int span = end - s;
            if (span < 4096) continue;
            try
            {
                var tmpP = Path.Combine(SPLIT, "_probe.gfs");
                var buf = new byte[span];
                Array.Copy(dec, s, buf, 0, span);
                File.WriteAllBytes(tmpP, buf);
                var t = Resource.Load<ModelPack>(tmpP);
                var qs = new List<Vector3>();
                void ColQ(Node n) { var wt = n.WorldTransform; foreach (var m in n.Meshes) foreach (var v in m.Vertices) qs.Add(Vector3.Transform(v, wt)); foreach (var c in n.Children) ColQ(c); }
                ColQ(t.Model.RootNode);
                var mnQ = new Vector3(1e9f); var mxQ = new Vector3(-1e9f);
                foreach (var q in qs) { mnQ = Vector3.Min(mnQ, q); mxQ = Vector3.Max(mxQ, q); }
                var szQ = mxQ - mnQ;
                float maxdim = Math.Max(szQ.X, Math.Max(szQ.Y, szQ.Z));
                int score = t.Model.Nodes.Count() + 3 * t.Model.Meshes.Count() + (t.AnimationPack?.Animations?.Count > 0 ? 20 : 0);
                bool tooBig = maxdim > 400f;
                Console.WriteLine($"   段@{s} span={span} nodes={t.Model.Nodes.Count()} meshes={t.Model.Meshes.Count()} anim={t.AnimationPack?.Animations?.Count ?? 0} box={maxdim:F0} score={score}{(tooBig ? "   ← 背景尺寸，排除" : "")}");
                cands.Add((k, s, span, score, maxdim, t));
            }
            catch { }
        }
        if (cands.Count == 0) { Console.WriteLine("!! 没有可解析的模型段"); return; }
        var pick = forceK > 0 ? cands.FirstOrDefault(c => c.k == forceK) : default;
        if (pick.pack == null) pick = cands.Where(c => c.maxdim <= 400f).OrderByDescending(c => c.score).FirstOrDefault();
        if (pick.pack == null) pick = cands.OrderByDescending(c => c.score).FirstOrDefault();
        if (pick.pack == null) { Console.WriteLine("!! 没有可解析的模型段"); return; }
        ModelPack best = pick.pack;
        int bestStart = pick.s, bestSpan = pick.span;
        Console.WriteLine($"选中段 k={pick.k} @{pick.s} span={pick.span} score={pick.score} box={pick.maxdim:F0}");
        int S1 = bestStart, S2 = bestStart + bestSpan;
        int declLen = (dec[S1 - 4] << 24) | (dec[S1 - 3] << 16) | (dec[S1 - 2] << 8) | dec[S1 - 1];
        int TAIL = S2 - S1 - declLen;
        Console.WriteLine($"选中段 @{S1} span={bestSpan} 声明长度={declLen} 尾块={TAIL}");
        var mp = best;
        var root = mp.Model.RootNode;

        // ---- 平面：法线取 PCA 第三轴（朝 +Z），up = 世界 +Y 投影，right = up×N
        // keepName：逗号分隔的名字列表，命中节点连同整棵子树**原样保留**（不清网格）。
        // dropName：命中节点连同子树**直接删掉**，且不参与定框（用来去掉撑大包围盒的特效/道具）。
        // 两者的子树都不参与定框；不填则整段除立绘外全清。
        bool Match(string list, Node n) => list != null && n.Name != null &&
            list.Split(',').Any(t => t.Trim().Length > 0 &&
                n.Name.IndexOf(t.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
        bool IsKeep(Node n) => Match(keepName, n);
        bool IsDrop(Node n) => Match(dropName, n);
        // 按节点分组收集：有些模型的网格会挂在骨骼的**静止变换**上，坐标跑到几百单位外
        // （双叶的眼镜/眼球/膝盖），会把包围盒撑到 591 高。clusterOnly=true 时只保留
        // 「顶点最多的那个节点」附近的簇，把这种离群点剔掉。
        var nodeSets = new List<(string name, List<Vector3> ps)>();
        void Col(Node n)
        {
            if (IsKeep(n) || IsDrop(n)) return;
            var wt = n.WorldTransform;
            var mine = new List<Vector3>();
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) mine.Add(Vector3.Transform(v, wt));
            if (mine.Count > 0) nodeSets.Add((n.Name ?? "?", mine));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var pts = new List<Vector3>();
        if (clusterOnly && nodeSets.Count > 1)
        {
            var refSet = nodeSets.OrderByDescending(t => t.ps.Count).First();
            var rmn = new Vector3(1e9f); var rmx = new Vector3(-1e9f);
            foreach (var q in refSet.ps) { rmn = Vector3.Min(rmn, q); rmx = Vector3.Max(rmx, q); }
            var rc = (rmn + rmx) * 0.5f;
            float limit = Math.Max((rmx - rmn).Length() * 2.5f, 300f);
            var keptN = new List<string>(); var dropN = new List<string>();
            foreach (var (nm, ps) in nodeSets)
            {
                var cmn = new Vector3(1e9f); var cmx = new Vector3(-1e9f);
                foreach (var q in ps) { cmn = Vector3.Min(cmn, q); cmx = Vector3.Max(cmx, q); }
                var cc = (cmn + cmx) * 0.5f;
                if ((cc - rc).Length() <= limit || nm == refSet.name) { pts.AddRange(ps); keptN.Add(nm); }
                else dropN.Add($"{nm}({ps.Count})");
            }
            Console.WriteLine($"  簇过滤：基准 {refSet.name} 半径 {limit:F0}；保留 {keptN.Count} 组，剔掉 {dropN.Count} 组 {string.Join(" ", dropN)}");
        }
        else foreach (var (_, ps) in nodeSets) pts.AddRange(ps);
        if (pts.Count == 0) { Console.WriteLine("!! 没有顶点"); return; }
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var a1v = PI(C, null); var a2v = PI(C, new[] { a1v }); var a3v = PI(C, new[] { a1v, a2v });
        var Nrm = V(a3v);
        if (Nrm.Z < 0) Nrm = -Nrm;
        var Yw = new Vector3(0, 1, 0);
        var up0 = Yw - Nrm * Vector3.Dot(Nrm, Yw);
        if (up0.Length() < 0.1f) { up0 = V(a1v); }
        var U = Vector3.Normalize(up0);
        var R = Vector3.Normalize(Vector3.Cross(U, Nrm));
        Console.WriteLine($"法线={Nrm:F3} up={U:F3} right={R:F3}");

        float u1 = 1e9f, u2 = -1e9f, r1 = 1e9f, r2 = -1e9f;
        foreach (var p in pts)
        {
            var d = p - mean;
            float a = Vector3.Dot(d, U), b = Vector3.Dot(d, R);
            u1 = Math.Min(u1, a); u2 = Math.Max(u2, a);
            r1 = Math.Min(r1, b); r2 = Math.Max(r2, b);
        }
        float hUp = (u2 - u1) * scale, wRt = (r2 - r1) * scale;

        // ---- 图片比例对齐：方图塞进非方包围盒会被横向拉宽（霞的槽是 1.28:1，会胖 28%）。
        // 这里按 DDS 头里的真实宽高做等比收缩（contain），宁可留白也不变形；要撑满再用 scale 调。
        float imgAspect = 1f;
        var th = File.ReadAllBytes(texPath);
        if (th.Length > 128 && th[0] == 'D' && th[1] == 'D' && th[2] == 'S')
        {
            int dh = BitConverter.ToInt32(th, 12), dw = BitConverter.ToInt32(th, 16);
            if (dw > 0 && dh > 0) imgAspect = (float)dw / dh;
        }
        // 高度按模型定（人物大小不变），宽度按图片真实比例派生 —— 这样方图永远不变形。
        // 反过来的做法（把高度压下来去迁就宽度）会让「细高槽」里的人变得很小，双叶的 0.51 槽就踩过这个坑。
        float slotAspect = wRt / hUp;
        if (Math.Abs(slotAspect - imgAspect) > 0.02f)
        {
            float nw = hUp * imgAspect;
            Console.WriteLine($"按图片比例定宽：宽 {wRt:F2}→{nw:F2}（图 {imgAspect:F2} / 槽 {slotAspect:F2}）");
            wRt = nw;
        }

        // offx/offy 都是「平面自身的比例」：offy=0.1 就是往上挪 10% 的平面高度，offx 同理往右。
        // 【坑】offy 曾经被写进 R（横向）那一项，所以「往上挪」实际是往右挪，一直是坏的。
        var ctr = mean + U * ((u2 + u1) / 2 + offy * hUp) + R * ((r1 + r2) / 2 + offx * wRt);
        Console.WriteLine($"平面 center={ctr} 高={hUp:F2} 宽={wRt:F2} scale={scale} offx={offx} offy={offy}");

        var tl = ctr + U * (hUp / 2) - R * (wRt / 2);
        var tr = ctr + U * (hUp / 2) + R * (wRt / 2);
        var br = ctr - U * (hUp / 2) + R * (wRt / 2);
        var bl = ctr - U * (hUp / 2) - R * (wRt / 2);

        Matrix4x4 inv;
        if (!Matrix4x4.Invert(root.WorldTransform, out inv)) { Console.WriteLine("!! root 变换不可逆"); return; }
        var ltl = Vector3.Transform(tl, inv); var ltr = Vector3.Transform(tr, inv);
        var lbr = Vector3.Transform(br, inv); var lbl = Vector3.Transform(bl, inv);
        var lN = Vector3.Normalize(Vector3.TransformNormal(Nrm, inv));

        Vector3 Pos(double u, double v)
        {
            var top = ltl + (ltr - ltl) * (float)u;
            var bot = lbl + (lbr - lbl) * (float)u;
            return top + (bot - top) * (float)v;
        }

        // ---- 按掩码切四边形
        // 掩码格式：新版带 12 字节头 "AOA1" + u32 宽 + u32 高（纹理非正方形）；
        // 旧版是裸的 N×N 字节（方图），保持兼容。
        var maskRaw = File.ReadAllBytes(maskPath);
        int MW, MH;
        byte[] mask;
        if (maskRaw.Length > 12 && maskRaw[0] == (byte)'A' && maskRaw[1] == (byte)'O' &&
            maskRaw[2] == (byte)'A' && maskRaw[3] == (byte)'1')
        {
            MW = BitConverter.ToInt32(maskRaw, 4);
            MH = BitConverter.ToInt32(maskRaw, 8);
            mask = new byte[MW * MH];
            Array.Copy(maskRaw, 12, mask, 0, mask.Length);
        }
        else
        {
            MW = MH = (int)Math.Round(Math.Sqrt(maskRaw.Length));
            if (MW * MH != maskRaw.Length) { Console.WriteLine($"!! 掩码长度 {maskRaw.Length} 不是平方数"); return; }
            mask = maskRaw;
        }
        Console.WriteLine($"掩码 {MW}x{MH}");
        int N = MW;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<Triangle>();
        int quads = 0;
        for (int y = 0; y < MH; y++)
        {
            int x = 0;
            while (x < MW)
            {
                if (mask[y * MW + x] == 0) { x++; continue; }
                int x0 = x;
                while (x < MW && mask[y * MW + x] != 0) x++;
                double u0 = (double)x0 / MW, u1d = (double)x / MW;
                double v0 = (double)y / MH, v1d = (double)(y + 1) / MH;
                int b = verts.Count;
                verts.Add(Pos(u0, v0)); verts.Add(Pos(u1d, v0));
                verts.Add(Pos(u1d, v1d)); verts.Add(Pos(u0, v1d));
                uvs.Add(new Vector2((float)u0, (float)v0));
                uvs.Add(new Vector2((float)u1d, (float)v0));
                uvs.Add(new Vector2((float)u1d, (float)v1d));
                uvs.Add(new Vector2((float)u0, (float)v1d));
                tris.Add(new Triangle((uint)b, (uint)(b + 1), (uint)(b + 2)));
                tris.Add(new Triangle((uint)b, (uint)(b + 2), (uint)(b + 3)));
                quads++;
            }
        }
        Console.WriteLine($"轮廓四边形 {quads}；顶点 {verts.Count} 三角形 {tris.Count}");
        if (verts.Count > 65000) { Console.WriteLine("!! 顶点超过 UInt16 上限"); return; }

        var srcMesh = mp.Model.Meshes.First();
        var mesh = new Mesh
        {
            Field14 = srcMesh.Field14,
            Unk_StrideType = srcMesh.Unk_StrideType,
            Unk_VertexWeight = 0,
            Flags = srcMesh.Flags & ~GeometryFlags.HasVertexWeights,  // 静态面片不需要蒙皮权重
            VertexAttributeFlags = VertexAttributeFlags.Position | VertexAttributeFlags.Normal | VertexAttributeFlags.TexCoord0,
            Vertices = verts.ToArray(),
            Normals = Enumerable.Repeat(lN, verts.Count).ToArray(),
            TexCoordsChannel0 = uvs.ToArray(),
            Triangles = tris.ToArray(),
            TriangleIndexFormat = TriangleIndexFormat.UInt16,
        };
        var vmin = verts[0]; var vmax = verts[0];
        foreach (var v in verts) { vmin = Vector3.Min(vmin, v); vmax = Vector3.Max(vmax, v); }
        mesh.BoundingBox = new BoundingBox(vmin, vmax);
        mesh.BoundingSphere = new BoundingSphere((vmin + vmax) / 2, (vmax - vmin).Length() / 2);

        // ---- 材质：统一克隆 HERO 段已验证可用的 dot01
        // 【坑 1】段内的纯色材质（flags=0x43）就算补上 HasDiffuseMap 也不会采样贴图：
        //   它自带 TexCoordFlags0=0xFFFFFFFF、新建 TextureMap 的 Flags=0、UV 变换矩阵是单位值，
        //   shader 直接忽略贴图 → 立绘变成一块纯白剪影（杏 / 龙司 / 明智就是这个现象）。
        //   而 dot01 是 TexCoordFlags0=0xFFFFFFF8、TextureMap.Flags=1，在 Joker 上已验证能采样。
        //   所以拿 dot01 整份当模板，只改名字和贴图，其它参数一字不动。
        // 【坑 2】不要给 AmbientColor 填 1：dot01 原本 ambient=(0,0,0)，
        //   填满等于给贴图糊一层 100% 环境光，画面整体过曝发白（上一版所有角色都偏白的原因）。
        string texKey = Path.GetFileNameWithoutExtension(texPath) + ".dds";
        Material mat;
        var tmpl = DotTemplate();
        if (tmpl != null)
        {
            mat = tmpl;
            mat.Name = "art_cut";
            mat.DiffuseMap.Name = texKey;
            // 清掉 HasUVAnimation(0x80)：AI 段的动画里可能有材质 UV 轨道，保留会让贴图自己滚。
            // 采样不依赖这一位——真(MAKOTO)的 eye 材质就是 0x00100043（有贴图、无 0x80）且显示正常。
            mat.Flags &= ~MaterialFlags.HasUVAnimation;
            mp.Materials["art_cut"] = mat;
            Console.WriteLine($"材质模板 dot01 → art_cut：flags=0x{(uint)mat.Flags:X8} uv0=0x{mat.TexCoordFlags0:X8} mapFlags={mat.DiffuseMap.Flags} ambient={mat.LegacyParameters.AmbientColor.X:F2} 贴图={texKey}");
        }
        else
        {
            Console.WriteLine("!! 找不到 dot01 模板，退回旧逻辑（可能全白）");
            var mats = mp.Materials.Values.ToList();
            mat = mats.Where(m => m.DiffuseMap != null).FirstOrDefault() ?? mats.First();
            mat.Flags |= MaterialFlags.HasDiffuseMap;
            if (mat.DiffuseMap == null) mat.DiffuseMap = new TextureMap(texKey);
            else { texKey = mat.DiffuseMap.Name; }
            mp.Materials[mat.Name] = mat;
        }
        mat.DisableBackfaceCulling = 1;
        mesh.MaterialName = mat.Name;

        int removed = 0, kept = 0, dropped = 0;
        // 【坑】drop 掉一个节点时必须连子树一起清，否则它子节点挂的网格会留在场景里
        // （明智B 的 chain 组就是这样：父节点自己没有网格，10 个锁链网格全在子节点上）。
        int ClearTree(Node n)
        {
            int c = n.Attachments.Count;
            n.Attachments.Clear();
            foreach (var ch in n.Children) c += ClearTree(ch);
            return c;
        }
        void Strip(Node n)
        {
            if (IsKeep(n)) { kept += n.Attachments.Count; return; }
            if (IsDrop(n)) { dropped += ClearTree(n); return; }
            removed += n.Attachments.Count;
            n.Attachments.Clear();
            foreach (var c in n.Children) Strip(c);
        }
        Strip(root);
        var nArt = new Node("art_cutout");
        nArt.Attachments.Add(new NodeMeshAttachment(mesh));
        root.AddChildNode(nArt);
        Console.WriteLine($"摘掉 {removed} 个网格；保留 {kept}（{keepName ?? "-"}）；删除 {dropped}（{dropName ?? "-"}）；现节点 {mp.Model.Nodes.Count()} 网格 {mp.Model.Meshes.Count()}");

        mp.Textures[texKey] = new Texture(texKey, TextureFormat.DDS, File.ReadAllBytes(texPath));
        Console.WriteLine($"贴图 {texKey} = {mp.Textures[texKey].Data.Length} 字节；贴图数 {mp.Textures.Count}");

        var tmpOut = Path.Combine(SPLIT, "_fit8_out.gfs");
        Console.Out.Flush();
        try { mp.Save(tmpOut); }
        catch (Exception ex) { Console.WriteLine("!! 保存异常: " + ex); Console.Out.Flush(); return; }
        Console.Out.Flush();
        var gfs = File.ReadAllBytes(tmpOut);
        Console.WriteLine($"GFD 存出 = {gfs.Length}（原段 {declLen}）");

        var outp = new List<byte>();
        outp.AddRange(dec.AsSpan(0, S1).ToArray());
        outp.AddRange(gfs);
        outp.AddRange(dec.AsSpan(S1 + declLen, TAIL).ToArray());
        outp.AddRange(dec.AsSpan(S2).ToArray());
        var od = outp.ToArray();
        od[S1 - 4] = (byte)(gfs.Length >> 24);
        od[S1 - 3] = (byte)(gfs.Length >> 16);
        od[S1 - 2] = (byte)(gfs.Length >> 8);
        od[S1 - 1] = (byte)gfs.Length;
        File.WriteAllBytes(outPath, od);
        Console.WriteLine($"写出 {outPath} {od.Length} 字节（原 {dec.Length}，差 {od.Length - dec.Length}）");

        // ---- 校验：各段声明长度与实际到下一段的距离
        var pos2 = new List<int>();
        for (int i = 0; i + 4 <= od.Length; i++)
            if (od[i] == 0x47 && od[i + 1] == 0x46 && od[i + 2] == 0x53 && od[i + 3] == 0x30) pos2.Add(i);
        foreach (var p in pos2)
        {
            if (p < 4) continue;
            int L = (od[p - 4] << 24) | (od[p - 3] << 16) | (od[p - 2] << 8) | od[p - 1];
            var nxt = pos2.Where(x => x > p).DefaultIfEmpty(od.Length).First();
            Console.WriteLine($"  段@{p} 声明={L} 到下一段={nxt - p} 差={nxt - p - L}");
        }
    }

    // -------------------------------------------------------------- buildfit7
    // 【v17】fit6 的图能正常显示，但原 PNG 的透明区被 DXT1 丢 alpha 后露出纯红底。
    // 本版不用引擎的透明混合（不确定 blend 参数/排序），而是**按 alpha 掩码切几何**：
    // 每扫描行只保留 alpha>=128 的连续像素段，一段生成一个四边形，材质仍是已验证可用的
    // Opaque（dot01），因此不依赖任何透明度设置，背景在几何上就不存在。
    static void BuildFit7(string texPath, string maskPath, string outPath)
    {
        const int TAIL = 242;
        const string DECPATH = @"D:\ModMaker\_tut\cpkout\BKSK_HERO_CTE.EPL.dec";
        const int S1 = 134347, S2 = 286442;
        const int N = 512;

        var dec = File.ReadAllBytes(DECPATH);
        var blk1Raw = new byte[S2 - S1];
        Array.Copy(dec, S1, blk1Raw, 0, blk1Raw.Length);

        var tmpIn = Path.Combine(SPLIT, "blk1_dec_in.gfs");
        File.WriteAllBytes(tmpIn, blk1Raw);
        var mp = Resource.Load<ModelPack>(tmpIn);
        var root = mp.Model.RootNode;

        // ---- 用原模型点云求正对相机的平面（与 fit6 同一套算法）
        var pts = new List<Vector3>();
        void Col(Node n)
        {
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null); var right = PI(C, new[] { up }); var nrm = PI(C, new[] { up, right });
        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x);
            a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }
        var center = mean + V(up) * (float)((a1 + b1) / 2) + V(right) * (float)((a2 + b2) / 2);
        double hUp = b1 - a1, wRt = b2 - a2;
        var U = V(up); var R = V(right); var Nrm = V(nrm);

        var tl = center + U * (float)(hUp / 2) - R * (float)(wRt / 2);
        var tr = center + U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var br = center - U * (float)(hUp / 2) + R * (float)(wRt / 2);
        var bl = center - U * (float)(hUp / 2) - R * (float)(wRt / 2);

        Matrix4x4 inv;
        if (!Matrix4x4.Invert(root.WorldTransform, out inv)) { Console.WriteLine("!! root 变换不可逆"); return; }
        var ltl = Vector3.Transform(tl, inv); var ltr = Vector3.Transform(tr, inv);
        var lbr = Vector3.Transform(br, inv); var lbl = Vector3.Transform(bl, inv);
        var lN = Vector3.Normalize(Vector3.TransformNormal(Nrm, inv));
        Console.WriteLine($"平面 高={hUp:F2} 宽={wRt:F2}；UV(0,0)->{ltl} UV(1,1)->{lbr}");

        // UV -> 局部坐标的双线性映射（与 fit6 四边形的 UV 分配完全一致）
        Vector3 Pos(double u, double v)
        {
            var top = ltl + (ltr - ltl) * (float)u;
            var bot = lbl + (lbr - lbl) * (float)u;
            return top + (bot - top) * (float)v;
        }

        // ---- 按掩码逐行取连续段
        var mask = File.ReadAllBytes(maskPath);
        if (mask.Length != N * N) { Console.WriteLine($"!! 掩码长度 {mask.Length} != {N * N}"); return; }
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<Triangle>();
        int quads = 0;
        for (int y = 0; y < N; y++)
        {
            int x = 0;
            while (x < N)
            {
                if (mask[y * N + x] == 0) { x++; continue; }
                int x0 = x;
                while (x < N && mask[y * N + x] != 0) x++;
                double u0 = (double)x0 / N, u1 = (double)x / N;
                double v0 = (double)y / N, v1 = (double)(y + 1) / N;
                int b = verts.Count;
                verts.Add(Pos(u0, v0)); verts.Add(Pos(u1, v0));
                verts.Add(Pos(u1, v1)); verts.Add(Pos(u0, v1));
                uvs.Add(new Vector2((float)u0, (float)v0));
                uvs.Add(new Vector2((float)u1, (float)v0));
                uvs.Add(new Vector2((float)u1, (float)v1));
                uvs.Add(new Vector2((float)u0, (float)v1));
                tris.Add(new Triangle((uint)b, (uint)(b + 1), (uint)(b + 2)));
                tris.Add(new Triangle((uint)b, (uint)(b + 2), (uint)(b + 3)));
                quads++;
            }
        }
        Console.WriteLine($"轮廓四边形 {quads} 个；顶点 {verts.Count} 三角形 {tris.Count}");
        if (verts.Count > 65000) { Console.WriteLine("!! 顶点超过 UInt16 上限"); return; }

        var srcMesh = mp.Model.Meshes.First();
        var mesh = new Mesh
        {
            Field14 = srcMesh.Field14,
            Unk_StrideType = srcMesh.Unk_StrideType,
            Unk_VertexWeight = 0,
            Flags = srcMesh.Flags,
            VertexAttributeFlags = VertexAttributeFlags.Position | VertexAttributeFlags.Normal | VertexAttributeFlags.TexCoord0,
            Vertices = verts.ToArray(),
            Normals = Enumerable.Repeat(lN, verts.Count).ToArray(),
            TexCoordsChannel0 = uvs.ToArray(),
            Triangles = tris.ToArray(),
            TriangleIndexFormat = TriangleIndexFormat.UInt16,
            MaterialName = "dot01",
        };
        var vmin = verts[0]; var vmax = verts[0];
        foreach (var v in verts) { vmin = Vector3.Min(vmin, v); vmax = Vector3.Max(vmax, v); }
        mesh.BoundingBox = new BoundingBox(vmin, vmax);
        mesh.BoundingSphere = new BoundingSphere((vmin + vmax) / 2, (vmax - vmin).Length() / 2);

        // ---- 材质：dot01 双面、无 UV 动画、纯白
        var mat = mp.Materials.Values.First(m => m.Name == "dot01");
        mat.DisableBackfaceCulling = 1;
        mat.LegacyParameters.DiffuseColor = new Vector4(1f, 1f, 1f, 1f);
        mat.LegacyParameters.AmbientColor = new Vector4(1f, 1f, 1f, 1f);
        mat.Flags &= ~MaterialFlags.HasUVAnimation;
        Console.WriteLine($"材质 dot01 flags=0x{(uint)mat.Flags:X8} draw={mat.DrawMethod} 双面={mat.DisableBackfaceCulling}");

        int removed = 0;
        void Strip(Node n)
        {
            removed += n.Attachments.Count;
            n.Attachments.Clear();
            foreach (var c in n.Children) Strip(c);
        }
        Strip(root);

        var nArt = new Node("art_cutout");
        nArt.Attachments.Add(new NodeMeshAttachment(mesh));
        root.AddChildNode(nArt);
        Console.WriteLine($"摘掉 {removed} 个网格；现节点 {mp.Model.Nodes.Count()} 网格 {mp.Model.Meshes.Count()}");

        const string texKey = "syuzinkou_dot2.dds";
        mp.Textures[texKey] = new Texture(texKey, TextureFormat.DDS, File.ReadAllBytes(texPath));
        Console.WriteLine($"贴图 {texKey} = {mp.Textures[texKey].Data.Length} 字节");

        var tmp = Path.Combine(SPLIT, "blk1_fit7.gfs");
        mp.Save(tmp);
        var gfs = File.ReadAllBytes(tmp);
        Console.WriteLine($"GFD 存出 blk1 = {gfs.Length}（原段 {blk1Raw.Length}）");

        var outp = new List<byte>();
        outp.AddRange(dec.AsSpan(0, S1).ToArray());
        outp.AddRange(gfs);
        outp.AddRange(dec.AsSpan(S2 - TAIL, TAIL).ToArray());
        outp.AddRange(dec.AsSpan(S2).ToArray());
        var od = outp.ToArray();

        int lenOff = S1 - 4;
        Console.WriteLine($"段长度字段 @{lenOff}: {od[lenOff] << 24 | od[lenOff + 1] << 16 | od[lenOff + 2] << 8 | od[lenOff + 3]} -> {gfs.Length}");
        od[lenOff] = (byte)(gfs.Length >> 24);
        od[lenOff + 1] = (byte)(gfs.Length >> 16);
        od[lenOff + 2] = (byte)(gfs.Length >> 8);
        od[lenOff + 3] = (byte)gfs.Length;

        File.WriteAllBytes(outPath, od);
        Console.WriteLine($"写出 {outPath} {od.Length} 字节（原 {dec.Length}，差 {od.Length - dec.Length}）");

        var pos = new List<int>();
        for (int i = 0; i + 4 <= od.Length; i++) if (od[i] == 0x47 && od[i + 1] == 0x46 && od[i + 2] == 0x53 && od[i + 3] == 0x30) pos.Add(i);
        Console.WriteLine($"GFS0 at {string.Join(",", pos)}");
        foreach (var p in pos)
        {
            if (p < 4) continue;
            int L = (od[p - 4] << 24) | (od[p - 3] << 16) | (od[p - 2] << 8) | od[p - 1];
            var nxt = pos.Where(x => x > p).DefaultIfEmpty(od.Length).First();
            Console.WriteLine($"  段@{p} 声明长度={L} 到下一段={nxt - p} 差={nxt - p - L}");
        }
    }

    // ------------------------------------------------------------- buildfit5
    // 【v9】根因更正：本 EPL 的第 2 段（blk1）是「0:13 之前那段骨骼动画」用的 3D 人形模型
    // （32 网格 / 4643 顶点 / 36 骨骼），动它必然在播动画时崩。
    // 0:13 的剪纸立绘在本 EPL 的第 5 段（blk4，带 shuzinkou_* 贴图、19 节点 / 15 网格）。
    // 本版：blk0 / blk1 / blk2 / blk3 逐字节原版，只改 blk4。
    static void BuildFit5(string texPath, string outPath)
    {
        var blk4Path = Path.Combine(SPLIT, "blk4.GFS");
        var origBlk4 = File.ReadAllBytes(blk4Path);
        var mp = Resource.Load<ModelPack>(blk4Path);
        var root = mp.Model.RootNode;

        var nodes = new List<Node>();
        void Col(Node n)
        {
            nodes.Add(n);
            foreach (var c in n.Children) Col(c);
        }
        Col(root);

        // 立绘主体的材质（纯色剪影 + 黑色块），用它们的顶点定投影范围
        var bodyMats = new HashSet<string> { "white", "03 - Default" };
        float x1 = 1e9f, x2 = -1e9f, y1 = 1e9f, y2 = -1e9f;
        foreach (var n in nodes)
        {
            var wt = n.WorldTransform;
            foreach (var me in n.Meshes)
            {
                if (!bodyMats.Contains(me.MaterialName)) continue;
                foreach (var v in me.Vertices)
                {
                    var p = Vector3.Transform(v, wt);
                    if (p.X < x1) x1 = p.X;
                    if (p.X > x2) x2 = p.X;
                    if (p.Y < y1) y1 = p.Y;
                    if (p.Y > y2) y2 = p.Y;
                }
            }
        }
        Console.WriteLine($"立绘主体 x[{x1:F1},{x2:F1}] y[{y1:F1},{y2:F1}] 宽={x2 - x1:F1} 高={y2 - y1:F1}");

        int touched = 0, tv = 0;
        foreach (var n in nodes)
        {
            var wt = n.WorldTransform;
            foreach (var me in n.Meshes)
            {
                if (!bodyMats.Contains(me.MaterialName)) continue;
                var uvs = new Vector2[me.Vertices.Length];
                for (int i = 0; i < me.Vertices.Length; i++)
                {
                    var p = Vector3.Transform(me.Vertices[i], wt);
                    uvs[i] = new Vector2(
                        (p.X - x1) / (x2 - x1),
                        (y2 - p.Y) / (y2 - y1));
                }
                me.TexCoordsChannel0 = uvs;
                me.VertexAttributeFlags |= VertexAttributeFlags.TexCoord0;
                touched++;
                tv += uvs.Length;
            }
        }
        Console.WriteLine($"补 UV 网格 {touched} 个 / 顶点 {tv}");

        foreach (var key in bodyMats)
        {
            var m = mp.Materials[key];
            m.Flags |= MaterialFlags.HasDiffuseMap | MaterialFlags.HasUVAnimation;
            m.DiffuseMap = new TextureMap("shuzinkou_t.dds");
            m.DisableBackfaceCulling = 1;
        }
        Console.WriteLine($"材质 {string.Join(",", bodyMats)} 已挂 shuzinkou_t.dds");

        // 同名替换贴图数据（不新增条目）
        mp.Textures["shuzinkou_t.dds"] = new Texture("shuzinkou_t.dds", TextureFormat.DDS, File.ReadAllBytes(texPath));

        var tmp = Path.Combine(SPLIT, "blk4_fit5.GFS");
        mp.Save(tmp);
        var gfs = File.ReadAllBytes(tmp);
        Console.WriteLine($"blk4 存出 {gfs.Length}（原 {origBlk4.Length}）");

        // 补回 GFDLibrary 存盘时丢掉的尾部（原 67326 - 存出 65717 = 1609）
        int rtLen = (int)new FileInfo(Path.Combine(SPLIT, "blk4_rt.GFS")).Length;
        int tailLen = origBlk4.Length - rtLen;
        var full = new byte[gfs.Length + tailLen];
        Array.Copy(gfs, full, gfs.Length);
        Array.Copy(origBlk4, origBlk4.Length - tailLen, full, gfs.Length, tailLen);
        Console.WriteLine($"补尾 {tailLen} 字节");

        // 拼回：前 4 段（0..289423）逐字节原版 + 新 blk4
        var orig = File.ReadAllBytes(SRC);
        var head = new byte[Offs[4]];
        Array.Copy(orig, head, head.Length);
        using (var fs = File.Create(outPath))
        {
            fs.Write(head, 0, head.Length);
            fs.Write(full, 0, full.Length);
        }
        Console.WriteLine($"拼回 {outPath} {new FileInfo(outPath).Length}（原 {orig.Length}）");

        // 校验：前 4 段必须与原版逐字节一致
        var outp = File.ReadAllBytes(outPath);
        int bad = 0;
        for (int i = 0; i < head.Length; i++) if (outp[i] != orig[i]) bad++;
        Console.WriteLine($"前 {head.Length} 字节差异 {bad} 个（必须为 0）");
    }

    // ------------------------------------------------------------- buildflat
    // 保留原 blk1 的全部节点/网格/材质/动画，只把每个网格的 UV 换成
    // 「把整张贴图按世界坐标投影到立绘平面」，材质统一换成贴图材质。
    // 这样结构（含 AnimationPack）与原版一致，避免事件系统找不到动画而崩。
    static void BuildFlat(string texPath, string outPath)
    {
        var mp = Resource.Load<ModelPack>(Path.Combine(SPLIT, "blk1.GFS"));
        var root = mp.Model.RootNode;

        var pts = new List<Vector3>();
        var nodes = new List<Node>();
        void Col(Node n)
        {
            nodes.Add(n);
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null);
        var right = PI(C, new[] { up });
        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x);
            a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }
        Console.WriteLine($"平面 高={b1 - a1:F2} 宽={b2 - a2:F2} 顶点总数={pts.Count}");

        int touched = 0, totalV = 0;
        foreach (var n in nodes)
        {
            var wt = n.WorldTransform;
            foreach (var mesh in n.Meshes)
            {
                var uvs = new Vector2[mesh.Vertices.Length];
                for (int i = 0; i < mesh.Vertices.Length; i++)
                {
                    var p = Vector3.Transform(mesh.Vertices[i], wt);
                    double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
                    double x = D(d, up), y = D(d, right);
                    uvs[i] = new Vector2(
                        (float)((y - a2) / (b2 - a2)),
                        (float)(1.0 - (x - a1) / (b1 - a1)));
                }
                mesh.TexCoordsChannel0 = uvs;
                mesh.VertexAttributeFlags |= VertexAttributeFlags.TexCoord0;
                mesh.MaterialName = "art";
                touched++;
                totalV += uvs.Length;
            }
        }
        Console.WriteLine($"改写网格 {touched} 个 / 顶点 {totalV}");

        var src = mp.Materials["white"];
        var mat = new Material("art");
        foreach (var p in typeof(Material).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite) continue;
            if (p.Name == "Name" || p.Name == "ResourceType" || p.Name == "Version") continue;
            if (p.PropertyType.Name.StartsWith("TextureMap")) continue;
            try { p.SetValue(mat, p.GetValue(src)); } catch { }
        }
        mat.Name = "art";
        mat.Flags = src.Flags | MaterialFlags.HasDiffuseMap;
        mat.DiffuseMap = new TextureMap("portrait.dds");
        mat.DisableBackfaceCulling = 1;
        mat.DrawMethod = MaterialDrawMethod.Opaque;
        mp.Materials.Add(mat);
        mp.Textures.Add(new Texture("portrait.dds", TextureFormat.DDS, File.ReadAllBytes(texPath)));

        var tmp = Path.Combine(SPLIT, "blk1_flat.GFS");
        mp.Save(tmp);
        Console.WriteLine($"blk1_flat {new FileInfo(tmp).Length} 字节 (原 {new FileInfo(Path.Combine(SPLIT, "blk1.GFS")).Length})");

        var re = Resource.Load<ModelPack>(tmp);
        Console.WriteLine($"回读 nodes={re.Model.Nodes.Count()} meshes={re.Model.Meshes.Count()} mats={re.Materials.Count} tex={re.Textures.Count} anim={(re.AnimationPack?.Animations?.Count ?? -1)}");
        var uvCount = 0; foreach (var m in re.Model.Meshes) if (m.TexCoordsChannel0 != null) uvCount++;
        Console.WriteLine($"回读带 UV 网格 {uvCount}");

        // 拼回
        var orig = File.ReadAllBytes(SRC);
        var parts = new List<byte[]>();
        for (int i = 0; i < Offs.Length; i++)
        {
            int end = i + 1 < Offs.Length ? Offs[i + 1] : orig.Length;
            var seg = new byte[end - Offs[i]];
            Array.Copy(orig, Offs[i], seg, 0, seg.Length);
            parts.Add(seg);
        }
        parts[1] = File.ReadAllBytes(tmp);
        using (var fs = File.Create(outPath)) foreach (var p in parts) fs.Write(p, 0, p.Length);
        Console.WriteLine($"拼回 {outPath} {new FileInfo(outPath).Length} 字节");
        Verify(outPath);
    }

    // ---------------------------------------------------------------- buildh
    // 最大保真版：字典条目数量与原版完全一致
    //   节点 36 / 网格 32 / 顶点 4643 / 材质 12 / 贴图 3
    //   改动只有三样：网格补 UV（世界坐标投影）、每个已有材质挂 DiffuseMap、
    //   把 syuzinkou_dot2.dds 的数据换成 Joker 图（名字与顺位不变）
    //   最后把 GFDLibrary 会丢掉的尾部 242 字节原样补回
    static void BuildH(string texPath, string outPath, bool uvOnly = false)
    {
        var srcBlk1 = Path.Combine(SPLIT, "blk1.GFS");
        var origBlk1 = File.ReadAllBytes(srcBlk1);
        var mp = Resource.Load<ModelPack>(srcBlk1);
        var root = mp.Model.RootNode;

        var pts = new List<Vector3>();
        var nodes = new List<Node>();
        void Col(Node n)
        {
            nodes.Add(n);
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null);
        var right = PI(C, new[] { up });
        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x);
            a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }

        int touched = 0;
        foreach (var n in nodes)
        {
            var wt = n.WorldTransform;
            foreach (var mesh in n.Meshes)
            {
                var uvs = new Vector2[mesh.Vertices.Length];
                for (int i = 0; i < mesh.Vertices.Length; i++)
                {
                    var p = Vector3.Transform(mesh.Vertices[i], wt);
                    double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
                    double x = D(d, up), y = D(d, right);
                    uvs[i] = new Vector2((float)((y - a2) / (b2 - a2)), (float)(1.0 - (x - a1) / (b1 - a1)));
                }
                mesh.TexCoordsChannel0 = uvs;
                mesh.VertexAttributeFlags |= VertexAttributeFlags.TexCoord0;
                touched++;
            }
        }
        Console.WriteLine($"平面 高={b1 - a1:F2} 宽={b2 - a2:F2}  网格 {touched}  顶点 {pts.Count}");

        // 贴图：同名替换数据，条目顺位不变
        const string texKey = "syuzinkou_dot2.dds";
        if (!uvOnly)
        {
            var joker = new Texture(texKey, TextureFormat.DDS, File.ReadAllBytes(texPath));
            mp.Textures[texKey] = joker;

            // 材质：不新增，全部挂上这张图
            foreach (var kv in mp.Materials)
            {
                var m = kv.Value;
                m.Flags |= MaterialFlags.HasDiffuseMap | MaterialFlags.HasUVAnimation;
                m.DiffuseMap = new TextureMap(texKey);
                m.DisableBackfaceCulling = 1;
            }
        }
        foreach (var kv in mp.Materials)
            Console.WriteLine($"   mat {kv.Value.Name,-14} flags=0x{(uint)kv.Value.Flags:X8} diff='{kv.Value.DiffuseMap?.Name}'");
        Console.WriteLine($"mats={mp.Materials.Count} tex={mp.Textures.Count}");

        var tmp = Path.Combine(SPLIT, uvOnly ? "blk1_uv.GFS" : "blk1_h.GFS");
        mp.Save(tmp);
        var saved = File.ReadAllBytes(tmp);

        // GFDLibrary 丢掉的尾部（含 EMPTY / M-3D0 材质属性与外部 GFS 路径）原样接回
        const int TAIL = 242;
        var tail = new byte[TAIL];
        Array.Copy(origBlk1, origBlk1.Length - TAIL, tail, 0, TAIL);
        var full = new byte[saved.Length + TAIL];
        Array.Copy(saved, full, saved.Length);
        Array.Copy(tail, 0, full, saved.Length, TAIL);
        File.WriteAllBytes(tmp, full);
        Console.WriteLine($"blk1_h {full.Length} 字节 (原 {origBlk1.Length}，GFD 存出 {saved.Length} + 补尾 {TAIL})");

        var re = Resource.Load<ModelPack>(tmp);
        Console.WriteLine($"回读 nodes={re.Model.Nodes.Count()} meshes={re.Model.Meshes.Count()} mats={re.Materials.Count} tex={re.Textures.Count} anim={(re.AnimationPack?.Animations?.Count ?? -1)}");
        int uv = 0; foreach (var m in re.Model.Meshes) if (m.TexCoordsChannel0 != null) uv++;
        Console.WriteLine($"回读带 UV 网格 {uv}");

        var orig = File.ReadAllBytes(SRC);
        var parts = new List<byte[]>();
        for (int i = 0; i < Offs.Length; i++)
        {
            int end = i + 1 < Offs.Length ? Offs[i + 1] : orig.Length;
            var seg = new byte[end - Offs[i]];
            Array.Copy(orig, Offs[i], seg, 0, seg.Length);
            parts.Add(seg);
        }
        parts[1] = full;
        using (var fs = File.Create(outPath)) foreach (var p in parts) fs.Write(p, 0, p.Length);
        Console.WriteLine($"拼回 {outPath} {new FileInfo(outPath).Length} 字节");
        Verify(outPath);
    }


    // ------------------------------------------------------------ uv 包围盒
    static (List<Node> nodes, Vector3 mean, double[] up, double[] right, double a1, double b1, double a2, double b2) Project()
    {
        var mp = Resource.Load<ModelPack>(Path.Combine(SPLIT, "blk1.GFS"));
        var root = mp.Model.RootNode;
        var pts = new List<Vector3>();
        var nodes = new List<Node>();
        void Col(Node n)
        {
            nodes.Add(n);
            var wt = n.WorldTransform;
            foreach (var m in n.Meshes) foreach (var v in m.Vertices) pts.Add(Vector3.Transform(v, wt));
            foreach (var c in n.Children) Col(c);
        }
        Col(root);
        var mean = Vector3.Zero;
        foreach (var p in pts) mean += p;
        mean /= pts.Count;
        double[,] C = new double[3, 3];
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] += d[i] * d[j];
        }
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) C[i, j] /= pts.Count;
        var up = PI(C, null);
        var right = PI(C, new[] { up });
        double a1 = 1e9, b1 = -1e9, a2 = 1e9, b2 = -1e9;
        foreach (var p in pts)
        {
            double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
            double x = D(d, up), y = D(d, right);
            a1 = Math.Min(a1, x); b1 = Math.Max(b1, x);
            a2 = Math.Min(a2, y); b2 = Math.Max(b2, y);
        }
        return (nodes, mean, up, right, a1, b1, a2, b2);
    }

    static void UvBox()
    {
        var (nodes, mean, up, right, a1, b1, a2, b2) = Project();
        Console.WriteLine("# mat,u0,v0,u1,v1,n");
        var rows = new List<string>();
        var triPts = new List<string>();
        foreach (var n in nodes)
        {
            var wt = n.WorldTransform;
            foreach (var mesh in n.Meshes)
            {
                double u0 = 9, u1 = -9, v0 = 9, v1 = -9;
                foreach (var v in mesh.Vertices)
                {
                    var p = Vector3.Transform(v, wt);
                    double[] d = { p.X - mean.X, p.Y - mean.Y, p.Z - mean.Z };
                    double x = D(d, up), y = D(d, right);
                    double u = (y - a2) / (b2 - a2);
                    double vv = 1.0 - (x - a1) / (b1 - a1);
                    u0 = Math.Min(u0, u); u1 = Math.Max(u1, u);
                    v0 = Math.Min(v0, vv); v1 = Math.Max(v1, vv);
                }
                rows.Add(string.Format("{0},{1:F5},{2:F5},{3:F5},{4:F5},{5}",
                    mesh.MaterialName, u0, v0, u1, v1, mesh.Vertices.Length));
                foreach (var tri in mesh.Triangles)
                {
                    Vector3 acc2 = Vector3.Zero;
                    acc2 += Vector3.Transform(mesh.Vertices[(int)tri.A], wt);
                    acc2 += Vector3.Transform(mesh.Vertices[(int)tri.B], wt);
                    acc2 += Vector3.Transform(mesh.Vertices[(int)tri.C], wt);
                    acc2 /= 3f;
                    double[] d2 = { acc2.X - mean.X, acc2.Y - mean.Y, acc2.Z - mean.Z };
                    double xx = D(d2, up), yy = D(d2, right);
                    double uu = (yy - a2) / (b2 - a2);
                    double vv2 = 1.0 - (xx - a1) / (b1 - a1);
                    triPts.Add(string.Format("P,{0},{1:F5},{2:F5}", mesh.MaterialName, uu, vv2));
                }
            }
        }
        foreach (var r in rows) Console.WriteLine(r);
        foreach (var r in triPts) Console.WriteLine(r);
    }

    static void BuildTint(string csvPath, string outPath)
    {
        var srcBlk1 = Path.Combine(SPLIT, "blk1.GFS");
        var origBlk1 = File.ReadAllBytes(srcBlk1);
        var mp = Resource.Load<ModelPack>(srcBlk1);

        var tint = new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(csvPath))
        {
            if (line.Length == 0 || line[0] == '#') continue;
            var p = line.Split(',');
            tint[p[0]] = new Vector3(float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture),
                                     float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture),
                                     float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture));
        }

        foreach (var kv in mp.Materials)
        {
            var m = kv.Value;
            Vector3 c;
            if (!tint.TryGetValue(m.Name, out c)) { Console.WriteLine($"  skip {m.Name}"); continue; }
            var lp = m.LegacyParameters;
            float lum = 0.299f * c.X + 0.587f * c.Y + 0.114f * c.Z;
            // 原版用 Diffuse 表达主色、Ambient 表达暗部；按原比例保留层次
            var oldD = lp.DiffuseColor;
            float scale = oldD.X > 0.01f ? oldD.X : 1f;
            lp.DiffuseColor = new Vector4(c.X, c.Y, c.Z, 1f);
            lp.AmbientColor = new Vector4(c.X * 0.35f, c.Y * 0.35f, c.Z * 0.35f, 1f);
            Console.WriteLine($"  {m.Name,-12} -> ({c.X:F3},{c.Y:F3},{c.Z:F3}) lum={lum:F3} oldDiffuse={oldD.X:F3}");
        }

        var tmp = Path.Combine(SPLIT, "blk1_tint.GFS");
        mp.Save(tmp);
        var saved = File.ReadAllBytes(tmp);
        const int TAIL = 242;
        var tail = new byte[TAIL];
        Array.Copy(origBlk1, origBlk1.Length - TAIL, tail, 0, TAIL);
        var full = new byte[saved.Length + TAIL];
        Array.Copy(saved, full, saved.Length);
        Array.Copy(tail, 0, full, saved.Length, TAIL);
        File.WriteAllBytes(tmp, full);
        Console.WriteLine($"blk1_tint {full.Length} 字节 (原 {origBlk1.Length})");

        var orig = File.ReadAllBytes(SRC);
        var parts = new List<byte[]> { orig.AsSpan(0, Offs[1]).ToArray(), full };
        for (int i = 2; i < Offs.Length; i++)
        {
            int end = i + 1 < Offs.Length ? Offs[i + 1] : orig.Length;
            parts.Add(orig.AsSpan(Offs[i], end - Offs[i]).ToArray());
        }
        var outp = parts.SelectMany(x => x).ToArray();
        File.WriteAllBytes(outPath, outp);
        Console.WriteLine($"写出 {outPath}  {outp.Length} 字节");
    }

    // ------------------------------------------------------------- tintall
    // 明文基线 + blk1/blk4 全部材质染亮绿（纯数值改动，不增删任何对象）
    static void BuildTintAll(string outPath)
    {
        const string DEC = @"D:\ModMaker\_tut\cpkout\BKSK_HERO_CTE.EPL.dec";
        var orig = File.ReadAllBytes(DEC);
        var segs = new (int s, int e)[] { (134347, 286442), (289424, 356750) };
        var outp = (byte[])orig.Clone();
        foreach (var sg in segs)
        {
            var raw = new byte[sg.e - sg.s];
            Array.Copy(orig, sg.s, raw, 0, raw.Length);
            var tmpIn = Path.Combine(SPLIT, "tintall_in.gfs");
            File.WriteAllBytes(tmpIn, raw);
            var mp = Resource.Load<ModelPack>(tmpIn);
            foreach (var kv in mp.Materials)
            {
                var lp = kv.Value.LegacyParameters;
                lp.DiffuseColor = new Vector4(0.05f, 1f, 0.05f, 1f);
                lp.AmbientColor = new Vector4(0.35f, 0.35f, 0.35f, 1f);
            }
            var tmpOut = Path.Combine(SPLIT, "tintall_out.gfs");
            mp.Save(tmpOut);
            var saved = File.ReadAllBytes(tmpOut);
            int pad = raw.Length - saved.Length;
            Console.WriteLine($"  seg {sg.s}: raw={raw.Length} saved={saved.Length} pad={pad} mats={mp.Materials.Count}");
            var full = new byte[raw.Length];
            Array.Copy(saved, 0, full, 0, Math.Min(saved.Length, full.Length));
            if (pad > 0) Array.Copy(raw, raw.Length - pad, full, saved.Length, pad);
            int mism = 0, firstMis = -1;
            for (int i = 0; i < Math.Min(saved.Length, raw.Length); i++)
                if (saved[i] != raw[i]) { mism++; if (firstMis < 0) firstMis = i; }
            Console.WriteLine($"    prefix mismatch={mism} first={firstMis}");
            Array.Copy(full, 0, outp, sg.s, full.Length);
        }
        File.WriteAllBytes(outPath, outp);
        Console.WriteLine($"写出 {outPath} {outp.Length} 字节");
    }

    // --------------------------------------------------------------- verify
    static void Verify(string path)
    {
        var d = File.ReadAllBytes(path);
        var pos = new List<int>();
        for (int i = 0; i + 4 <= d.Length; i++)
            if (d[i] == 0x47 && d[i + 1] == 0x46 && d[i + 2] == 0x53 && d[i + 3] == 0x30) pos.Add(i);
        Console.WriteLine($"GFS0 块 {pos.Count} 个: {string.Join(", ", pos)}   总长 {d.Length}");
        foreach (var p in pos)
        {
            var ver = BitConverter.ToUInt32(d, p + 4);
            Console.WriteLine($"  @{p,7} ver=0x{ver:X8}");
        }
    }

    // ------------------------------------------------------------------ info
    static void Info(string path)
    {
        var mp = Resource.Load<ModelPack>(path);
        Console.WriteLine($"--- {path}");
        Console.WriteLine($"nodes={mp.Model.Nodes.Count()} meshes={mp.Model.Meshes.Count()} mats={mp.Materials.Count} tex={mp.Textures.Count}");
        var ap = mp.AnimationPack;
        Console.WriteLine($"animPack={(ap == null ? "null" : ap.Animations?.Count.ToString() + " anim(s)")} chunk100F8={(mp.ChunkType000100F8 == null ? "null" : "yes")} chunk100F9={(mp.ChunkType000100F9 == null ? "null" : "yes")}");
        if (ap?.Animations != null)
            foreach (var an in ap.Animations)
                Console.WriteLine($"   ANIM {an}");
        var mb = mp.Model.BoundingBox;
        if (mb.HasValue) Console.WriteLine($"root bbox={mb.Value.Min} .. {mb.Value.Max}");
        foreach (var kv in mp.Materials)
        {
            var m = kv.Value;
            Console.WriteLine($"  MAT {m.Name,-16} shader={m.ShaderId,-3} flags=0x{(uint)m.Flags:X8} draw={m.DrawMethod} diff='{m.DiffuseMap?.Name}' norm='{m.NormalMap?.Name}' spec='{m.SpecularMap?.Name}'");
        }
        foreach (var kv in mp.Textures)
            Console.WriteLine($"  TEX {kv.Key} {kv.Value.Format} {kv.Value.Data.Length}");
        foreach (var mesh in mp.Model.Meshes)
        {
            Console.WriteLine($"  MESH v={mesh.Vertices.Length} tri={mesh.Triangles.Length} attr={mesh.VertexAttributeFlags} idxFmt={mesh.TriangleIndexFormat} stride={mesh.Unk_StrideType} f14={mesh.Field14} flags=0x{(uint)mesh.Flags:X8} mat='{mesh.MaterialName}' wt={mesh.Unk_VertexWeight}");
            foreach (var p in typeof(Mesh).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (!p.CanRead) continue;
                object v; try { v = p.GetValue(mesh); } catch { continue; }
                string s;
                if (v == null) s = "null";
                else if (v is System.Collections.ICollection c) s = "len=" + c.Count;
                else s = v.ToString();
                Console.WriteLine($"       .{p.Name} = {s}");
            }
        }
        void W(Node n, int d)
        {
            var extra = "";
            if (n.Meshes != null) extra += $" meshes={n.Meshes.Count()}";
            if (n.Attachments != null && n.Attachments.Count > 0)
                extra += " att=" + string.Join(",", n.Attachments.Select(x => x.GetType().Name));
            Console.WriteLine($"  {new string(' ', d * 2)}NODE '{n.Name}' t={n.Translation} r={n.Rotation} s={n.Scale}{extra}");
            if (n.Children != null) foreach (var c in n.Children) W(c, d + 1);
        }
        W(mp.Model.RootNode, 0);
    }

    // ------------------------------------------------------------------ meta
    static void Meta()
    {
        Console.WriteLine("== MaterialFlags ==");
        foreach (var n in Enum.GetNames(typeof(MaterialFlags)))
            Console.WriteLine($"  0x{(uint)Enum.Parse(typeof(MaterialFlags), n):X8} {n}");
        Console.WriteLine("== ModelPack props ==");
        foreach (var p in typeof(ModelPack).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            Console.WriteLine($"  {p.Name} : {p.PropertyType.Name}");
        Console.WriteLine("== Material props ==");
        foreach (var p in typeof(Material).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            Console.WriteLine($"  {p.Name} : {p.PropertyType.Name}");
    }

    // ----------------------------------------------------------------- dump
    static void Dump(ModelPack mp)
    {
        foreach (var kv in mp.Materials)
        {
            var m = kv.Value;
            Console.WriteLine($"mat {m.Name,-14} shader={m.ShaderId} flags={m.Flags} diffuse='{m.DiffuseMap?.Name}'");
        }
        foreach (var kv in mp.Textures) Console.WriteLine($"tex {kv.Key} {kv.Value.Format} {kv.Value.Data.Length}");
        void W(Node n, int d)
        {
            Console.WriteLine($"{new string(' ', d * 2)}[{n.Name}] meshes={n.Meshes.Count()} t={n.Translation} s={n.Scale}");
            foreach (var c in n.Children) W(c, d + 1);
        }
        W(mp.Model.RootNode, 0);
    }

    // 打印段内的相机节点与相机参数（用来算屏幕投影，校准立绘大小/位置）
    static void CamDump(string gfsPath)
    {
        var mp = Resource.Load<ModelPack>(gfsPath);
        if (mp?.Model == null) { Console.WriteLine("!! 没有模型"); return; }
        void W(Node n, int d)
        {
            string pad = new string(' ', d * 2);
            var wt = n.WorldTransform;
            Console.WriteLine($"{pad}[{n.Name}] t={wt.Translation} scale={wt.Translation.Length():F2}");
            foreach (var at in n.Attachments)
            {
                Console.WriteLine($"{pad}  附件 {at.GetType().Name}");
                if (at is NodeCameraAttachment nca)
                {
                    var cam = nca.Camera;
                    if (cam == null) { Console.WriteLine($"{pad}    (Camera=null)"); continue; }
                    foreach (var pr in cam.GetType().GetProperties())
                    {
                        object v = null; try { v = pr.GetValue(cam); } catch { }
                        if (v == null) continue;
                        string s0 = v.GetType().IsArray ? "array" : v.ToString();
                        Console.WriteLine($"{pad}   {pr.Name,-22} = {s0}");
                    }
                }
            }
            foreach (var c in n.Children) W(c, d + 1);
        }
        W(mp.Model.RootNode, 0);
    }

    static Vector3 V(double[] v) => new((float)v[0], (float)v[1], (float)v[2]);
    static double D(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
    static double[] PI(double[,] C, double[][] def)
    {
        var v = new double[] { 0.31, 0.57, 0.76 };
        for (int it = 0; it < 800; it++)
        {
            var n = new double[3];
            for (int i = 0; i < 3; i++) n[i] = C[i, 0] * v[0] + C[i, 1] * v[1] + C[i, 2] * v[2];
            if (def != null) foreach (var d in def) { var t = D(n, d); for (int i = 0; i < 3; i++) n[i] -= t * d[i]; }
            var len = Math.Sqrt(D(n, n));
            if (len < 1e-12) break;
            for (int i = 0; i < 3; i++) v[i] = n[i] / len;
        }
        return v;
    }
}
