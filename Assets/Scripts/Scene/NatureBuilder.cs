using UnityEngine;

// 岛上植被与岸线：成簇的低矮灌木 + 沿岸一圈半沉礁石
public static class NatureBuilder
{
    // 和 PropsBuilder.BuildPalms 的 8 个点位一致，灌木要绕开树根
    static readonly Vector2[] PalmSpots =
    {
        new Vector2(-9f, 12f), new Vector2(10f, 15f), new Vector2(-15f, 6f),
        new Vector2(14f, 4f),  new Vector2(-6f, 22f), new Vector2(7f, 25f),
        new Vector2(-18f, 18f), new Vector2(18f, 20f),
    };

    public static void Build(Transform parent)
    {
        var root = SceneUtil.Group("Nature", parent);

        BuildBushes(root);
        BuildShoreRocks(root);
    }

    // ---------------- 灌木 ----------------

    static void BuildBushes(Transform root)
    {
        var leafDark = ProcTexture.Flat(new Color(0.10f, 0.26f, 0.07f), 0.22f);
        var leafMid = ProcTexture.Flat(new Color(0.16f, 0.35f, 0.10f), 0.24f);
        var leafLight = ProcTexture.Flat(new Color(0.22f, 0.43f, 0.14f), 0.26f);
        var leaves = new[] { leafDark, leafMid, leafLight };
        var coreMat = ProcTexture.Flat(new Color(0.07f, 0.15f, 0.05f), 0.10f);

        // 复用棕榈的羽状复叶: 4 个长度档, 各团簇按比例缩放
        Mesh[] fronds =
        {
            PropsBuilder.FrondMesh(0.70f),
            PropsBuilder.FrondMesh(0.90f),
            PropsBuilder.FrondMesh(1.10f),
            PropsBuilder.FrondMesh(1.30f),
        };

        // 手挑的团簇中心：避开小路、凉亭、观景台、棕榈
        Vector2[] centers =
        {
            new Vector2(-13f, 10f), new Vector2(12f, 11f), new Vector2(-7f, 17f),
            new Vector2(8f, 21f),   new Vector2(-19f, 13f), new Vector2(17f, 25f),
            new Vector2(-5.5f, 7f), new Vector2(5.5f, 6f),  new Vector2(19f, 15f),
            new Vector2(-20f, 12f),
        };

        for (int c = 0; c < centers.Length; c++)
        {
            if (!IsOpenGround(centers[c].x, centers[c].y, 1.2f))
                continue;

            float cx = centers[c].x, cz = centers[c].y;
            float cy = IslandBuilder.GroundHeight(cx, cz);

            var cluster = SceneUtil.Group("BushCluster" + c, root);
            cluster.localPosition = new Vector3(cx, cy, cz);
            cluster.localScale = Vector3.one * (0.85f + Hash01(c * 7 + 2) * 0.30f);

            // 中心一团暗色叶基, 把叶柄根部塞住, 免得看起来像一束插在沙里的叶子
            SceneUtil.Primitive(PrimitiveType.Sphere, "BushCore", cluster,
                new Vector3(0f, 0.22f, 0f), new Vector3(0.62f, 0.42f, 0.62f), coreMat);

            // 两层复叶: 外层压低向外铺开, 内层抬高, 形成蕨类灌木的团簇
            for (int layer = 0; layer < 2; layer++)
            {
                int n = layer == 0
                    ? 8 + Mathf.FloorToInt(Hash01(c * 13 + 3) * 3f)   // 8~10 片
                    : 7 + Mathf.FloorToInt(Hash01(c * 19 + 5) * 3f);  // 7~9 片

                for (int f = 0; f < n; f++)
                {
                    float h1 = Hash01(c * 31 + layer * 7 + f * 3 + 1);
                    float h2 = Hash01(c * 37 + layer * 11 + f * 5 + 2);
                    float h3 = Hash01(c * 41 + layer * 13 + f * 7 + 3);

                    float yaw = 360f / n * f + (layer * 180f / n) + (h1 - 0.5f) * 20f;
                    float yawRad = yaw * Mathf.Deg2Rad;

                    // 负的 X 俯仰把叶柄抬起来, 叶尖再靠网格自带的 droop 压下去
                    float pitch = layer == 0 ? -(30f + h2 * 20f) : -(50f + h2 * 22f);
                    float baseR = layer == 0 ? 0.12f : 0.03f;

                    var holder = SceneUtil.Group("Frond", cluster);
                    holder.localPosition = new Vector3(Mathf.Sin(yawRad) * baseR,
                                                       0.08f + layer * 0.10f,
                                                       Mathf.Cos(yawRad) * baseR);
                    holder.localRotation = Quaternion.Euler(pitch, yaw, 0f);
                    holder.localScale = Vector3.one * (0.85f + h3 * 0.30f);

                    int mi = (c * 5 + layer * 3 + f) % fronds.Length;
                    MeshFactory.MeshObject("Leaf", holder, fronds[mi], Vector3.zero,
                                           leaves[(c + f + layer) % leaves.Length]);
                }
            }
        }
    }

    // ---------------- 岸边礁石 ----------------

