using UnityEngine;

// 圆形观景台：铺砖台面 + 台沿 + 石砌基座
public static class DeckBuilder
{
    public const float Radius = 4.2f;            // 观景台半径
    public const float Thickness = 0.35f;        // 台面厚度
    public const float FoundationDepth = 1.4f;   // 基座往下延伸多深
    public const float SeaLevelY = -2.6f;        // 海平面（以后再放水面）

    public static void Build(Transform parent)
    {
        var root = SceneUtil.Group("Deck", parent);

        // 朴素方砖：统一底色 + 深色砖缝
        var tex = ProcTexture.StoneTiles(256,
            new Color(0.80f, 0.77f, 0.71f),
            new Color(0.30f, 0.28f, 0.25f), 4, 0.006f);

        var deckMat = ProcTexture.Make(tex, Vector2.one * 3f, 0.18f);
        var stoneMat = ProcTexture.Flat(new Color(0.70f, 0.67f, 0.62f), 0.08f);

        // 台面：朝上的圆盘，UV 平面映射
        var top = MeshFactory.Disc(Radius - 0.14f, 96, true);
        MeshFactory.MeshObject("DeckTop", root, top, Vector3.zero, deckMat);

        // 底面：朝下的圆盘，从下面看不再透视
        var bottom = MeshFactory.Disc(Radius, 96, false);
        MeshFactory.MeshObject("DeckBottom", root, bottom,
            new Vector3(0f, -Thickness, 0f), stoneMat);

        // 侧壁：自建圆筒，96 段
        var side = MeshFactory.Tube(Radius, -Thickness, 0f, 96);
        MeshFactory.MeshObject("DeckSide", root, side, Vector3.zero, stoneMat);

        // 台沿：一圈窄环，顶面比台面低 8 毫米
        var ring = MeshFactory.Annulus(Radius - 0.16f, Radius, 96);
        MeshFactory.MeshObject("DeckRim", root, ring, new Vector3(0f, -0.008f, 0f), stoneMat);

        // 基座：往下扎进岩体
        float fh = FoundationDepth - Thickness;
        float fy = -Thickness - fh * 0.5f;

        var foundSide = MeshFactory.Tube(Radius - 0.15f, -Thickness - fh, -Thickness, 64);
        MeshFactory.MeshObject("DeckFoundationSide", root, foundSide, Vector3.zero, stoneMat);

        var foundBottom = MeshFactory.Disc(Radius - 0.15f, 64, false);
        MeshFactory.MeshObject("DeckFoundationBottom", root, foundBottom,
            new Vector3(0f, -Thickness - fh, 0f), stoneMat);
    }
}
