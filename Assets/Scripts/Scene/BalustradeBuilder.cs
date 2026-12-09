using UnityEngine;

// 白色瓶式栏杆：台座圈 + 瓶形栏杆 + 弧形扶手 + 立柱
// 全部按"槽位"排放：整圈 96 格，每 8 格立一根柱，其余格放瓶栏，
// 入口占 7 格。这样任何位置的间距都严格一致。
public static class BalustradeBuilder
{
    const float CenterR = DeckBuilder.Radius - 0.30f;   // 栏杆中心线半径

    const int Slots = 96;                 // 整圈槽位数
    const int PostEvery = 8;              // 每几格一根柱
    const int GapSlotA = 20;              // 入口起始槽位
    const int GapSlotB = 28;              // 8 格缺口, 中心正好 24 槽 = 90° (+Z)

    const float PlinthH = 0.14f;    // 台座高度
    const float RailBottom = 0.92f; // 扶手底面
    const float RailTop = 1.06f;    // 扶手顶面

    static float SlotAngle => Mathf.PI * 2f / Slots;

    // 入口缺口的方向与宽度：台阶要跟这个对齐，不要两边各算一套
    public static float EntranceAngle => (GapSlotA + GapSlotB) * 0.5f * SlotAngle;
    public static float EntranceWidth => (GapSlotB - GapSlotA) * SlotAngle * CenterR;

    public static void Build(Transform parent)
    {
        // 缺口 8 格, 中心在 24 槽 = 90°, 整圈不用转:
        // 这样入口正对 +Z, 而 72 槽的常规立柱正好落在 270° (x=0) 的中央地砖缝上.
        var root = SceneUtil.Group("Balustrade", parent);

        var mat = ProcTexture.Flat(new Color(0.92f, 0.91f, 0.88f), 0.35f);

        BuildPlinth(root, mat);
        BuildRail(root, mat);
        BuildBalusters(root, mat);
        BuildPosts(root, mat);
    }

    // 扶手/台座的起始角与跨度：从入口的 B 端绕过整圈回到 A 端
    static void ArcRange(out float start, out float span)
    {
        start = GapSlotB * SlotAngle;
        span = Mathf.PI * 2f - (GapSlotB - GapSlotA) * SlotAngle;
    }

    static void BuildPlinth(Transform root, Material mat)
    {
        float ri = CenterR - 0.16f;
        float ro = CenterR + 0.16f;

        var profile = new[]
        {
            new Vector2(ri, 0f),
            new Vector2(ri, PlinthH),
            new Vector2(ro, PlinthH),
            new Vector2(ro, 0f),
        };

        ArcRange(out float a0, out float span);
        var mesh = MeshFactory.LatheArc(profile, Slots, a0, span);
        MeshFactory.MeshObject("Plinth", root, mesh, Vector3.zero, mat);
    }

    static void BuildRail(Transform root, Material mat)
    {
        float ri = CenterR - 0.11f;
        float ro = CenterR + 0.11f;

        var profile = new[]
        {
            new Vector2(ri, RailBottom),
            new Vector2(ri, RailTop),
            new Vector2(ro, RailTop),
            new Vector2(ro, RailBottom),
        };

        ArcRange(out float a0, out float span);
        var mesh = MeshFactory.LatheArc(profile, Slots, a0, span);
        MeshFactory.MeshObject("Handrail", root, mesh, Vector3.zero, mat);
    }

    static bool InGap(int slot) => slot >= GapSlotA && slot <= GapSlotB;

    static void BuildBalusters(Transform root, Material mat)
    {
        var profile = new[]
        {
            new Vector2(0.001f, PlinthH),
            new Vector2(0.062f, PlinthH + 0.02f),
            new Vector2(0.050f, PlinthH + 0.08f),
            new Vector2(0.026f, PlinthH + 0.16f),
            new Vector2(0.040f, PlinthH + 0.28f),
            new Vector2(0.058f, PlinthH + 0.40f),
            new Vector2(0.052f, PlinthH + 0.52f),
            new Vector2(0.032f, PlinthH + 0.64f),
            new Vector2(0.026f, PlinthH + 0.68f),
            new Vector2(0.044f, PlinthH + 0.72f),
            new Vector2(0.058f, PlinthH + 0.76f),
            new Vector2(0.058f, RailBottom - 0.01f),
            new Vector2(0.001f, RailBottom),
        };

        var mesh = MeshFactory.Lathe(profile, 14, false);

        for (int i = 0; i < Slots; i++)
        {
            if (InGap(i) || i % PostEvery == 0) continue;

            float a = i * SlotAngle;
            var pos = new Vector3(Mathf.Cos(a) * CenterR, 0f, Mathf.Sin(a) * CenterR);
            MeshFactory.MeshObject("Baluster_" + i, root, mesh, pos, mat);
        }
    }

    static void BuildPosts(Transform root, Material mat)
    {
        float h = RailTop + 0.12f;

        var profile = new[]
        {
            new Vector2(0.001f, 0f),
            new Vector2(0.155f, 0f),
            new Vector2(0.155f, 0.05f),
            new Vector2(0.115f, 0.09f),
            new Vector2(0.085f, 0.14f),
            new Vector2(0.072f, 0.30f),
            new Vector2(0.066f, 0.55f),
            new Vector2(0.072f, 0.80f),
            new Vector2(0.085f, 0.88f),
            new Vector2(0.120f, 0.94f),
            new Vector2(0.150f, 1.00f),
            new Vector2(0.150f, h - 0.06f),
            new Vector2(0.100f, h - 0.02f),
            new Vector2(0.001f, h),
        };

        var mesh = MeshFactory.Lathe(profile, 20, false);

        // 常规立柱：每 PostEvery 格一根，跳过入口
        for (int i = 0; i < Slots; i += PostEvery)
        {
            if (InGap(i)) continue;
            SpawnPost(root, i * SlotAngle, mesh, mat, "Post_" + i);
        }

        // 入口两端加粗端柱，正好堵住扶手/台座的切口
        SpawnPost(root, GapSlotA * SlotAngle, mesh, mat, "Post_GapA", 1.15f);
        SpawnPost(root, GapSlotB * SlotAngle, mesh, mat, "Post_GapB", 1.15f);
    }

    static void SpawnPost(Transform root, float angle, Mesh mesh, Material mat,
                          string name, float scale = 1f)
    {
        var pos = new Vector3(Mathf.Cos(angle) * CenterR, 0f, Mathf.Sin(angle) * CenterR);
        var go = MeshFactory.MeshObject(name, root, mesh, pos, mat);
        go.transform.localScale = Vector3.one * scale;
    }
}
