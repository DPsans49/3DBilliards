using UnityEngine;

// 岛体：观景台坐落在岛的临海一角，南侧是断崖，北侧是内陆平台
// 地形是单一网格，沙/岩靠自定义 shader 按坡度与高度混合（texture splatting）
public static class IslandBuilder
{
    public const float PlateauY = -0.8f;

    public const float CenterZ = 24f;       // 岛心相对观景台：往内陆挪，台子落在南侧边缘
    public const float FlatRadius = 26f;    // 平台半径
    public const float RimRadius = 30f;     // 断崖底部半径
    public const float CliffBottomY = -7f;
    public const float SeaFloorY = -9f;

    const int Segments = 160;

    const int RiserCount = 4;
    const float StairWidth = 1.6f;
    const float StairStartZ = 4.1f;
    const float PathHalfWidth = StairWidth * 0.5f;   // 路面和台阶同宽

    // 入口坐标系与世界 0° 对齐(缺口已在 BalustradeBuilder 里整体转到 +Z).
    // 保留这套 local→world 换算, 以后若要把入口整体转角度, 只改这一个常量.
    const float EntranceYaw = 0f;
    static readonly float EntranceCos = Mathf.Cos(EntranceYaw * Mathf.Deg2Rad);
    static readonly float EntranceSin = Mathf.Sin(EntranceYaw * Mathf.Deg2Rad);

    public static void Build(Transform parent)
    {
        var root = SceneUtil.Group("Island", parent);

        var terrainMat = MakeTerrainMaterial();
        var rockMat = ProcTexture.Make(RockTexture(), Vector2.one, 0.06f);

        MeshFactory.MeshObject("IslandTerrain", root, BuildTerrainMesh(), Vector3.zero, terrainMat);

        BuildButtress(root, terrainMat);
        BuildTalus(root);
        BuildEntrance(root);
    }

    static Material MakeTerrainMaterial()
    {
        var shader = Resources.Load<Shader>("Shaders/IslandTerrain");
        if (shader == null) shader = Shader.Find("Custom/IslandTerrain");
        if (shader == null)
        {
            Debug.LogError("找不到 Custom/IslandTerrain");
            return ProcTexture.Flat(new Color(0.7f, 0.65f, 0.55f), 0.1f);
        }

        var m = new Material(shader);
        m.SetTexture("_SandTex", SandTexture());
        m.SetTexture("_RockTex", RockTexture());
        m.SetFloat("_SandScale", 9f);
        m.SetFloat("_RockScale", 5f);

        // 湿沙带跟着实际海面走 (SeaBuilder.Level), 不要和 shader 里的常量各说各话
        m.SetFloat("_SeaLevel", SeaBuilder.Level);
        m.SetFloat("_WetHeight", 1.8f);
        m.SetColor("_DryTint", new Color(1.05f, 1.03f, 0.98f));
        m.SetColor("_WetTint", new Color(0.74f, 0.72f, 0.69f));
        return m;
    }

    static Texture2D SandTexture()
    {
        return ProcTexture.Ground(512,
            new Color(0.86f, 0.81f, 0.70f),
            new Color(0.96f, 0.92f, 0.82f), 6, 4);
    }

    static Texture2D RockTexture()
    {
        return ProcTexture.Ground(512,
            new Color(0.55f, 0.51f, 0.46f),
            new Color(0.78f, 0.74f, 0.68f), 14, 5);
    }

    // ---------------- 地形：一张网格铺到底 ----------------

    static Mesh BuildTerrainMesh()
    {
        var radii = new System.Collections.Generic.List<float>();

        for (float r = 0f; r < FlatRadius; r += r < 8f ? 0.8f : 1.3f) radii.Add(r);

        // 断崖段：7 圈，半径密一点，落差才顺
        for (int i = 0; i <= 7; i++)
            radii.Add(Mathf.Lerp(FlatRadius, RimRadius, i / 7f));

        // 水下坡
        for (float r = RimRadius + 3f; r <= RimRadius + 18f; r += 3f) radii.Add(r);

        int rings = radii.Count;
        var verts = new Vector3[rings * Segments];
        var uvs = new Vector2[verts.Length];
        var tris = new int[(rings - 1) * Segments * 6];

        for (int i = 0; i < rings; i++)
        {
            float r = radii[i];

            for (int j = 0; j < Segments; j++)
            {
                float a = 2f * Mathf.PI * j / Segments;
                float rr = r + CoastWobble(r, a);

                float x = Mathf.Cos(a) * rr;
                float z = CenterZ + Mathf.Sin(a) * rr;

                float h = HeightAt(rr, x, z);

                int idx = i * Segments + j;
                verts[idx] = new Vector3(x, h, z);
                uvs[idx] = new Vector2(x / 8f, z / 8f);
            }
        }

        FillQuads(tris, rings, Segments);
        return MakeMesh("IslandTerrain", verts, uvs, tris);
    }

