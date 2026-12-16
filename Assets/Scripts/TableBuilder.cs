using System.Collections.Generic;
using UnityEngine;

// 专门放数据的类

public static class TableLayout
{
    // 台面 长宽 厚度
    public const float PlayLength = 2.54f;
    // public const float PlayLength = 18f; // 测试
    public const float PlayWidth = 1.27f;
    public const float BedThickness = 0.03f;

    // 台面的四边墙
    public const float CushionThick = 0.05f; // 库边厚度
    public const float CushionHeight = 0.048f; // 库边高度
    public const float RailWidth = 0.05f; // 外层木框宽度
    public const float RailTop = 0.05f; // 木框顶面高度
    public const float PocketMouthHalf = 0.06f; // 袋口开口半径
    public const float PocketRadius = 0.07f; // 袋口半径
    public const float PocketJaw = 0.0075f; // 库边端头从袋口再退开一点防止顶进去

    // 六个袋口的坐标(中心)
    public static readonly Vector3[] Pockets =
    {
        new Vector3(-PlayLength * 0.5f, 0f, -PlayWidth * 0.5f),
        new Vector3(-PlayLength * 0.5f, 0f,  PlayWidth * 0.5f),
        new Vector3( PlayLength * 0.5f, 0f, -PlayWidth * 0.5f),
        new Vector3( PlayLength * 0.5f, 0f,  PlayWidth * 0.5f),
        new Vector3(0f, 0f, -PlayWidth * 0.5f),
        new Vector3(0f, 0f,  PlayWidth * 0.5f),
    };

    // 球的数据
    public const float BallRadius = 0.028575f; // 半径
    // 球心能到达的最大 x/z（台面半长/半宽减球半径）；运动、瞄准预测和 AI 共用
    public static float MaxBallX => PlayLength * 0.5f - BallRadius;
    public static float MaxBallZ => PlayWidth * 0.5f - BallRadius;
    public const float TableTopY = 0.75f; // 台面在房间里的高度（地板 y=0）
    public static float SurfaceY => TableTopY + BallRadius; // 球心所在的世界高度
    // 台球术语? 两个用来摆球的点
    public static Vector3 HeadSpot => new Vector3(-PlayLength * 0.25f, BallRadius, 0f);
    public static Vector3 FootSpot => new Vector3(PlayLength * 0.25f, BallRadius, 0f);

    // 15 颗球的球心 顶球在 FootSpot
    public static Vector3[] RackPositions()
    {
        float d = BallRadius * 2f + 0.0005f; // 球心间距
        float rowStep = d * Mathf.Sqrt(3f) * 0.5f; // d * sqrt(3) / 2 小三角形的高

        var list = new Vector3[15];
        int top = 0;
        for (int row = 0; row < 5; row++)
        {
            for (int k = 0; k <= row; k++)
            {
                list[top++] = new Vector3(
                    FootSpot.x + row * rowStep,
                    BallRadius,
                    (k - row * 0.5f) * d);
            }
        }
        return list;
    }

    // RackPositions 的对应下标
    public static readonly int[] RackOrder =
    {
        1,
        9, 2,
        10, 8, 3,
        11, 4, 12, 5,
        6, 13, 7, 14, 15,
    };
}

public class TableBuilder : MonoBehaviour
{
    // 上颜色和纹理
    [Header("颜色")]
    // 桌面的各种颜色
    public Color clothColor = new Color(0.05f, 0.33f, 0.17f);
    // public Color woodColor = new Color(0.26f, 0.14f, 0.07f);
    // 明暗木纹
    public Color woodDark = new Color(0.17f, 0.08f, 0.04f);
    public Color woodLight = new Color(0.40f, 0.22f, 0.10f);
    // 袋口颜色
    public Color pocketColor = new Color(0.02f, 0.02f, 0.02f);

