using UnityEngine;

// 岛背面的木码头：从平台内侧起步，跨过岸线伸进海里；T 形平台 + 立柱 + 栏杆 + 系缆桩
public static class PierBuilder
{
    public const float AngleDeg = 75f;      // 绕岛心的方位角: 90=正北, 75=北偏东
    const float StartRadius = 22.0f;        // 起点在平台内侧, 给岸上留一小段
    const float MainLength = 10.8f;         // 主栈桥长度
    const float PlatformDepth = 3.0f;       // 尽头平台进深
    const float MainWidth = 2.4f;
    const float PlatformWidth = 4.0f;

    public static void Build(Transform parent)
    {
        float a = AngleDeg * Mathf.Deg2Rad;
        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));      // 由岛心指向码头
        Vector3 start = new Vector3(0f, 0f, IslandBuilder.CenterZ) + dir * StartRadius;
        float yaw = 90f - AngleDeg;

        var root = SceneUtil.Group("Pier", parent);
        root.localPosition = new Vector3(start.x, 0f, start.z);
        root.localRotation = Quaternion.Euler(0f, yaw, 0f);

        // 甲板高度: 贴着岸上沙面, 但保证离海面至少有 1m 净空
        float gy = IslandBuilder.GroundHeight(start.x, start.z);
        float deckY = Mathf.Max(gy + 0.20f, SeaBuilder.Level + 1.0f);

        var woodTex = ProcTexture.Ground(256,
            new Color(0.28f, 0.18f, 0.10f),
            new Color(0.46f, 0.32f, 0.19f), 24, 3);

        var wood = ProcTexture.Make(woodTex, new Vector2(1f, 2f), 0.18f);
        var plankA = new Material(wood);
        plankA.color = Color.white;
        var plankB = new Material(wood);
        plankB.color = new Color(0.86f, 0.82f, 0.76f);

        var beamMat = ProcTexture.Flat(new Color(0.24f, 0.15f, 0.08f), 0.10f);
        var railMat = ProcTexture.Flat(new Color(0.36f, 0.24f, 0.13f), 0.16f);
        var ironMat = ProcTexture.Flat(new Color(0.15f, 0.15f, 0.15f), 0.35f);

        // 主栈桥：一块块横板，留缝，交替深浅
        int i = 0;
        for (float z = 0f; z < MainLength; z += 0.32f)
        {
            SceneUtil.Primitive(PrimitiveType.Cube, "Plank" + i, root,
                new Vector3(0f, deckY, z + 0.14f),
                new Vector3(MainWidth, 0.06f, 0.27f), (i % 2 == 0) ? plankA : plankB);
            i++;
        }

        // 尽头加宽的 T 形平台
        for (float z = MainLength; z < MainLength + PlatformDepth; z += 0.32f)
        {
            SceneUtil.Primitive(PrimitiveType.Cube, "DeckPlank" + i, root,
                new Vector3(0f, deckY, z + 0.14f),
                new Vector3(PlatformWidth, 0.06f, 0.27f), (i % 2 == 0) ? plankA : plankB);
            i++;
        }

        // 龙骨
        SceneUtil.Primitive(PrimitiveType.Cube, "BeamL", root,
            new Vector3(-0.85f, deckY - 0.10f, MainLength * 0.5f),
            new Vector3(0.14f, 0.12f, MainLength), beamMat);
        SceneUtil.Primitive(PrimitiveType.Cube, "BeamR", root,
            new Vector3(0.85f, deckY - 0.10f, MainLength * 0.5f),
            new Vector3(0.14f, 0.12f, MainLength), beamMat);
        SceneUtil.Primitive(PrimitiveType.Cube, "DeckBeamL", root,
            new Vector3(-1.6f, deckY - 0.10f, MainLength + PlatformDepth * 0.5f),
            new Vector3(0.14f, 0.12f, PlatformDepth), beamMat);
        SceneUtil.Primitive(PrimitiveType.Cube, "DeckBeamR", root,
            new Vector3(1.6f, deckY - 0.10f, MainLength + PlatformDepth * 0.5f),
            new Vector3(0.14f, 0.12f, PlatformDepth), beamMat);

        // 立柱: 从甲板打到地面/海底
        float[] postZ = { 0.7f, 3.1f, 5.5f, 7.9f, 10.3f };
        for (int k = 0; k < postZ.Length; k++)
        {
            Post(root, start, dir, -1.05f, postZ[k], deckY, beamMat);
            Post(root, start, dir, 1.05f, postZ[k], deckY, beamMat);
        }

        Post(root, start, dir, -1.70f, MainLength + 0.35f, deckY, beamMat);
        Post(root, start, dir, 1.70f, MainLength + 0.35f, deckY, beamMat);
        Post(root, start, dir, -1.70f, MainLength + PlatformDepth - 0.35f, deckY, beamMat);
        Post(root, start, dir, 1.70f, MainLength + PlatformDepth - 0.35f, deckY, beamMat);

        // 栏杆: 主栈桥两侧 + 平台两侧, 尽头留开口上下船
        Railing(root, deckY, MainLength, 1.15f, 0f, railMat);
        Railing(root, deckY, MainLength, -1.15f, 0f, railMat);
        Railing(root, deckY, PlatformDepth, 1.95f, MainLength, railMat);
        Railing(root, deckY, PlatformDepth, -1.95f, MainLength, railMat);

        // T 字口: 窄栏杆到宽栏杆之间补一段横向扶手, 让转角连起来
        for (int s = -1; s <= 1; s += 2)
        {
            SceneUtil.Primitive(PrimitiveType.Cube, "JointTop", root,
                new Vector3(s * 1.55f, deckY + 0.90f, MainLength),
                new Vector3(0.84f, 0.07f, 0.08f), railMat);
            SceneUtil.Primitive(PrimitiveType.Cube, "JointMid", root,
                new Vector3(s * 1.55f, deckY + 0.468f, MainLength),
                new Vector3(0.84f, 0.06f, 0.06f), railMat);
        }

        // 系缆桩: 车成圆截面, 有底盘、收颈和圆头
        var bollardMesh = MeshFactory.Lathe(new[]
        {
            new Vector2(0.001f, 0.00f),
            new Vector2(0.200f, 0.00f),
            new Vector2(0.200f, 0.045f),
            new Vector2(0.135f, 0.080f),
            new Vector2(0.110f, 0.140f),
            new Vector2(0.105f, 0.380f),
            new Vector2(0.135f, 0.430f),
            new Vector2(0.115f, 0.480f),
            new Vector2(0.085f, 0.500f),
            new Vector2(0.001f, 0.520f),
        }, 20, false);

        Bollard(root, bollardMesh, deckY, -1.65f, MainLength + PlatformDepth - 0.40f, ironMat);
        Bollard(root, bollardMesh, deckY, 1.65f, MainLength + PlatformDepth - 0.40f, ironMat);

        // 上岸的一级踏步
        SceneUtil.Primitive(PrimitiveType.Cube, "Step", root,
            new Vector3(0f, deckY - 0.10f, -0.32f),
            new Vector3(1.8f, 0.12f, 0.60f), plankB);
    }

    // 立柱: 底部落到地面/海底, 顶部接甲板
    static void Post(Transform root, Vector3 start, Vector3 dir,
                     float lx, float lz, float deckY, Material mat)
    {
        Vector3 right = new Vector3(dir.z, 0f, -dir.x);
        Vector3 world = start + dir * lz + right * lx;

        float ground = IslandBuilder.GroundHeight(world.x, world.z) - 0.25f;
        float h = Mathf.Max(0.45f, deckY - ground);

        SceneUtil.Primitive(PrimitiveType.Cylinder, "Post", root,
            new Vector3(lx, ground + h * 0.5f, lz),
            new Vector3(0.18f, h * 0.5f, 0.18f), mat);
    }

    static void Railing(Transform root, float deckY, float length, float x, float z0, Material mat)
    {
        const float postH = 0.90f;

        for (float z = z0 + 0.15f; z <= z0 + length - 0.1f; z += 2.2f)
        {
            SceneUtil.Primitive(PrimitiveType.Cube, "RailPost", root,
                new Vector3(x, deckY + postH * 0.5f, z),
                new Vector3(0.07f, postH, 0.07f), mat);
        }

        // 每段两端都补一根立柱, 转角处才有支撑
        SceneUtil.Primitive(PrimitiveType.Cube, "RailPostA", root,
            new Vector3(x, deckY + postH * 0.5f, z0 + 0.04f),
            new Vector3(0.07f, postH, 0.07f), mat);
        SceneUtil.Primitive(PrimitiveType.Cube, "RailPostB", root,
            new Vector3(x, deckY + postH * 0.5f, z0 + length - 0.04f),
            new Vector3(0.07f, postH, 0.07f), mat);

        SceneUtil.Primitive(PrimitiveType.Cube, "TopRail", root,
            new Vector3(x, deckY + postH, z0 + length * 0.5f),
            new Vector3(0.08f, 0.07f, length), mat);
        SceneUtil.Primitive(PrimitiveType.Cube, "MidRail", root,
            new Vector3(x, deckY + postH * 0.52f, z0 + length * 0.5f),
            new Vector3(0.06f, 0.06f, length), mat);
    }

    static void Bollard(Transform root, Mesh mesh, float deckY, float x, float z, Material mat)
    {
        MeshFactory.MeshObject("Bollard", root, mesh, new Vector3(x, deckY, z), mat);
    }
}
