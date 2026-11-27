using UnityEngine;

namespace NonsensicalKit.ScriptAnimation.Demo
{
    /// <summary>
    /// 内置 TextMesh 用的字体材质在 URP 里不会画。换成采样字体贴图的材质。
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(10000)]
    [RequireComponent(typeof(TextMesh))]
    [AddComponentMenu("")]
    public class URPTextMeshRenderer : MonoBehaviour
    {
        static Material s_material;

        private void OnEnable()
        {
            Apply();
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            TextMesh text = GetComponent<TextMesh>();
            MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
            if (text == null || meshRenderer == null || text.font == null)
                return;

            Material material = SharedMaterial();
            if (material == null)
                return;

            Material fontMaterial = text.font.material;
            Texture texture = fontMaterial != null ? fontMaterial.mainTexture : null;
            if (texture != null && material.mainTexture != texture)
                material.mainTexture = texture;

            if (meshRenderer.sharedMaterial != material)
                meshRenderer.sharedMaterial = material;
        }

        private static Material SharedMaterial()
        {
            Shader shader = Shader.Find("NonsensicalKit/URP TextMesh");
            if (shader == null)
                return null;

            if (s_material == null || s_material.shader != shader)
            {
                s_material = new Material(shader);
                s_material.name = "URP TextMesh";
                s_material.hideFlags = HideFlags.HideAndDontSave;
            }

            return s_material;
        }
    }
}
