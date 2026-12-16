using UnityEngine;

// 程序化纹理工厂：所有场景纹理都从这里出，方便统一调
public static class ProcTexture
{
    // 真正的 smoothstep（GLSL 语义）：x 在 [edge0, edge1] 之间平滑过渡 0 → 1
    // 注意 Unity 的 Mathf.SmoothStep(from, to, t) 是"按 t 从 from 插到 to"，语义完全不同
    static float SmoothStep01(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    // 朴素方砖：统一底色 + 深色砖缝 + 缝边轻微倒角
    public static Texture2D StoneTiles(int size, Color baseCol, Color groutCol,
                                       int tiles, float groutWidth = 0.05f)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;

        var px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;

            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;

                // 砖块内部坐标：0 = 砖边，0.5 = 砖中心
                float fx = Mathf.Repeat(u * tiles, 1f);
                float fy = Mathf.Repeat(v * tiles, 1f);

                float dEdge = Mathf.Min(Mathf.Min(fx, 1f - fx),
                                        Mathf.Min(fy, 1f - fy));

                // 砖缝：dEdge 小于缝宽就是缝
                float grout = 1f - SmoothStep01(groutWidth, groutWidth + 0.006f, dEdge);

                // 缝边倒角：靠近缝的一小圈压暗
                float bevel = 1f - SmoothStep01(groutWidth, groutWidth + 0.05f, dEdge);

                Color c = baseCol;
                c *= 1f - 0.12f * bevel * (1f - grout);
                c = Color.Lerp(c, groutCol, grout);

                // 极轻颗粒，避免纯色死板
                float grain = Mathf.PerlinNoise(u * 260f, v * 260f) - 0.5f;
                c += new Color(grain, grain, grain) * 0.02f;

                px[y * size + x] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    // 岛面草皮：可平铺的低频斑块 + 细颗粒
    public static Texture2D Ground(int size, Color dark, Color light, int basePeriod, int octaves)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;

        var px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;

            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;

                // 低频斑块：每一层 period 翻倍且对 period 取模，所以纹理能无缝平铺
                float n = 0f, amp = 0.55f;
                int p = basePeriod;
                for (int o = 0; o < octaves; o++)
                {
                    n += amp * ValueNoise(u * p, v * p, p);
                    amp *= 0.5f;
                    p *= 2;
                }
                n = Mathf.Clamp01(n / 0.95f);

                Color c = Color.Lerp(dark, light, n);

                // 细颗粒：近看不至于糊成一片
                float grain = Hash01(x, y, size) - 0.5f;
                c += new Color(grain, grain, grain) * 0.03f;

                px[y * size + x] = c;
            }
        }

        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    // 可平铺的 value noise：格点坐标对 period 取模，所以 u=0 和 u=1 采到同一行格点
    static float ValueNoise(float x, float y, int period)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float sx = fx * fx * (3f - 2f * fx);
        float sy = fy * fy * (3f - 2f * fy);

        float v00 = Hash01(x0, y0, period);
        float v10 = Hash01(x0 + 1, y0, period);
        float v01 = Hash01(x0, y0 + 1, period);
        float v11 = Hash01(x0 + 1, y0 + 1, period);

        return Mathf.Lerp(Mathf.Lerp(v00, v10, sx), Mathf.Lerp(v01, v11, sx), sy);
    }

    static float Hash01(int x, int y, int period)
    {
        int px = ((x % period) + period) % period;
        int py = ((y % period) + period) % period;

        uint h = (uint)(px * 73856093) ^ (uint)(py * 19349663);
        h ^= h >> 13;
        h *= 1274126177u;
        h ^= h >> 16;

        return (h & 0xFFFFFF) / 16777215f;
    }

    // 台球桌台布：可平铺的织纹 albedo + 法线，两张图共用同一张高度场。
    // 斜纹(2/2 twill)的经纬线 + 低频斑驳 + 沿经纬向的细纤维，颜色仍以 clothColor 为基调。
    // 所有噪声周期都是整数，所以 u/v 从 1 绕回 0 时接缝连续。
    public static void Cloth(int size, Color clothColor, float normalStrength,
                             out Texture2D albedo, out Texture2D normal)
    {
        int count = size * size;
        var height = new float[count];
        var albedoPx = new Color32[count];

        // 织线密度：512 时每根线约 4 像素；必须是 4 的倍数，2/2 斜纹才能跨贴图边界接上
        int threads = Mathf.Max(16, (size / 4) / 4 * 4);

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;

            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                int idx = y * size + x;

                // 织线轻微弯曲，避免像机械画出来的网格
                float wobbleX = (TileNoise(u, v, 6, 4, 11) - 0.5f) * 0.55f;
                float wobbleY = (TileNoise(u, v, 4, 6, 23) - 0.5f) * 0.55f;
                float tx = u * threads + wobbleX;
                float ty = v * threads + wobbleY;
                int ix = Mathf.FloorToInt(tx);
                int iy = Mathf.FloorToInt(ty);
                float fx = tx - ix;
                float fy = ty - iy;

                // 纱线横截面是圆的：中间高、两边低。2/2 斜纹每格压两根线
                float warp = Mathf.Sin(fx * Mathf.PI);
                float weft = Mathf.Sin(fy * Mathf.PI);
                bool warpTop = ((ix + iy) & 3) < 2;
                float weave = warpTop ? warp : weft;

                // 每根纱线的粗细/明暗略有不同。按线号取值而不是逐像素随机，
                // 这样中远景经 mipmap 平均后不会变成闪烁的噪点
                float warpTone = 0.92f + 0.16f * Hash01(ix, 3, threads);
                float weftTone = 0.92f + 0.16f * Hash01(7, iy, threads);
                float threadTone = warpTop ? warpTone : weftTone;

                // 低频不匀(染整/绒毛方向) + 沿经纬方向拉长的细纤维 + 细颗粒
                float mottle = TileNoise(u, v, 3, 3, 5) * 0.65f +
                               TileNoise(u, v, 7, 5, 17) * 0.35f;
                float fiberV = TileNoise(u, v, 180, 9, 31);   // 经向，竖向拉长
                float fiberH = TileNoise(u, v, 9, 180, 43);   // 纬向，横向拉长
                float grain = TileNoise(u, v, 220, 220, 53) * 0.5f +
                              Hash01(x, y, size) * 0.5f;

                // 高度场：织纹为主，纤维和斑驳只占小部分，避免远看起伏太碎
                float h = weave * 0.78f + grain * 0.14f +
                          (fiberV + fiberH) * 0.04f + mottle * 0.08f;
                height[idx] = Mathf.Clamp01(h);

                // 颜色：平均亮度维持在 1 附近，保留 clothColor 的色相。
                // 明暗对比刻意压低，靠法线表现的织纹在远距离平均掉后不会闪
                float lum = 0.90f + weave * 0.16f + (grain - 0.5f) * 0.06f +
                            (mottle - 0.5f) * 0.06f +
                            (fiberV + fiberH - 1f) * 0.04f +
                            (threadTone - 1f) * 0.20f;
                Color c = clothColor * lum;

                // 极轻微的冷暖偏差，避免纯绿色显得像塑料
                c.r += (mottle - 0.5f) * 0.008f;
                c.g += (grain - 0.5f) * 0.004f;
                c.b += (fiberV - 0.5f) * 0.006f;

                albedoPx[idx] = c;
            }
        }

        albedo = new Texture2D(size, size, TextureFormat.RGBA32, true);
        albedo.name = "BilliardClothAlbedo";
        albedo.wrapMode = TextureWrapMode.Repeat;
        albedo.filterMode = FilterMode.Trilinear;
        albedo.anisoLevel = 8;
        albedo.SetPixels32(albedoPx);
        albedo.Apply(true);

        // 法线必须用 linear 模式创建；否则 Linear 色彩空间下会把法线当成 sRGB 解码
        var normalPx = new Color32[count];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float hl = height[y * size + (x - 1 + size) % size];
                float hr = height[y * size + (x + 1) % size];
                float hd = height[((y - 1 + size) % size) * size + x];
                float hu = height[((y + 1) % size) * size + x];

                // 一阶差分求斜率；绕回采样保证法线贴图同样无缝
                var n = new Vector3((hl - hr) * normalStrength,
                                    (hd - hu) * normalStrength, 1f).normalized;

                normalPx[y * size + x] = new Color(n.x * 0.5f + 0.5f,
                                                   n.y * 0.5f + 0.5f,
                                                   n.z * 0.5f + 0.5f);
            }
        }

        normal = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
        normal.name = "BilliardClothNormal";
        normal.wrapMode = TextureWrapMode.Repeat;
        normal.filterMode = FilterMode.Trilinear;
        normal.anisoLevel = 8;
        normal.SetPixels32(normalPx);
        normal.Apply(true);
    }

    // 两个方向的周期可以不同，给沿某个方向拉长的纤维用；period 都是整数，所以可平铺
    static float TileNoise(float u, float v, int periodX, int periodY, int seed)
    {
        float x = u * periodX;
        float y = v * periodY;
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        float sx = fx * fx * (3f - 2f * fx);
        float sy = fy * fy * (3f - 2f * fy);

        float v00 = TileHash01(x0, y0, periodX, periodY, seed);
        float v10 = TileHash01(x0 + 1, y0, periodX, periodY, seed);
        float v01 = TileHash01(x0, y0 + 1, periodX, periodY, seed);
        float v11 = TileHash01(x0 + 1, y0 + 1, periodX, periodY, seed);

        return Mathf.Lerp(Mathf.Lerp(v00, v10, sx), Mathf.Lerp(v01, v11, sx), sy);
    }

    static float TileHash01(int x, int y, int periodX, int periodY, int seed)
    {
        int px = ((x % periodX) + periodX) % periodX;
        int py = ((y % periodY) + periodY) % periodY;

        uint h = (uint)(px * 73856093) ^ (uint)(py * 19349663) ^ (uint)(seed * 83492791);
        h ^= h >> 13;
        h *= 1274126177u;
        h ^= h >> 16;

        return (h & 0xFFFFFF) / 16777215f;
    }

    public static Material Make(Texture2D tex, Vector2 tiling, float smoothness)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = Color.white;
        m.mainTexture = tex;
        m.mainTextureScale = tiling;
        m.SetFloat("_Glossiness", smoothness);
        return m;
    }

    public static Material Flat(Color c, float smoothness)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.SetFloat("_Glossiness", smoothness);
        return m;
    }

    // 可平铺的波纹法线图：由两层 value noise 的高度场求差分得到
    public static Texture2D WaveNormal(int size, int period, float strength)
    {
        var h = new float[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (float)y / size;

            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;

                h[y * size + x] =
                    ValueNoise(u * period, v * period, period) * 0.65f +
                    ValueNoise(u * period * 2, v * period * 2, period * 2) * 0.35f;
            }
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;

        var px = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float hl = h[y * size + (x - 1 + size) % size];
                float hr = h[y * size + (x + 1) % size];
                float hd = h[((y - 1 + size) % size) * size + x];
                float hu = h[((y + 1) % size) * size + x];

                var n = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;

                px[y * size + x] = new Color(n.x * 0.5f + 0.5f,
                                             n.y * 0.5f + 0.5f,
                                             n.z * 0.5f + 0.5f);
            }
        }

        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }
}