    static float HeightAt(float r, float x, float z)
    {
        if (r <= FlatRadius)
            return PlateauHeight(x, z, r);

        float h;

        if (r <= RimRadius)
        {
            // 崖壁：前 70% 快速跌落，后面放缓入水
            float t = (r - FlatRadius) / (RimRadius - FlatRadius);
            float drop = t < 0.7f
                ? Mathf.Pow(t / 0.7f, 0.85f) * 0.93f
                : 0.93f + (t - 0.7f) / 0.3f * 0.07f;

            h = Mathf.Lerp(PlateauHeight(x, z, FlatRadius), CliffBottomY, drop);
        }
        else
        {
            h = Mathf.Lerp(CliffBottomY, SeaFloorY,
                           Mathf.Clamp01((r - RimRadius) / 18f));
        }

        // 崖面凹凸
        float n = Mathf.PerlinNoise(Mathf.Cos(Mathf.Atan2(z - CenterZ, x)) * 3.1f + 21f,
                                    h * 0.35f + 4f) - 0.5f;
        return h + n * 0.5f;
    }

    static float CoastWobble(float r, float a)
    {
        float fade = SmoothStep01(FlatRadius - 6f, FlatRadius, r);
        float n = Mathf.PerlinNoise(Mathf.Cos(a) * 2.1f + 9f, Mathf.Sin(a) * 2.1f + 3f) - 0.5f;
        return n * 2.6f * fade;
    }

    static float PlateauHeight(float x, float z, float r)
    {
        float h = PlateauY;

        float flat = 1f - SmoothStep01(FlatRadius - 8f, FlatRadius - 1f, r);

        float roadX = 1f - SmoothStep01(2.2f, 3.4f, Mathf.Abs(LocalX(x, z)));
        float roadZ = SmoothStep01(3.5f, 5.5f, LocalZ(x, z))
                    * (1f - SmoothStep01(20f, 23f, LocalZ(x, z)));
        float road = roadX * roadZ;

        float open = 1f - Mathf.Max(flat, road);

        float noise = (Mathf.PerlinNoise(x * 0.045f + 17f, z * 0.045f + 31f) - 0.5f) * 1.6f
                    + (Mathf.PerlinNoise(x * 0.13f + 5f, z * 0.13f + 9f) - 0.5f) * 0.4f;

        float base_ = h + noise * open;

        // 沙堆积：岩柱根部在背风面堆起一圈沙，越靠岩体越高
        float d = Mathf.Sqrt(x * x + z * z);
        float mound = 0.52f * Mathf.Exp(-Mathf.Pow((d - 5.1f) / 2.0f, 2f));
        float inland = SmoothStep01(-1f, 2f, z);

        return base_ + mound * inland * (1f - road);
    }

