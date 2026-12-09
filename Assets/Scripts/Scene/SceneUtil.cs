using UnityEngine;

// 场景造物公用函数：空 group、去 Collider 的 primitive、Standard 材质
public static class SceneUtil
{
    // 建一个空 group 挂到 parent 下
    public static Transform Group(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    // 造一个不保留 Collider 的 primitive
    public static GameObject Primitive(PrimitiveType type, string name, Transform parent,
                                       Vector3 pos, Vector3 scale, Material mat)
    {
        return Primitive(type, name, parent, pos, Quaternion.identity, scale, mat);
    }

    // 带旋转的版本, 旋转后再定 scale
    public static GameObject Primitive(PrimitiveType type, string name, Transform parent,
                                       Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;

        Object.Destroy(go.GetComponent<Collider>());
        return go;
    }

    // Standard 材质的统一入口
    public static Material Standard(Color c, float smoothness = 0.35f)
    {
        var m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.SetFloat("_Glossiness", smoothness);
        return m;
    }
}
