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