    static void FillQuads(int[] tris, int rings, int segments)
    {
        int t = 0;
        for (int i = 0; i < rings - 1; i++)
        {
            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;
                int a0 = i * segments + j;
                int b0 = i * segments + j1;
                int c0 = (i + 1) * segments + j;
                int d0 = (i + 1) * segments + j1;

                tris[t++] = a0; tris[t++] = b0; tris[t++] = c0;
                tris[t++] = b0; tris[t++] = d0; tris[t++] = c0;
            }
        }
    }

    static Mesh MakeMesh(string name, Vector3[] verts, Vector2[] uvs, int[] tris)
    {
        var m = new Mesh();
        m.name = name;
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // 台子底下的岩柱：顶面收在台面以内，往下逐渐变粗并咬进崖壁
    static void BuildButtress(Transform parent, Material mat)
    {
        // 顶面直径 = 台面直径，往下逐渐变粗，和台子连成一整块石体
        var profile = new[]
        {
            new Vector2(4.20f, -0.35f),
            new Vector2(4.25f, -0.90f),
            new Vector2(4.45f, -1.80f),
            new Vector2(4.90f, -3.00f),
            new Vector2(5.50f, -4.50f),
            new Vector2(6.10f, -6.20f),
            new Vector2(6.60f, -7.90f),
            new Vector2(7.00f, -9.20f),
        };

        int seg = 64;
        int rings = profile.Length;

        var verts = new Vector3[rings * seg];
        var uvs = new Vector2[verts.Length];
        var tris = new int[(rings - 1) * seg * 6];

        for (int i = 0; i < rings; i++)
        {
            float y = profile[i].y;
            float baseR = profile[i].x;

            for (int j = 0; j < seg; j++)
            {
                float a = 2f * Mathf.PI * j / seg;

                // 顶圈不加噪声：必须和台面边缘严丝合缝
                float n = i == 0 ? 0f
                    : Mathf.PerlinNoise(Mathf.Cos(a) * 2.7f + 13f, y * 0.4f + 8f) - 0.5f;

                float r = baseR * (1f + n * 0.10f);
                int idx = i * seg + j;

                verts[idx] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                uvs[idx] = new Vector2(Mathf.Cos(a) * r / 5f, y / 5f);
            }
        }

        FillQuads(tris, rings, seg);
        MeshFactory.MeshObject("DeckButtress", parent,
                               MakeMesh("DeckButtress", verts, uvs, tris),
                               Vector3.zero, mat);
    }

    // 给造景用：查询世界坐标处的地面高度
    public static float GroundHeight(float x, float z)
    {
        float rr = Mathf.Sqrt(x * x + (z - CenterZ) * (z - CenterZ));
        return HeightAt(rr, x, z);
    }

    // 把入口坐标系下的点换算到世界坐标（凉亭、装饰都用这个对齐）
    public static Vector3 EntrancePoint(float localX, float localZ)
    {
        float wx = localX * EntranceCos + localZ * EntranceSin;
        float wz = -localX * EntranceSin + localZ * EntranceCos;
        return new Vector3(wx, 0f, wz);
    }

    public static float EntranceYawDeg => EntranceYaw;

    static float LocalX(float x, float z) => x * EntranceCos - z * EntranceSin;
    static float LocalZ(float x, float z) => x * EntranceSin + z * EntranceCos;

    // ---------------- 台阶 + 小路 ----------------

    static void BuildEntrance(Transform parent)
    {
        var frame = SceneUtil.Group("Entrance", parent);
        frame.localRotation = Quaternion.Euler(0f, EntranceYaw, 0f);

        var stepMat = ProcTexture.Flat(new Color(0.72f, 0.69f, 0.63f), 0.12f);
        var curbMat = ProcTexture.Flat(new Color(0.55f, 0.52f, 0.46f), 0.10f);

        // 和观景台用同一套参数：每张贴图 4 块砖、缝宽 0.006，保证缝的粗细一致
        var pathTex = ProcTexture.StoneTiles(256,
            new Color(0.80f, 0.77f, 0.71f),
            new Color(0.30f, 0.28f, 0.25f), 4, 0.005f);
        // 路面宽 1.6 米，4 块砖 × 平铺 0.571 ≈ 每块砖 0.7 米，和台面一致
        var pathMat = ProcTexture.Make(pathTex, Vector2.one * 0.5f, 0.18f);

        float rise = -PlateauY / RiserCount;
        float z = StairStartZ;

        for (int i = 0; i < RiserCount - 1; i++)
        {
            float top = -rise * (i + 1);
            float depth = 0.45f;   // 每级进深都缩短

            SceneUtil.Primitive(PrimitiveType.Cube, "Step" + (i + 1), frame,
                new Vector3(0f, (top + PlateauY) * 0.5f, z + depth * 0.5f),
                new Vector3(StairWidth, top - PlateauY, depth), stepMat);

            z += depth;
        }

        const float pathEnd = 19.5f;
        var path = PathMesh(z, pathEnd, PathHalfWidth, PlateauY + 0.012f);
        MeshFactory.MeshObject("Path", frame, path, Vector3.zero, pathMat);

        float curbLen = pathEnd - z;
        float curbZ = (z + pathEnd) * 0.5f;

        SceneUtil.Primitive(PrimitiveType.Cube, "CurbL", frame,
            new Vector3(-(PathHalfWidth + 0.09f), PlateauY + 0.01f, curbZ),
            new Vector3(0.18f, 0.14f, curbLen), curbMat);

        SceneUtil.Primitive(PrimitiveType.Cube, "CurbR", frame,
            new Vector3(PathHalfWidth + 0.09f, PlateauY + 0.01f, curbZ),
            new Vector3(0.18f, 0.14f, curbLen), curbMat);
    }

    static Mesh PathMesh(float z0, float z1, float halfW, float y)
    {
        var verts = new[]
        {
            new Vector3(-halfW, y, z0),
            new Vector3( halfW, y, z0),
            new Vector3( halfW, y, z1),
            new Vector3(-halfW, y, z1),
        };

        float vLen = (z1 - z0) / (2f * halfW);

        var uvs = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, vLen),
            new Vector2(0f, vLen),
        };

        var tris = new[] { 0, 2, 1, 0, 3, 2 };

        var m = new Mesh();
        m.name = "Path";
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static float SmoothStep01(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    // ---------------- 岩屑坡 ----------------

    // 在岩柱根部撒一圈乱石，打断"岩石直接插进沙子"的那条干净交线
    static void BuildTalus(Transform parent)
    {
        var root = SceneUtil.Group("Talus", parent);

        var mat = ProcTexture.Make(RockTexture(), Vector2.one * 0.6f, 0.05f);
        mat.color = new Color(0.62f, 0.58f, 0.52f);   // 和地形 shader 里的岩石色对齐

        const int count = 26;

        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f) / count;
            float a = Mathf.Lerp(-1.55f, 1.55f, t);       // 只铺朝内陆的一侧

            float h1 = Hash01(i * 3 + 1), h2 = Hash01(i * 7 + 5), h3 = Hash01(i * 13 + 9);

            float s = 0.28f + h2 * 0.55f;                 // 石块尺寸
            // 石块半径约为 0.7*s，离台面的安全距离要把它算进去
            float r = 4.20f + 0.8f * s + h1 * 1.9f;

            float x = Mathf.Sin(a) * r;
            float z = Mathf.Cos(a) * r;

            // 让开台阶和小路的走廊，别卡在路上
            if (Mathf.Abs(LocalX(x, z)) < 2.0f && LocalZ(x, z) > 1.5f) continue;

            // 贴着真实地面放，只埋进去一点，不会浮空
            float rr = Mathf.Sqrt(x * x + (z - CenterZ) * (z - CenterZ));
            float gy = HeightAt(rr, x, z);

            var pos = new Vector3(x, gy + s * 0.15f, z);

            var rock = MeshFactory.MeshObject("Rock_" + i, root,
                RockMesh(i * 37 + 11), pos, mat);

            rock.transform.localRotation = Quaternion.Euler(h3 * 360f, h1 * 360f, h2 * 360f);
            rock.transform.localScale = new Vector3(s, s * (0.55f + h3 * 0.35f), s);
        }
    }

    // 低模乱石：球面顶点按噪声推挤，棱角感来自顶点位移
    public static Mesh RockMesh(int seed)
    {
        const int lon = 9, lat = 6;
        var verts = new Vector3[(lat + 1) * lon];
        var tris = new int[lat * lon * 6];

        for (int i = 0; i <= lat; i++)
        {
            float theta = Mathf.PI * i / lat;
            float sinT = Mathf.Sin(theta), cosT = Mathf.Cos(theta);

            for (int j = 0; j < lon; j++)
            {
                float phi = 2f * Mathf.PI * j / lon;
                var dir = new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));

                float n = Mathf.PerlinNoise(dir.x * 2.1f + seed * 0.37f, dir.z * 2.1f + seed * 0.11f);
                float n2 = Mathf.PerlinNoise(dir.y * 3.3f + seed * 0.23f, dir.x * 3.3f);

                float r = 0.9f + n * 0.35f + n2 * 0.18f;
                verts[i * lon + j] = dir * r * 0.5f;
            }
        }

        int t = 0;
        for (int i = 0; i < lat; i++)
        {
            for (int j = 0; j < lon; j++)
            {
                int j1 = (j + 1) % lon;
                int a = i * lon + j, b = i * lon + j1;
                int c = (i + 1) * lon + j, d = (i + 1) * lon + j1;

                tris[t++] = a; tris[t++] = b; tris[t++] = d;
                tris[t++] = a; tris[t++] = d; tris[t++] = c;
            }
        }

        var m = new Mesh();
        m.name = "Rock";
        m.vertices = verts;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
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
