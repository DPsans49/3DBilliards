using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 打包入口: 菜单 Billiards > Build Windows
public static class BuildGame
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string OutputPath = "Build/3DBilliards.exe";

    [MenuItem("Billiards/Build Windows")]
    public static void BuildWindows()
    {
        // 运行时是用 Shader.Find("Standard") 建材质的,
        // 而 Shader.Find 在打包后只能找到"被包含进包体"的 shader.
        // 所以先把 Standard 塞进 Always Included Shaders.
        EnsureShaderIncluded("Standard"); // 手动打包 Standard 有点变态(
        EnsureShaderIncluded("Sprites/Default");

        // 再确认球 shader 能被加载，避免打包后球变洋红
        var shader = Resources.Load<Shader>("Shaders/BilliardBall");
        if (shader == null)
        {
            Debug.LogError("Resources/Shaders/BilliardBall.shader 找不到，先别打包");
            return;
        }

        PlayerSettings.companyName = "计算机图形学大作业34组";
        PlayerSettings.productName = "3DBilliards";
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        var report = BuildPipeline.BuildPlayer(
            new[] { ScenePath },
            OutputPath,
            BuildTarget.StandaloneWindows64,
            BuildOptions.None);

        var s = report.summary;
        Debug.Log("构建 " + s.result + "，用时 " + s.totalTime +
                  "，大小 " + (s.totalSize / 1024f / 1024f).ToString("F1") + " MB，" +
                  "输出 " + OutputPath);

        if (s.result == BuildResult.Succeeded)
            EditorUtility.RevealInFinder(OutputPath);
    }

    // 把 shader 加入 Project Settings > Graphics > Always Included Shaders
    static void EnsureShaderIncluded(string shaderName)
    {
        var shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError("编辑器里也找不到 shader: " + shaderName);
            return;
        }

        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (assets == null || assets.Length == 0)
        {
            Debug.LogError("读不到 GraphicsSettings.asset");
            return;
        }

        var so = new SerializedObject(assets[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null)
        {
            Debug.LogError("找不到 m_AlwaysIncludedShaders 字段");
            return;
        }

        for (int i = 0; i < arr.arraySize; i++)
            if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                return;

        arr.InsertArrayElementAtIndex(arr.arraySize);
        arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();

        Debug.Log("已加入 Always Included Shaders: " + shaderName);
    }
}
