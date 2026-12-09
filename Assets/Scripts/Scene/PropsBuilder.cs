using System.Collections.Generic;
using UnityEngine;

// 岛上造景：棕榈（羽状复叶）、路灯
public static class PropsBuilder
{
    // 8 盏路灯里的真实点光源, TimeOfDay 在夜里统一控制强度
    public static readonly List<Light> LampLights = new List<Light>();

    public static void Build(Transform parent)
    {
        var root = SceneUtil.Group("Props", parent);

        BuildPalms(root);
        BuildLamps(root);
    }

    // ---------------- 棕榈 ----------------

    static void BuildPalms(Transform root)
    {
        var trunkMat = ProcTexture.Make(ProcTexture.Ground(256,
            new Color(0.26f, 0.21f, 0.15f),
            new Color(0.40f, 0.33f, 0.23f), 10, 3), Vector2.one, 0.06f);

        var leafMat = ProcTexture.Flat(new Color(0.20f, 0.40f, 0.16f), 0.30f);
        var leafMat2 = ProcTexture.Flat(new Color(0.26f, 0.47f, 0.20f), 0.28f);
        var nutMat = ProcTexture.Flat(new Color(0.23f, 0.17f, 0.09f), 0.25f);

        Vector2[] spots =
        {
            new Vector2(-9f, 12f), new Vector2(10f, 15f), new Vector2(-15f, 6f),
            new Vector2(14f, 4f),  new Vector2(-6f, 22f), new Vector2(7f, 25f),
            new Vector2(-18f, 18f), new Vector2(18f, 20f),
        };

        for (int i = 0; i < spots.Length; i++)
        {
            float h1 = Hash01(i * 7 + 3);
            float h2 = Hash01(i * 11 + 5);

            float x = spots[i].x;
            float z = spots[i].y;
            float y = IslandBuilder.GroundHeight(x, z);

            float height = 4.6f + h1 * 2.4f;
            float bend = 0.10f + h2 * 0.14f;

            var palm = SceneUtil.Group("Palm" + i, root);
            palm.localPosition = new Vector3(x, y, z);
            palm.localRotation = Quaternion.Euler(0f, h1 * 360f, 0f);

            BuildTrunk(palm, height, bend, trunkMat);

            Vector3 crown = new Vector3(bend * height, height, 0f);   // 和树干顶端的偏移一致

            BuildCrown(palm, crown, 2.0f + h2 * 0.7f, leafMat, leafMat2, nutMat);
        }
    }

    // 树干：一条弯曲的锥形管，带环状棱
    static void BuildTrunk(Transform palm, float height, float bend, Material mat)
    {
        const int rings = 12;
        const int seg = 10;

        var verts = new Vector3[rings * seg];
        var uvs = new Vector2[verts.Length];
        var tris = new int[(rings - 1) * seg * 6];

        for (int i = 0; i < rings; i++)
        {
            float t = (float)i / (rings - 1);

            // 弯曲：下直上弯
            float ox = bend * height * t * t;
            float oy = height * t;

            float r = Mathf.Lerp(0.21f, 0.105f, t);
            r *= 1f + 0.06f * Mathf.Sin(t * 26f);      // 树干上的环状起伏

            for (int j = 0; j < seg; j++)
            {
                float a = 2f * Mathf.PI * j / seg;
                int idx = i * seg + j;

                verts[idx] = new Vector3(ox + Mathf.Cos(a) * r, oy, Mathf.Sin(a) * r);
                uvs[idx] = new Vector2((float)j / seg, t * 4f);
            }
        }

        int ti = 0;
        for (int i = 0; i < rings - 1; i++)
        {
            for (int j = 0; j < seg; j++)
            {
                int j1 = (j + 1) % seg;
                int a0 = i * seg + j, b0 = i * seg + j1;
                int c0 = (i + 1) * seg + j, d0 = (i + 1) * seg + j1;

                tris[ti++] = a0; tris[ti++] = d0; tris[ti++] = b0;
                tris[ti++] = a0; tris[ti++] = c0; tris[ti++] = d0;
            }
        }

        var m = new Mesh();
        m.name = "PalmTrunk";
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();

        MeshFactory.MeshObject("Trunk", palm, m, Vector3.zero, mat);
    }

