using UnityEngine;

// 小路尽头的六柱凉亭：石台 + 车木柱 + 檐环 + 穹顶
public static class PavilionBuilder
{
    const float Radius = 3.0f;        // 台基半径
    const float ColumnR = 2.45f;      // 柱子所在圆半径
    const float ColumnH = 2.7f;       // 柱高
    const int Columns = 6;

    public static void Build(Transform parent)
    {
        // 沿入口方向摆：小路尽头再往里 2 米，朝向和路一致
        Vector3 spot = IslandBuilder.EntrancePoint(0f, 21.5f);
        float gy = IslandBuilder.GroundHeight(spot.x, spot.z);

        var root = SceneUtil.Group("Pavilion", parent);
        root.localPosition = new Vector3(spot.x, gy, spot.z);
        root.localRotation = Quaternion.Euler(0f, IslandBuilder.EntranceYawDeg, 0f);

        // 地砖材质（和观景台同一套参数）
        var tileMat = ProcTexture.Make(ProcTexture.StoneTiles(256,
            new Color(0.80f, 0.77f, 0.71f),
            new Color(0.30f, 0.28f, 0.25f), 4, 0.006f), Vector2.one * 2f, 0.2f);

        // 压边和侧壁用纯色石材，不再贴地砖
        var plainMat = ProcTexture.Flat(new Color(0.74f, 0.71f, 0.65f), 0.15f);

        var whiteMat = ProcTexture.Flat(new Color(0.90f, 0.89f, 0.86f), 0.28f);
        var roofMat = ProcTexture.Flat(new Color(0.42f, 0.30f, 0.24f), 0.35f);

        BuildPlatform(root, tileMat, plainMat);
        BuildColumns(root, whiteMat);
        BuildRoof(root, whiteMat, roofMat);
    }

    static void BuildPlatform(Transform root, Material tileMat, Material plainMat)
    {
        // 顶面：铺砖，缩进 14 厘米，让压边露出来
        var top = MeshFactory.Disc(Radius - 0.14f, 64, true);
        MeshFactory.MeshObject("BaseTop", root, top, new Vector3(0f, 0.32f, 0f), tileMat);

        // 压边：台面边缘一圈纯色
        var ring = MeshFactory.Annulus(Radius - 0.16f, Radius, 64, true);
        MeshFactory.MeshObject("BaseRim", root, ring, new Vector3(0f, 0.315f, 0f), plainMat);

        // 侧壁：纯色石材
        var side = MeshFactory.Tube(Radius, 0f, 0.32f, 64);
        MeshFactory.MeshObject("BaseSide", root, side, Vector3.zero, plainMat);
    }

    static void BuildColumns(Transform root, Material mat)
    {
        var profile = new[]
        {
            new Vector2(0.001f, 0.32f),
            new Vector2(0.20f, 0.32f),
            new Vector2(0.20f, 0.40f),
            new Vector2(0.15f, 0.46f),
            new Vector2(0.115f, 0.60f),
            new Vector2(0.105f, ColumnH - 0.30f),
            new Vector2(0.125f, ColumnH - 0.22f),
            new Vector2(0.175f, ColumnH - 0.14f),
            new Vector2(0.175f, ColumnH - 0.05f),
            new Vector2(0.115f, ColumnH),
            new Vector2(0.001f, ColumnH),
        };

        var mesh = MeshFactory.Lathe(profile, 16, false);

        for (int i = 0; i < Columns; i++)
        {
            float a = 2f * Mathf.PI * i / Columns;
            var pos = new Vector3(Mathf.Cos(a) * ColumnR, 0f, Mathf.Sin(a) * ColumnR);
            MeshFactory.MeshObject("Column" + i, root, mesh, pos, mat);
        }

        // 柱间的矮栏（只做内侧一圈坐凳，不做扶手）
        var seatProfile = new[]
        {
            new Vector2(ColumnR - 0.30f, 0.32f),
            new Vector2(ColumnR - 0.30f, 0.70f),
            new Vector2(ColumnR - 0.05f, 0.70f),
            new Vector2(ColumnR - 0.05f, 0.32f),
        };
        var seat = MeshFactory.LatheArc(seatProfile, 48,
            0f, Mathf.PI * 2f);
        MeshFactory.MeshObject("Bench", root, seat, Vector3.zero, mat);
    }