    [Header("球")]
    public Color cueColor = new Color(0.95f, 0.95f, 0.92f); // 底色都是白色
    // 每个球的材质
    Material[] _ballMats;
    static readonly Color[] BallColors =
   {
        new Color(0.95f, 0.95f, 0.92f), // 0 白
        new Color(0.98f, 0.82f, 0.05f), // 1 黄
        new Color(0.05f, 0.17f, 0.75f), // 2 蓝
        new Color(0.80f, 0.06f, 0.06f), // 3 红
        new Color(0.38f, 0.06f, 0.55f), // 4 紫
        new Color(0.95f, 0.42f, 0.02f), // 5 橙
        new Color(0.05f, 0.42f, 0.13f), // 6 绿
        new Color(0.45f, 0.05f, 0.10f), // 7 栗 原来官方说法叫这个?
        new Color(0.03f, 0.03f, 0.03f), // 8 黑
        new Color(1.00f, 0.90f, 0.35f), // 9
        new Color(0.40f, 0.55f, 0.95f), // 10
        new Color(0.95f, 0.45f, 0.45f), // 11
        new Color(0.65f, 0.45f, 0.85f), // 12
        new Color(1.00f, 0.70f, 0.40f), // 13
        new Color(0.45f, 0.80f, 0.50f), // 14
        new Color(0.80f, 0.40f, 0.45f), // 15
    };

    // 供 UI 读取球号对应的颜色 (只读, 不改球桌逻辑)
    public static Color BallColor(int number)
    {
        return BallColors[Mathf.Clamp(number, 0, BallColors.Length - 1)];
    }

    // 号码图集是 4x4: 返回该球号格子的左下角 UV 和大小 (3D 球和 HUD 共用)
    public static Vector4 BallNumberCell(int number)
    {
        int idx = Mathf.Clamp(number - 1, 0, 15);
        int col = idx % 4;
        int row = idx / 4;
        return new Vector4(col * 0.25f, (3 - row) * 0.25f, 0.25f, 0.25f);
    }

    // 球的 shader
    Shader _ballShader;
    // 球的号码
    Texture2D _numberAtlas;

    [Header("程序化纹理")]
    public int woodTextureSize = 512;

    // 一张台布贴图在台面上覆盖多少米。UV 按米制生成，避免内置 Cube 的 0..1 UV 被拉伸
    const float ClothTile = 0.30f;

    Material _cloth, _cushion, _wood, _pocket;
    Texture2D _clothAlbedoTex, _clothNormalTex;
    Texture2D _woodTex;
    Transform _tableRoot;