    static void BuildCrown(Transform palm, Vector3 crownPos, float frondLen,
                           Material leafA, Material leafB, Material nutMat)
    {
        var crown = SceneUtil.Group("Crown", palm);
        crown.localPosition = crownPos;

        // 叶基：包住树干顶端的一团老叶柄，让树干和树冠不是"插"在一起
        var coreMat = ProcTexture.Flat(new Color(0.33f, 0.29f, 0.17f), 0.12f);
        SceneUtil.Primitive(PrimitiveType.Sphere, "CrownCore", crown,
            new Vector3(0f, -0.10f, 0f), new Vector3(0.50f, 0.46f, 0.50f), coreMat);

        const int fronds = 12;

        for (int f = 0; f < fronds; f++)
        {
            float yaw = 360f / fronds * f + (f % 2) * 8f;
            float pitch = f >= 10 ? -58f - (f - 10) * 16f   // 最底下两片压下来盖接缝
                                     : -12f - (f % 3) * 14f;

            var holder = SceneUtil.Group("Frond" + f, crown);
            holder.localRotation = Quaternion.Euler(pitch, yaw, 0f);

            var mesh = FrondMesh(frondLen * (0.85f + 0.3f * (f % 3) / 2f));
            MeshFactory.MeshObject("Leaf", holder, mesh, Vector3.zero,
                                   f % 2 == 0 ? leafA : leafB);
        }

        // 椰子：紧贴叶基底部垂下来，每颗带一截短果柄，看起来是"挂"上去的
        for (int ci = 0; ci < 4; ci++)
        {
            float a = ci * 1.7f + 0.4f;
            float r = 0.16f + (ci % 2) * 0.05f;

            var nutPos = new Vector3(Mathf.Cos(a) * r, -0.27f - (ci % 2) * 0.04f, Mathf.Sin(a) * r);

            var nut = SceneUtil.Primitive(PrimitiveType.Sphere, "Coconut", crown, nutPos,
                Vector3.one * (0.13f + (ci % 2) * 0.015f), nutMat);

            // 果柄：从叶基中心连到椰子顶部
            // 果柄：沿"叶基中心 → 椰子中心"的连线，两端各取到表面，才不会脱开
            var coreCenter = new Vector3(0f, -0.10f, 0f);
            float coreR = 0.23f;
            float nutR = 0.5f * nut.transform.localScale.x;

            Vector3 dirC = (nutPos - coreCenter).normalized;
            Vector3 stemFrom = coreCenter + dirC * (coreR * 0.75f);
            Vector3 stemTo = nutPos - dirC * (nutR * 0.9f);

            Vector3 dir = stemTo - stemFrom;
            SceneUtil.Primitive(PrimitiveType.Cylinder, "Stem", crown,
                (stemFrom + stemTo) * 0.5f,
                Quaternion.FromToRotation(Vector3.up, dir.normalized),
                new Vector3(0.035f, dir.magnitude * 0.5f, 0.035f), coreMat);
        }
    }

    // 羽状复叶：中轴 + 两侧成排的叶片；正反面用各自独立的顶点，避免法线抵消
    // 灌木也复用它, 所以公开
    public static Mesh FrondMesh(float length)
    {
        const int samples = 18;
        const float droop = 0.55f;

        var verts = new System.Collections.Generic.List<Vector3>();
        var tris = new System.Collections.Generic.List<int>();

        Vector3 Rachis(float t) => new Vector3(0f, -droop * t * t, length * t);

        Vector3 prevL = Vector3.zero, prevR = Vector3.zero;
        bool hasPrev = false;

        for (int i = 0; i < samples; i++)
        {
            float t = 0.02f + 0.98f * i / (samples - 1);

            Vector3 p = Rachis(t);
            Vector3 tangent = (Rachis(Mathf.Min(1f, t + 0.01f)) -
                               Rachis(Mathf.Max(0f, t - 0.01f))).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;

            // 中轴：一条细带，把两侧叶片连成一片
            Vector3 curL = p + side * 0.035f;
            Vector3 curR = p - side * 0.035f;

            if (hasPrev)
            {
                AddTri(verts, tris, prevL, prevR, curR);
                AddTri(verts, tris, prevL, curR, curL);
            }

            prevL = curL;
            prevR = curR;
            hasPrev = true;

            // 叶片长度：中段最长，两端收短
            float leafLen = length * 0.44f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.02f));
            leafLen = Mathf.Max(leafLen, 0.08f);

            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 dir = (side * s + tangent * 0.5f + Vector3.down * 0.45f).normalized;
                Vector3 wid = Vector3.Cross(dir, Vector3.up).normalized * 0.05f;