    static void BuildRoof(Transform root, Material beamMat, Material roofMat)
    {
        // 檐环
        var beam = MeshFactory.Lathe(new[]
        {
            new Vector2(2.30f, ColumnH),
            new Vector2(2.30f, ColumnH + 0.22f),
            new Vector2(2.72f, ColumnH + 0.22f),
            new Vector2(2.72f, ColumnH),
        }, 48, true);
        MeshFactory.MeshObject("Beam", root, beam, Vector3.zero, beamMat);

        // 穹顶：从檐环外沿收成小尖
        var dome = new System.Collections.Generic.List<Vector2>();
        dome.Add(new Vector2(2.78f, ColumnH + 0.23f));

        const int rings = 10;
        for (int i = 1; i <= rings; i++)
        {
            float t = (float)i / rings;
            float r = 2.78f * Mathf.Cos(t * Mathf.PI * 0.5f);
            float y = ColumnH + 0.23f + 1.35f * Mathf.Sin(t * Mathf.PI * 0.5f);
            dome.Add(new Vector2(Mathf.Max(r, 0.02f), y));
        }

        var domeMesh = MeshFactory.Lathe(dome.ToArray(), 48, false);
        MeshFactory.MeshObject("Dome", root, domeMesh, Vector3.zero, roofMat);

        // 内凹的穹顶内表面：从檐口向上收到顶点，法线朝亭子内部
        var inner = new[]
        {
            new Vector2(2.55f, ColumnH + 0.245f),
            new Vector2(2.20f, ColumnH + 0.62f),
            new Vector2(1.60f, ColumnH + 1.05f),
            new Vector2(0.85f, ColumnH + 1.30f),
            new Vector2(0.02f, ColumnH + 1.38f),
        };
        System.Array.Reverse(inner);

        var innerMesh = MeshFactory.Lathe(inner, 48, false);
        MeshFactory.OrientToward(innerMesh, new Vector3(0f, 0.9f, 0f));
        MeshFactory.MeshObject("DomeInner", root, innerMesh, Vector3.zero, roofMat);

        // 内外表面在檐口之间补一圈，避免露出缝隙
        var rim = MeshFactory.Annulus(2.55f, 2.78f, 48, false);   // 朝下，从亭内抬头能看到
        MeshFactory.MeshObject("DomeRim", root, rim, new Vector3(0f, ColumnH + 0.24f, 0f), roofMat);

        // 穹顶剖面收到 r=0.02 就停了(再往中心会让旋转体顶点退化),
        // 所以正顶上留了一个 2cm 的孔. 从亭内抬头会直接看到天空, 这里补两块圆盘封住.
        // 圆盘比孔大、并且比顶点高 1mm, 边缘会被穹顶本身挡掉, 只露出中心那一小块.
        MeshFactory.MeshObject("DomeCapInner", root,
            MeshFactory.Disc(0.12f, 24, false),                 // 法线朝下, 亭内看得到
            new Vector3(0f, ColumnH + 1.381f, 0f), roofMat);

        MeshFactory.MeshObject("DomeCapOuter", root,
            MeshFactory.Disc(0.08f, 20, true),                  // 法线朝上, 封外顶
            new Vector3(0f, ColumnH + 1.581f, 0f), roofMat);

        // 顶饰
        SceneUtil.Primitive(PrimitiveType.Sphere, "Finial", root,
            new Vector3(0f, ColumnH + 1.65f, 0f), Vector3.one * 0.22f, beamMat);
    }
}
