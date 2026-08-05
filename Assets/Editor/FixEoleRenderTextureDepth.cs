using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

/// <summary>
/// 修复 Eole 等旧插件资产的兼容性问题：
/// URP 17 (Unity 6) render graph 要求相机 Output Texture 绑定的 Render Texture
/// 必须带 depth buffer（Depth Stencil Format 不能为 None），否则报
/// "In the render graph API, the output Render Texture must have a depth buffer" 并可能崩溃。
///
/// 此脚本在编辑器启动时自动把所有 depthStencilFormat == None 的 Render Texture
/// 设为 D24_UNorm_S8_UInt，并用 AssetDatabase.SaveAssets() 写回资产文件。
/// 幂等：只修改一次，之后不再变化。
/// </summary>
[InitializeOnLoad]
public static class FixEoleRenderTextureDepth
{
    static FixEoleRenderTextureDepth()
    {
        EditorApplication.delayCall += Run;
    }

    private static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        var guids = AssetDatabase.FindAssets("t:RenderTexture");
        var changed = false;

        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            if (rt == null)
                continue;

            if (rt.depthStencilFormat == GraphicsFormat.None)
            {
                rt.depthStencilFormat = GraphicsFormat.D24_UNorm_S8_UInt;
                EditorUtility.SetDirty(rt);
                changed = true;
                Debug.Log($"[FixEoleRenderTextureDepth] '{path}' 的 Depth Stencil Format 已从 None 设为 D24_UNorm_S8_UInt（URP render graph 要求相机 Output Texture 带 depth buffer）。");
            }
        }

        if (changed)
            AssetDatabase.SaveAssets();
    }
}