                // 一片叶子拆成三个三角形：根部 → 中部 → 尖端，整体是细长柳叶形
                Vector3 b0 = p + wid;
                Vector3 b1 = p - wid;
                Vector3 m0 = p + dir * (leafLen * 0.5f) + wid * 0.75f;
                Vector3 m1 = p + dir * (leafLen * 0.5f) - wid * 0.75f;
                Vector3 tip = p + dir * leafLen + Vector3.down * (leafLen * 0.18f);

                AddTri(verts, tris, b0, b1, m1);
                AddTri(verts, tris, b0, m1, m0);
                AddTri(verts, tris, m0, m1, tip);
            }
        }

        var m = new Mesh();
        m.name = "Frond";
        m.vertices = verts.ToArray();
        m.triangles = tris.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // 每个三角形都用自己的三个顶点，正反面各加一次，法线不会互相抵消
    static void AddTri(System.Collections.Generic.List<Vector3> verts,
                       System.Collections.Generic.List<int> tris,
                       Vector3 a, Vector3 b, Vector3 c)
    {
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c);
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);

        i = verts.Count;
        verts.Add(a); verts.Add(c); verts.Add(b);
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
    }
    // ---------------- 路灯 ----------------

    static void BuildLamps(Transform root)
    {
        LampLights.Clear();

        var metalMat = ProcTexture.Flat(new Color(0.16f, 0.17f, 0.18f), 0.55f);

        var glassMat = SceneUtil.Standard(new Color(1f, 0.95f, 0.82f), 0.9f);
        glassMat.EnableKeyword("_EMISSION");
        glassMat.SetColor("_EmissionColor", new Color(1f, 0.88f, 0.66f) * 2.2f);

        // 灯柱剖面：底盘 → 收颈 → 柱身 → 柱头
        var postProfile = new[]
        {
            new Vector2(0.001f, 0.00f),
            new Vector2(0.26f, 0.00f),
            new Vector2(0.26f, 0.10f),
            new Vector2(0.13f, 0.16f),
            new Vector2(0.090f, 0.26f),
            new Vector2(0.070f, 1.05f),
            new Vector2(0.080f, 1.40f),
            new Vector2(0.115f, 1.48f),
            new Vector2(0.115f, 1.56f),
            new Vector2(0.070f, 1.60f),
            new Vector2(0.001f, 1.61f),
        };

        var postMesh = MeshFactory.Lathe(postProfile, 14, false);

        float[] zs = { 7.5f, 11f, 14.5f, 18f };
        float[] xs = { -1.6f, 1.6f };

        for (int i = 0; i < zs.Length; i++)
        {
            for (int s = 0; s < xs.Length; s++)
            {
                float x = xs[s];
                float z = zs[i];

                // 路灯和小路用同一套入口坐标
                Vector3 p = IslandBuilder.EntrancePoint(x, z);
                float y = IslandBuilder.GroundHeight(p.x, p.z);

                var lamp = SceneUtil.Group("Lamp", root);
                lamp.localPosition = new Vector3(p.x, y, p.z);

                MeshFactory.MeshObject("Post", lamp, postMesh, Vector3.zero, metalMat);

                BuildLantern(lamp, 1.61f, metalMat, glassMat);

                // 灯笼里的真实点光: 只在夜里亮(强度由 TimeOfDay 控制), 不投影
                var lightGo = new GameObject("LampLight");
                lightGo.transform.SetParent(lamp, false);
                lightGo.transform.localPosition = new Vector3(0f, 1.80f, 0f);

                var lampLight = lightGo.AddComponent<Light>();
                lampLight.type = LightType.Point;
                lampLight.color = new Color(1f, 0.86f, 0.66f);
                lampLight.range = 9f;
                lampLight.intensity = 0f;
                lampLight.shadows = LightShadows.None;

                LampLights.Add(lampLight);
            }
        }

        // 观景台入口的两根端柱: 放同样的灯体(不要灯柱), 朝台面补光
        AddEntranceLantern("Post_GapA", 1.18f, metalMat, glassMat);
        AddEntranceLantern("Post_GapB", 1.18f, metalMat, glassMat);

        // 入口正对面 (270°/-Z) 的常规立柱: 同样补一盏, 照台面 -Z 侧
        AddEntranceLantern("Post_72", 1.18f, metalMat, glassMat);
    }

    // 在已有的端柱顶上放一个路灯灯体 + 点光, 不加灯柱
    static void AddEntranceLantern(string postName, float baseY,
                                   Material metalMat, Material glassMat)
    {
        var go = GameObject.Find(postName);
        if (go == null) return;

        var post = go.transform;
        BuildLantern(post, baseY, metalMat, glassMat);

        var lightGo = new GameObject("LampLight");
        lightGo.transform.SetParent(post, false);
        lightGo.transform.localPosition = new Vector3(0f, baseY + 0.20f, 0f);

        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.86f, 0.66f);
        l.range = 9f;
        l.intensity = 0f;
        l.shadows = LightShadows.None;

        LampLights.Add(l);
    }

    // 六角灯笼：玻璃灯身 + 六根斜撑 + 屋顶 + 顶饰
    static void BuildLantern(Transform lamp, float baseY, Material metalMat, Material glassMat)
    {
        var body = SceneUtil.Group("Lantern", lamp);
        body.localPosition = new Vector3(0f, baseY, 0f);

        const int sides = 6;
        const float rBottom = 0.15f;
        const float rTop = 0.25f;
        const float bodyH = 0.36f;

        // 玻璃：六棱台
        var glassProfile = new[]
        {
            new Vector2(0.001f, 0.00f),
            new Vector2(rBottom, 0.00f),
            new Vector2(rTop, bodyH),
        };
        var glassMesh = MeshFactory.Lathe(glassProfile, sides, false);
        MeshFactory.MeshObject("Glass", body, glassMesh, Vector3.zero, glassMat);

        // 灯笼底座：金属托板，把玻璃和黑色柱头连起来
        SceneUtil.Primitive(PrimitiveType.Cylinder, "Seat", body,
            new Vector3(0f, -0.022f, 0f),
            new Vector3(rBottom * 2.15f, 0.022f, rBottom * 2.15f), metalMat);

        // 六根斜撑：从底部六角连到顶部六角
        for (int i = 0; i < sides; i++)
        {
            float a = 2f * Mathf.PI * i / sides;
            var p0 = new Vector3(Mathf.Cos(a) * rBottom, 0f, Mathf.Sin(a) * rBottom);
            var p1 = new Vector3(Mathf.Cos(a) * rTop, bodyH, Mathf.Sin(a) * rTop);

            var dir = p1 - p0;

            SceneUtil.Primitive(PrimitiveType.Cylinder, "Rib", body,
                (p0 + p1) * 0.5f,
                Quaternion.FromToRotation(Vector3.up, dir.normalized),
                new Vector3(0.034f, dir.magnitude * 0.5f, 0.034f), metalMat); // 加粗一下柱子
        }

        // 屋顶：外沿略大于灯身，收成小尖
        var roofProfile = new[]
        {
            new Vector2(0.001f, bodyH),          // 屋顶底面：挡住仰视时的天空
            new Vector2(rTop + 0.035f, bodyH),
            new Vector2(rTop + 0.035f, bodyH + 0.035f),
            new Vector2(rTop * 0.55f, bodyH + 0.13f),
            new Vector2(0.055f, bodyH + 0.20f),
            new Vector2(0.030f, bodyH + 0.22f),
        };
        var roofMesh = MeshFactory.Lathe(roofProfile, sides, false);
        MeshFactory.MeshObject("Roof", body, roofMesh, Vector3.zero, metalMat);

        // 顶饰：小球 + 细尖
        SceneUtil.Primitive(PrimitiveType.Sphere, "FinialBall", body,
            new Vector3(0f, bodyH + 0.25f, 0f), Vector3.one * 0.075f, metalMat);

        SceneUtil.Primitive(PrimitiveType.Cylinder, "FinialSpike", body,
            new Vector3(0f, bodyH + 0.33f, 0f), new Vector3(0.012f, 0.05f, 0.012f), metalMat);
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