    static void BuildShoreRocks(Transform root)
    {
        var mat = ProcTexture.Make(ProcTexture.Ground(512,
            new Color(0.55f, 0.51f, 0.46f),
            new Color(0.78f, 0.74f, 0.68f), 14, 5), Vector2.one * 0.6f, 0.05f);
        mat.color = new Color(0.62f, 0.58f, 0.52f);   // 和岛体岩石色对齐

        var rocks = SceneUtil.Group("ShoreRocks", root);

        const int count = 64;

        for (int i = 0; i < count; i++)
        {
            float a = 2f * Mathf.PI * (i + 0.5f) / count
                    + (Hash01(i * 3 + 2) - 0.5f) * 0.16f;

            float aDeg = Mathf.Repeat(a * Mathf.Rad2Deg, 360f);

            // 观景台这一侧岸线已经被台基和岩柱占住，跳过，避免穿插
            if (Mathf.Abs(Mathf.DeltaAngle(aDeg, 270f)) < 52f) continue;

            // 码头那一段也不要放石头, 免得从木板缝里穿出来
            if (Mathf.Abs(Mathf.DeltaAngle(aDeg, PierBuilder.AngleDeg)) < 9f) continue;

            float h1 = Hash01(i * 7 + 3);
            float h2 = Hash01(i * 11 + 5);
            float h3 = Hash01(i * 13 + 9);

            // 岛体轮廓有噪声，按"高度穿过水面"找实际水线，不用固定半径
            float r = WaterlineRadius(a) + (h1 - 0.5f) * 0.55f;
            float x = Mathf.Cos(a) * r;
            float z = IslandBuilder.CenterZ + Mathf.Sin(a) * r;

            float s = 0.45f + h3 * 1.05f;
            if (h1 > 0.86f) s *= 1.5f;   // 少量大礁石

            SpawnRock(rocks, mat, i, x, z, s, h1, h2, h3);

            // 大石头旁边再滚两块小的，避免一块块均匀排队
            int extras = h1 > 0.62f ? 2 : (h1 > 0.28f ? 1 : 0);
            for (int k = 0; k < extras; k++)
            {
                float ea = a + (Hash01(i * 19 + k * 7 + 1) - 0.5f) * 0.10f;
                float er = r + (Hash01(i * 23 + k * 5 + 4) - 0.3f) * 1.1f;
                float ex = Mathf.Cos(ea) * er;
                float ez = IslandBuilder.CenterZ + Mathf.Sin(ea) * er;
                float es = 0.22f + Hash01(i * 29 + k * 3 + 8) * 0.45f;
                SpawnRock(rocks, mat, i * 10 + k, ex, ez, es,
                          Hash01(i * 31 + k), Hash01(i * 37 + k), Hash01(i * 41 + k));
            }
        }
    }

    static void SpawnRock(Transform root, Material mat, int id,
                          float x, float z, float s, float h1, float h2, float h3)
    {
        var rock = MeshFactory.MeshObject("ShoreRock" + id, root,
            IslandBuilder.RockMesh(id * 37 + 11),
            new Vector3(x, SeaBuilder.Level + s * 0.15f, z), mat);

        rock.transform.localRotation = Quaternion.Euler(h1 * 360f, h2 * 360f, h3 * 360f);
        rock.transform.localScale = new Vector3(s, s * (0.55f + h2 * 0.30f),
                                                s * (0.80f + h3 * 0.40f));
    }

    // 沿某个方位角从平台边缘往崖底扫，返回高度穿过海平面的半径
    static float WaterlineRadius(float a)
    {
        float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
        float prevR = IslandBuilder.FlatRadius;
        float prevH = IslandBuilder.GroundHeight(cos * prevR, IslandBuilder.CenterZ + sin * prevR);

        for (float r = prevR + 0.1f; r <= IslandBuilder.RimRadius; r += 0.1f)
        {
            float h = IslandBuilder.GroundHeight(cos * r, IslandBuilder.CenterZ + sin * r);

            if (prevH >= SeaBuilder.Level && h < SeaBuilder.Level)
            {
                float t = (prevH - SeaBuilder.Level) / Mathf.Max(0.0001f, prevH - h);
                return Mathf.Lerp(prevR, r, t) + 0.15f;
            }

            prevR = r;
            prevH = h;
        }

        return 27.2f;
    }

    // 造景占位检查：平台内侧、离开小路/凉亭/观景台/棕榈
    static bool IsOpenGround(float x, float z, float clearance)
    {
        float r = Mathf.Sqrt(x * x + (z - IslandBuilder.CenterZ) * (z - IslandBuilder.CenterZ));
        if (r > IslandBuilder.FlatRadius - 3.5f) return false;   // 离崖边留出余量
        if (r < 4.5f) return false;                              // 岛心/凉亭一带

        if (x * x + z * z < 6.0f * 6.0f) return false;            // 观景台

        // 入口坐标系：|localX| 是离小路中线的横向距离
        float yaw = IslandBuilder.EntranceYawDeg * Mathf.Deg2Rad;
        float cos = Mathf.Cos(yaw), sin = Mathf.Sin(yaw);
        float lx = x * cos - z * sin;
        float lz = x * sin + z * cos;

        if (Mathf.Abs(lx) < 3.6f + clearance && lz > 2.5f && lz < 24.0f) return false;

        // 凉亭台基
        Vector3 pav = IslandBuilder.EntrancePoint(0f, 21.5f);
        float pdx = x - pav.x, pdz = z - pav.z;
        if (pdx * pdx + pdz * pdz < (4.5f + clearance) * (4.5f + clearance)) return false;

        // 棕榈树根
        for (int i = 0; i < PalmSpots.Length; i++)
        {
            float dx = x - PalmSpots[i].x, dz = z - PalmSpots[i].y;
            if (dx * dx + dz * dz < (2.2f + clearance) * (2.2f + clearance)) return false;
        }

        return true;
    }

    static float Hash01(int n)
    {
        uint h = (uint)(n * 2654435761u);
        h ^= h >> 15;
        h *= 2246822519u;
        h ^= h >> 13;
        return (h & 0xFFFFFF) / 16777215f;
    }
}