    // 自建球体网格: 经度方向首尾共用顶点, 所以没有接缝
    static Mesh _ballMesh;
    static Mesh BallMesh()
    {
        if (_ballMesh != null) return _ballMesh;

        const int lon = 48; // 经度分段
        const int lat = 24; // 纬度分段
        const float R = 0.5f; // 内置球也是半径 0.5

        var verts = new Vector3[(lat + 1) * lon];
        var normals = new Vector3[verts.Length];

        for (int i = 0; i <= lat; i++)
        {
            float theta = Mathf.PI * i / lat; // 0(北极) -> PI(南极)
            float sinT = Mathf.Sin(theta);
            float cosT = Mathf.Cos(theta);

            for (int j = 0; j < lon; j++)
            {
                float phi = 2f * Mathf.PI * j / lon; // 经度
                var dir = new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));

                int idx = i * lon + j;
                verts[idx] = dir * R;
                normals[idx] = dir;   // 精确球面法线
            }
        }

        var tris = new List<int>(lat * lon * 6);

        for (int i = 0; i < lat; i++)
        {
            for (int j = 0; j < lon; j++)
            {
                int j1 = (j + 1) % lon;// 关键: 绕回去共用顶点, 不复制

                int a = i * lon + j;
                int b = i * lon + j1;
                int c = (i + 1) * lon + j;
                int d = (i + 1) * lon + j1;

                tris.Add(a); tris.Add(b); tris.Add(d); // 每个四边形 -> 斜切成两个三角形
                tris.Add(a); tris.Add(d); tris.Add(c);
            }
        }

        _ballMesh = new Mesh();
        _ballMesh.name = "BilliardBall";
        _ballMesh.vertices = verts;
        _ballMesh.normals = normals;
        _ballMesh.triangles = tris.ToArray();
        _ballMesh.RecalculateBounds();

        return _ballMesh;
    }

    void Start()
    {
        // 先搭房间，再放桌子
        SceneBuilder.Build();

        // 创建纹理
        if (!BuildMaterials())
            return;

        // 桌子整体挂在 TableTopY 高度上, 局部坐标 0 就是台面
        _tableRoot = SceneUtil.Group("Table", transform);
        _tableRoot.localPosition = new Vector3(0f, TableLayout.TableTopY, 0f);

        SpawnCube("Bed",
            new Vector3(0f, -TableLayout.BedThickness * 0.5f, 0f),
            new Vector3(TableLayout.PlayLength, TableLayout.BedThickness, TableLayout.PlayWidth),
            _cloth);

        BuildClothBed(); // 带米制 UV 的台面布面，盖在 Bed Cube 顶面上
        BuildCushions(); // 库边
        BuildRails(); // 木框
        BuildPockets(); // 袋口
        BuildTableFrame(); // 桌腿、裙板、横撑
        BuildBalls(); // 球
    }

    // 造纹理
    bool BuildMaterials()
    {
        //标准阴影?
        var shader = Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("找不到 Standard shader");
            enabled = false; // 报错
            return false;
        }

        // 台布：程序化织纹 albedo + 法线，只在这里生成一次
        ProcTexture.Cloth(512, clothColor, 0.75f, out _clothAlbedoTex, out _clothNormalTex);
        _cloth = SceneUtil.Standard(Color.white, 0.16f);
        _cloth.mainTexture = _clothAlbedoTex;
        _cloth.SetTexture("_BumpMap", _clothNormalTex);
        _cloth.SetFloat("_BumpScale", 0.45f);
        _cloth.EnableKeyword("_NORMALMAP"); // 运行时改材质不会自动打开法线变体

        // 库边和台面用同一块台布；库边网格的米制 UV 在 CushionSegment 里生成
        _cushion = _cloth;
        _pocket = SceneUtil.Standard(pocketColor, 0.02f);

        // 木头
        _woodTex = GenerateWoodTexture(woodTextureSize);
        // 木头底变成白色
        _wood = SceneUtil.Standard(Color.white, 0.25f);
        _wood.mainTexture = _woodTex;

        // 球
        // shader
        // 放在 Resources 里，打包后也能被加载（Shader.Find 只找被引用的 shader）
        _ballShader = Resources.Load<Shader>("Shaders/BilliardBall");
        if (_ballShader == null) _ballShader = Shader.Find("Custom/BilliardBall");

        if (_ballShader == null)
        {
            Debug.LogError("找不到 Custom/BilliardBall");
            enabled = false;
            return false;
        }

        _numberAtlas = Resources.Load<Texture2D>("images/Balls/BallNumbers-1");
        // if (_numberAtlas == null) Debug.LogError("找不到号码图集 images/Balls/BallNumbers-1");

        _ballMats = new Material[BallColors.Length]; // 这里用颜色长度 因为有个白球
        for (int i = 0; i < BallColors.Length; i++)
        {
            // _ballMats[i] = NewMaterial(shader, BallColors[i], 0.9f); // 纯色
            _ballMats[i] = MakeBallMaterial(i);
        }

        return true;
    }

    // 球的纹理(带shader)
    Material MakeBallMaterial(int number)
    {
        var m = new Material(_ballShader);

        float width;
        if (number == 0) width = 0f; // 白球: 整颗白
        else if (number <= 8) width = 1f; // 全色 1-7 和黑: 整颗主色
        else width = 0.55f;  // 花色 9-15: 中间一条

        m.SetColor("_Color", BallColors[number]);
        m.SetColor("_White", new Color(0.95f, 0.95f, 0.93f));
        m.SetFloat("_StripeWidth", width); // 带宽(
        m.SetColor("_DotColor", new Color(0.75f, 0.08f, 0.08f));
        m.SetFloat("_DotSize", 0.975f);
        m.SetFloat("_DotStrength", number == 0 ? 1f : 0f);
        m.SetFloat("_Glossiness", 0.9f);
        m.SetFloat("_Metallic", 0f);

        // 多搞了个16号球(
        if (number >= 1 && number <= 16 && _numberAtlas != null)
        {
            m.SetTexture("_NumberTex", _numberAtlas);
            m.SetVector("_NumberCell", BallNumberCell(number));
            m.SetFloat("_NumberStrength", 1f);
        }
        else // 白球
        {
            m.SetFloat("_NumberStrength", 0f);
        }

        return m;
    }

    // 逐像素生成纹理
    Texture2D GenerateWoodTexture(int size)
    {
        // 512 * 512
        // mipChain 优化 远端降低精度
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp; // 边缘不重复
        tex.filterMode = FilterMode.Trilinear; // 三线性过滤
        tex.anisoLevel = 4;
        // 像素
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                // 低频噪声 年轮弯曲
                float warp = Mathf.PerlinNoise(u * 5f, v * 3f) - 0.5f;
                // 年轮 近似正弦
                float rings = Mathf.Sin((v * 6f + warp * 1.8f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                // 高频噪声
                float fiber = Mathf.PerlinNoise(u * 90f, v * 9f) - 0.5f;
                // 最终单点纹理
                float t = Mathf.Clamp01(rings * 0.82f + 0.10f + fiber * 0.18f);
                pixels[y * size + x] = Color.Lerp(woodDark, woodLight, t);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(true);
        return tex;
    }

    // 内置 Cube 的顶面 UV 只有 0..1，2.54×1.27 的台面直接铺贴图会明显拉伸。
    // 所以在 Bed 顶面上方 1mm 盖一张只有顶面的网格，UV 按米制生成；Bed 保留作侧面和裙边。
    void BuildClothBed()
    {
        float hx = TableLayout.PlayLength * 0.5f;
        float hz = TableLayout.PlayWidth * 0.5f;
        float u = TableLayout.PlayLength / ClothTile;
        float v = TableLayout.PlayWidth / ClothTile;
        const float lift = 0.001f;

        var mesh = new Mesh();
        mesh.name = "ClothBed";
        mesh.vertices = new[]
        {
            new Vector3(-hx, lift, -hz),
            new Vector3( hx, lift, -hz),
            new Vector3( hx, lift,  hz),
            new Vector3(-hx, lift,  hz),
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(u, 0f),
            new Vector2(u, v),
            new Vector2(0f, v),
        };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        // 从上往下看是顺时针，法线朝上；顺序反了会被背面剔除
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateTangents(); // 法线贴图需要切线
        mesh.RecalculateBounds();

        MeshFactory.MeshObject("ClothBed", _tableRoot, mesh, Vector3.zero, _cloth);
    }

    // 生cube
    GameObject SpawnCube(string name, Vector3 pos, Vector3 size, Material mat)
    {
        return SceneUtil.Primitive(PrimitiveType.Cube, name, _tableRoot, pos, size, mat);
    }

    // 生圆柱体
    GameObject SpawnCylinder(string name, Vector3 pos, Vector3 size, Material mat)
    {
        return SceneUtil.Primitive(PrimitiveType.Cylinder, name, _tableRoot, pos, size, _pocket);
    }

    // 生球体
    // GameObject SpawnSphere(string name, Vector3 pos, Vector3 size, Material mat)
    // {
    //     return Spawn(PrimitiveType.Sphere, name, pos, size, mat);
    // }

    // 特殊生球函数
    BallMotion SpawnBall(int number, Vector3 pos, float d)
    {
        var go = SceneUtil.Primitive(PrimitiveType.Sphere, "Ball_" + number.ToString("00"),
              _tableRoot, pos, Vector3.one * d, _ballMats[number]);

        go.GetComponent<MeshFilter>().sharedMesh = BallMesh();
        var motion = go.AddComponent<BallMotion>(); // 挂上组件
        motion.number = number;
        return motion;
    }


    // 库边：一圈矩形边框，被 6 个袋口圆柱切掉。
    // 每段库边的两端都落在袋口圆心上，所以端头不再是平齐的长方体，
    // 而是被圆柱切出来的圆弧袋口壁（越靠外沿退得越多）。
    void BuildCushions()
    {
        float h = TableLayout.CushionHeight;
        float c = TableLayout.CushionThick;
        float r = TableLayout.PocketRadius;        // 和袋口捕获半径一致
        float xi = TableLayout.PlayLength * 0.5f;
        float zi = TableLayout.PlayWidth * 0.5f;

        // 长边每侧被中袋切成两段，每段两端都是袋口
        CushionSegment("Cushion_LongN_A", -xi, 0f, true, 1f, h, c, r, xi, zi);
        CushionSegment("Cushion_LongN_B", 0f, xi, true, 1f, h, c, r, xi, zi);
        CushionSegment("Cushion_LongS_A", -xi, 0f, true, -1f, h, c, r, xi, zi);
        CushionSegment("Cushion_LongS_B", 0f, xi, true, -1f, h, c, r, xi, zi);

        // 短边两端都是角袋
        CushionSegment("Cushion_EndE", -zi, zi, false, 1f, h, c, r, xi, zi);
        CushionSegment("Cushion_EndW", -zi, zi, false, -1f, h, c, r, xi, zi);
    }

    // s 是沿库边的方向, t 是从比赛区边线往外的厚度方向 (0..c)
    void CushionSegment(string name, float s0, float s1, bool alongX, float side,
                        float h, float c, float r, float xi, float zi)
    {
        Vector3 P(float s, float t, float y)
        {
            return alongX
                ? new Vector3(s, y, side * (zi + t))
                : new Vector3(side * (xi + t), y, s);
        }

        // P 对 (s,t) 的切向映射, 用来给立面法线定向
        Vector3 D(float ds, float dt)
        {
            return alongX
                ? new Vector3(ds, 0f, side * dt)
                : new Vector3(side * dt, 0f, ds);
        }

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        const int steps = 10;
        float xOuter = Mathf.Sqrt(Mathf.Max(r * r - c * c, 0.0001f));

        // 顶面: t 从内沿到外沿, 每一行的 s 范围被两端袋口圆弧收窄
        for (int i = 0; i < steps; i++)
        {
            float t0 = c * i / steps;
            float t1 = c * (i + 1) / steps;
            float x0 = Mathf.Sqrt(Mathf.Max(r * r - t0 * t0, 0.0001f));
            float x1 = Mathf.Sqrt(Mathf.Max(r * r - t1 * t1, 0.0001f));

            AddCushionQuad(verts, uvs, tris,
                P(s0 + x0, t0, h), P(s1 - x0, t0, h),
                P(s1 - x1, t1, h), P(s0 + x1, t1, h),
                Vector3.up);
        }

        // 内侧立面 (朝比赛区)
        AddCushionQuad(verts, uvs, tris,
            P(s0 + r, 0f, 0f), P(s1 - r, 0f, 0f),
            P(s1 - r, 0f, h), P(s0 + r, 0f, h),
            D(0f, -1f));

        // 外侧立面 (朝木框)
        AddCushionQuad(verts, uvs, tris,
            P(s0 + xOuter, c, 0f), P(s1 - xOuter, c, 0f),
            P(s1 - xOuter, c, h), P(s0 + xOuter, c, h),
            D(0f, 1f));

        // 两端袋口壁: 圆柱面留在库边上的那一段, 法线朝袋口中心
        for (int i = 0; i < steps; i++)
        {
            float t0 = c * i / steps;
            float t1 = c * (i + 1) / steps;
            float x0 = Mathf.Sqrt(Mathf.Max(r * r - t0 * t0, 0.0001f));
            float x1 = Mathf.Sqrt(Mathf.Max(r * r - t1 * t1, 0.0001f));
            float tm = (t0 + t1) * 0.5f;
            float xm = Mathf.Sqrt(Mathf.Max(r * r - tm * tm, 0.0001f));

            AddCushionQuad(verts, uvs, tris,
                P(s0 + x0, t0, 0f), P(s0 + x0, t0, h),
                P(s0 + x1, t1, h), P(s0 + x1, t1, 0f),
                D(-xm, -tm).normalized);

            AddCushionQuad(verts, uvs, tris,
                P(s1 - x0, t0, 0f), P(s1 - x0, t0, h),
                P(s1 - x1, t1, h), P(s1 - x1, t1, 0f),
                D(xm, -tm).normalized);
        }

        var mesh = new Mesh();
        mesh.name = name;
        mesh.vertices = verts.ToArray();
        mesh.uv = uvs.ToArray();
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateTangents(); // 法线贴图需要切线
        mesh.RecalculateBounds();

        MeshFactory.MeshObject(name, _tableRoot, mesh, Vector3.zero, _cushion);
    }

    // 加一个四边形, 并按 desired 方向修正绕序
    static void AddCushionQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
                               Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 desired)
    {
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        uvs.Add(ClothUV(a, desired));
        uvs.Add(ClothUV(b, desired));
        uvs.Add(ClothUV(c, desired));
        uvs.Add(ClothUV(d, desired));

        Vector3 n = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(n, desired) >= 0f)
        {
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
        else
        {
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
            tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
        }
    }

    // 库边没有现成 UV：按面的主要朝向做米制平面映射，和台面用同一个贴图尺寸
    static Vector2 ClothUV(Vector3 p, Vector3 normal)
    {
        if (Mathf.Abs(normal.y) > 0.5f)
            return new Vector2(p.x, p.z) / ClothTile;   // 顶面：沿台面 x/z
        if (Mathf.Abs(normal.x) > Mathf.Abs(normal.z))
            return new Vector2(p.z, p.y) / ClothTile;   // 端面：沿 z/y
        return new Vector2(p.x, p.y) / ClothTile;       // 长边立面：沿 x/y
    }

    // 生木框
    void BuildRails()
    {
        // 木框
        float w = TableLayout.RailWidth;
        float c = TableLayout.CushionThick;

        // 最外面一圈的长宽
        float outerX = TableLayout.PlayLength + 2f * (c + w);
        float outerZ = TableLayout.PlayWidth + 2f * (c + w);

        // 高度
        float h = TableLayout.RailTop + TableLayout.BedThickness;
        float y = (TableLayout.RailTop - TableLayout.BedThickness) * 0.5f;

        // 长木框
        SpawnCube("Rail_LongA",
            new Vector3(0f, y, outerZ * 0.5f - w * 0.5f),
            new Vector3(outerX, h, w),
            _wood);
        SpawnCube("Rail_LongB",
            new Vector3(0f, y, -(outerZ * 0.5f - w * 0.5f)),
            new Vector3(outerX, h, w),
            _wood);

        // 内圈的宽
        float between = TableLayout.PlayWidth + 2f * c;
        // 长边的横坐标
        float ex = TableLayout.PlayLength * 0.5f + c + w * 0.5f;
        SpawnCube("Rail_EndA",
            new Vector3(-ex, y, 0f),
            new Vector3(w, h, between),
            _wood);
        SpawnCube("Rail_EndB",
            new Vector3(ex, y, 0f),
            new Vector3(w, h, between),
            _wood);
    }

    // 圆柱桌腿 + 裙板：局部坐标 0 是台面，地面在 -TableTopY
    void BuildTableFrame()
    {
        float halfX = 1.27f + 0.05f + 0.09f; // 外框半宽 = 台面一半 + 库边 + 木框
        float halfZ = 0.635f + 0.05f + 0.09f;

        float floorY = -TableLayout.TableTopY;
        float legTop = -0.03f;

        float lx = halfX - 0.16f;
        float lz = halfZ - 0.16f;

        // 桌腿：车成上粗下细的圆台，带脚盘和柱头线脚
        var legProfile = new[]
        {
            new Vector2(0.001f, floorY),
            new Vector2(0.115f, floorY),
            new Vector2(0.115f, floorY + 0.035f),
            new Vector2(0.095f, floorY + 0.070f),
            new Vector2(0.078f, floorY + 0.130f),
            new Vector2(0.072f, floorY + 0.220f),
            new Vector2(0.080f, floorY + 0.400f),
            new Vector2(0.092f, floorY + 0.580f),
            new Vector2(0.100f, floorY + 0.640f),
            new Vector2(0.108f, floorY + 0.665f),
            new Vector2(0.108f, floorY + 0.700f),
            new Vector2(0.001f, legTop),
        };
        var legMesh = MeshFactory.Lathe(legProfile, 24, false);

        for (int i = 0; i < 4; i++)
        {
            float x = (i == 0 || i == 3) ? -lx : lx;
            float z = (i < 2) ? -lz : lz;

            MeshFactory.MeshObject("Leg_" + i, _tableRoot, legMesh,
                new Vector3(x, 0f, z), _wood);
        }

        // 裙板：台面下沿一圈
        SpawnCube("Apron",
            new Vector3(0f, -0.10f, 0f),
            new Vector3(halfX * 2f, 0.14f, halfZ * 2f),
            _wood);
    }

    void BuildPockets()
    {
        float d = TableLayout.PocketRadius * 2f;

        // 每个袋口坐标
        for (int i = 0; i < TableLayout.Pockets.Length; i++)
        {
            var p = TableLayout.Pockets[i];
            // 柱体 这种写法合法 C# 也挺像python的(
            SpawnCylinder("Pocket_" + i,
                new Vector3(p.x, 0.0015f, p.z),
                new Vector3(d, 0.0015f, d),
                _pocket);
        }
    }

    void BuildBalls()
    {
        float d = TableLayout.BallRadius * 2f;

        var cue = SpawnBall(0, TableLayout.HeadSpot, d); // 白球

        // cue.velocity = new Vector2(1.6f, 0.9f); // 白球初速度
        // cue.velocity = new Vector2(1.6f, 0f); // 白球初速度
        // cue.velocity = new Vector2(-0.6f, 0.6f); // 白球初速度
        cue.velocity = Vector2.zero; // 白球初速度
        // cue.angularVelocity = new Vector3(0f, 0f, 45f); // 缩杆
        // cue.angularVelocity = new Vector3(45f, 0f, 0f); // 加塞
        cue.angularVelocity = Vector3.zero;

        var rack = TableLayout.RackPositions();
        for (int i = 0; i < rack.Length; i++)
            SpawnBall(TableLayout.RackOrder[i], rack[i], d);
    }
}

