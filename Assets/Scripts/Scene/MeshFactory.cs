using UnityEngine;

// 场景用的网格工厂: 自己生成 UV
public static class MeshFactory
{
    // 朝上的圆盘(单面), UV 为平面映射
    public static Mesh Disc(float radius, int segments, bool faceUp = true)
    {
        var verts = new Vector3[segments + 1];
        var uvs = new Vector2[segments + 1];
        var tris = new int[segments * 3];

        verts[0] = Vector3.zero;
        uvs[0] = new Vector2(0.5f, 0.5f);

        for (int i = 0; i < segments; i++)
        {
            float a = 2f * Mathf.PI * i / segments;
            float x = Mathf.Cos(a) * radius;
            float z = Mathf.Sin(a) * radius;

            verts[i + 1] = new Vector3(x, 0f, z);
            uvs[i + 1] = new Vector2(x / (2f * radius) + 0.5f, z / (2f * radius) + 0.5f);
        }

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            if (faceUp)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }
            else
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = next + 1;
            }
        }

        var m = new Mesh();
        m.name = "Disc";
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // 朝上的圆环(单面), 用于台沿
    public static Mesh Annulus(float inner, float outer, int segments, bool faceUp = true)
    {
        int n = segments * 2;
        var verts = new Vector3[n];
        var uvs = new Vector2[n];
        var tris = new int[segments * 6];

        for (int i = 0; i < segments; i++)
        {
            float a = 2f * Mathf.PI * i / segments;
            float cx = Mathf.Cos(a);
            float sz = Mathf.Sin(a);

            verts[i * 2] = new Vector3(cx * inner, 0f, sz * inner);
            verts[i * 2 + 1] = new Vector3(cx * outer, 0f, sz * outer);

            uvs[i * 2] = new Vector2(cx * inner / (2f * outer) + 0.5f, sz * inner / (2f * outer) + 0.5f);
            uvs[i * 2 + 1] = new Vector2(cx * 0.5f + 0.5f, sz * 0.5f + 0.5f);
        }

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;

            int a0 = i * 2, a1 = i * 2 + 1;
            int b0 = next * 2, b1 = next * 2 + 1;

            tris[i * 6] = a0; tris[i * 6 + 1] = b0; tris[i * 6 + 2] = b1;
            tris[i * 6 + 3] = a0; tris[i * 6 + 4] = b1; tris[i * 6 + 5] = a1;
        }

        var m = new Mesh();
        m.name = "Annulus";
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // 旋转体: 把 (半径, 高度) 的剖面绕 Y 轴转一圈
    // closed = 剖面首尾相连 (用于横截面闭合的圆环, 比如扶手、台座)
    public static Mesh Lathe(Vector2[] profile, int segments, bool closed)
    {
        int rings = profile.Length;
        var verts = new Vector3[rings * segments];
        var uvs = new Vector2[verts.Length];

        for (int i = 0; i < rings; i++)
        {
            float r = profile[i].x;
            float y = profile[i].y;

            for (int j = 0; j < segments; j++)
            {
                float a = 2f * Mathf.PI * j / segments;
                verts[i * segments + j] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                uvs[i * segments + j] = new Vector2((float)j / segments, (float)i / (rings - 1));
            }
        }

        int ringPairs = closed ? rings : rings - 1;
        var tris = new int[ringPairs * segments * 6];
        int t = 0;

        for (int i = 0; i < ringPairs; i++) // 每段圆拼接
        {
            int i1 = (i + 1) % rings;

            for (int j = 0; j < segments; j++)
            {
                int j1 = (j + 1) % segments;

                int a = i * segments + j;
                int b = i * segments + j1;
                int c = i1 * segments + j;
                int d = i1 * segments + j1;

                if (closed)
                {
                    tris[t++] = a; tris[t++] = b; tris[t++] = d;
                    tris[t++] = a; tris[t++] = d; tris[t++] = c;
                }
                else
                {
                    tris[t++] = a; tris[t++] = d; tris[t++] = b;
                    tris[t++] = a; tris[t++] = c; tris[t++] = d;
                }
            }
        }

        var m = new Mesh();
        m.name = "Lathe";
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    public static GameObject MeshObject(string name, Transform parent, Mesh mesh,
                                        Vector3 pos, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;

        return go;
    }

    // 圆弧旋转体：只转一段，并给两端封口（双面三角形，保证两侧都看得见）
    public static Mesh LatheArc(Vector2[] profile, int segments, float angleStart, float angleSpan)
    {
        int rings = profile.Length;
        int cols = segments + 1;

        var verts = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var tris = new System.Collections.Generic.List<int>();

        for (int i = 0; i < rings; i++)
        {
            float r = profile[i].x;
            float y = profile[i].y;

            for (int j = 0; j < cols; j++)
            {
                float a = angleStart + angleSpan * j / segments;
                verts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                uvs.Add(new Vector2((float)j / segments, (float)i / (rings - 1)));
            }
        }

        for (int i = 0; i < rings; i++)
        {
            int i1 = (i + 1) % rings;

            for (int j = 0; j < segments; j++)
            {
                int a = i * cols + j;
                int b = i * cols + j + 1;
                int c = i1 * cols + j;
                int d = i1 * cols + j + 1;

                tris.Add(a); tris.Add(b); tris.Add(d);
                tris.Add(a); tris.Add(d); tris.Add(c);
            }
        }

        // 两端封口：法线沿弧的切线，绕序由叉积自动判定
        float cr = 0f, cy = 0f;
        for (int i = 0; i < rings; i++) { cr += profile[i].x; cy += profile[i].y; }
        cr /= rings; cy /= rings;

        float aEnd = angleStart + angleSpan;
        Vector3 tanStart = new Vector3(-Mathf.Sin(angleStart), 0f, Mathf.Cos(angleStart));
        Vector3 tanEnd = new Vector3(-Mathf.Sin(aEnd), 0f, Mathf.Cos(aEnd));

        AddCap(tris, verts, uvs, profile, angleStart, cr, cy, -tanStart);
        AddCap(tris, verts, uvs, profile, aEnd, cr, cy, tanEnd);

        var m = new Mesh();
        m.name = "LatheArc";
        m.vertices = verts.ToArray();
        m.uv = uvs.ToArray();
        m.triangles = tris.ToArray();
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // 封口：以剖面中心做扇形，绕序按目标外法线自动翻转
    static void AddCap(System.Collections.Generic.List<int> tris,
                       System.Collections.Generic.List<Vector3> verts,
                       System.Collections.Generic.List<Vector2> uvs,
                       Vector2[] profile, float angle, float cr, float cy,
                       Vector3 outward)
    {
        int center = verts.Count;
        verts.Add(new Vector3(Mathf.Cos(angle) * cr, cy, Mathf.Sin(angle) * cr));
        uvs.Add(new Vector2(0.5f, 0.5f));

        int baseIdx = verts.Count;
        for (int i = 0; i < profile.Length; i++)
        {
            float r = profile[i].x, y = profile[i].y;
            verts.Add(new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r));
            uvs.Add(new Vector2(0.5f, 0.5f));
        }

        // 先用第一个三角形判断朝向，不对就整体翻转
        Vector3 p0 = verts[center];
        Vector3 p1 = verts[baseIdx];
        Vector3 p2 = verts[baseIdx + 1];
        bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), outward) < 0f;

        for (int i = 0; i < profile.Length; i++)
        {
            int a = baseIdx + i;
            int b = baseIdx + (i + 1) % profile.Length;

            if (flip)
            {
                tris.Add(center); tris.Add(b); tris.Add(a);
            }
            else
            {
                tris.Add(center); tris.Add(a); tris.Add(b);
            }
        }
    }
    // 圆筒侧壁：只有侧面，没有上下盖
    public static Mesh Tube(float radius, float y0, float y1, int segments)
    {
        var verts = new Vector3[(segments + 1) * 2];
        var uvs = new Vector2[verts.Length];

        for (int j = 0; j <= segments; j++)
        {
            float a = 2f * Mathf.PI * j / segments;
            float x = Mathf.Cos(a) * radius;
            float z = Mathf.Sin(a) * radius;

            verts[j * 2] = new Vector3(x, y0, z);
            verts[j * 2 + 1] = new Vector3(x, y1, z);

            uvs[j * 2] = new Vector2((float)j / segments, 0f);
            uvs[j * 2 + 1] = new Vector2((float)j / segments, 1f);
        }

        var tris = new int[segments * 6];
        int t = 0;

        for (int j = 0; j < segments; j++)
        {
            int a = j * 2;
            int b = j * 2 + 1;
            int c = (j + 1) * 2;
            int d = (j + 1) * 2 + 1;

            tris[t++] = a; tris[t++] = b; tris[t++] = d;
            tris[t++] = a; tris[t++] = d; tris[t++] = c;
        }

        var m = new Mesh();
        m.name = "Tube";
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // 把网格翻转成"朝向目标点"的那一面：用第一个三角形的法线和指向目标的方向做点乘
    public static void OrientToward(Mesh m, Vector3 target)
    {
        var verts = m.vertices;
        var tris = m.triangles;
        if (tris.Length < 3) return;

        Vector3 a = verts[tris[0]];
        Vector3 b = verts[tris[1]];
        Vector3 c = verts[tris[2]];

        Vector3 n = Vector3.Cross(b - a, c - a);
        Vector3 d = target - a;

        if (Vector3.Dot(n, d) < 0f)
        {
            for (int i = 0; i < tris.Length; i += 3)
            {
                int tmp = tris[i + 1];
                tris[i + 1] = tris[i + 2];
                tris[i + 2] = tmp;
            }

            m.triangles = tris;
            m.RecalculateNormals();
        }
    }
}
