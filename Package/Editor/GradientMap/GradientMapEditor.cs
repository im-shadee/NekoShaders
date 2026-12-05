using System;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

#if UNITY_EDITOR

namespace NekoShaders.Editor
{
    public class GradientMapEditor : ShaderGUI
    {
        private const string m_kMultiplyAlphaPropName = "_MultiplyAlpha";
        private const string m_kGradientTag = "GradientMapData";

        private const string m_kLitShaderType =
            "UnityEditor.Rendering.Universal.ShaderGUI.LitShader, Unity.RenderPipelines.Universal.Editor";

        private const int m_kMaxGradientKeys = 8;
        private static bool s_ShowGradientSettings = true;

        private readonly ShaderGUI m_LitShaderGUI = null;
        private Gradient m_Gradient = new Gradient();
        private Material m_LastTarget = null;
        
        [Serializable]
        private struct SerializedGradient
        {
            public Color[] Colors;
            public float[] ColorTimes;
            public float[] Alphas;
            public float[] AlphaTimes;
            public int Mode;

            public SerializedGradient(Gradient g)
            {
                GradientColorKey[] cKeys = g.colorKeys;
                GradientAlphaKey[] aKeys = g.alphaKeys;

                Colors = new Color[cKeys.Length];
                ColorTimes = new float[cKeys.Length];
                for (int i = 0; i < cKeys.Length; i++)
                {
                    Colors[i] = cKeys[i].color;
                    ColorTimes[i] = cKeys[i].time;
                }

                Alphas = new float[aKeys.Length];
                AlphaTimes = new float[aKeys.Length];
                for (int i = 0; i < aKeys.Length; i++)
                {
                    Alphas[i] = aKeys[i].alpha;
                    AlphaTimes[i] = aKeys[i].time;
                }

                Mode = (int)g.mode;
            }

            public bool IsValid => Colors != null && Colors.Length > 0 && Alphas != null && Alphas.Length > 0;

            public void ApplyTo(Gradient g)
            {
                GradientColorKey[] cKeys = new GradientColorKey[Colors.Length];
                for (int i = 0; i < Colors.Length; i++)
                    cKeys[i] = new GradientColorKey(Colors[i], ColorTimes[i]);

                GradientAlphaKey[] aKeys = new GradientAlphaKey[Alphas.Length];
                for (int i = 0; i < Alphas.Length; i++)
                    aKeys[i] = new GradientAlphaKey(Alphas[i], AlphaTimes[i]);

                g.mode = (GradientMode)Mode;
                g.SetKeys(cKeys, aKeys);
            }
        }

        public GradientMapEditor()
        {
            Type litShaderType = Type.GetType(m_kLitShaderType);
            if (litShaderType != null) m_LitShaderGUI = Activator.CreateInstance(litShaderType) as ShaderGUI;
        }

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            Material material = materialEditor.target as Material;
            if (material == null) return;

            if (m_LastTarget != material ||
                (Event.current.type == EventType.ValidateCommand && Event.current.commandName == "UndoRedoPerformed"))
            {
                m_LastTarget = material;
                SyncGradientFromMaterial(material, properties);
            }

            if (m_LitShaderGUI != null) m_LitShaderGUI.OnGUI(materialEditor, properties);
            else base.OnGUI(materialEditor, properties);

            DrawGradientMapProperties(material, materialEditor, properties);
        }

        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material);
            m_LitShaderGUI?.ValidateMaterial(material);
        }

        private void DrawGradientMapProperties(Material material, MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            CoreEditorUtils.DrawSplitter();
            s_ShowGradientSettings = CoreEditorUtils.DrawHeaderFoldout("Gradient Map Settings", s_ShowGradientSettings);

            if (!s_ShowGradientSettings) return;

            EditorGUILayout.Space(10);

            // Gradient field (Left = dark/0, Right = light/1)
            EditorGUI.BeginChangeCheck();
            m_Gradient = EditorGUILayout.GradientField("Intensity Gradient", m_Gradient);

            if (EditorGUI.EndChangeCheck())
            {
                materialEditor.RegisterPropertyChangeUndo("Edit Gradient Map");
                ApplyGradientToMaterial(material, properties);
            }

            EditorGUILayout.Space(5);

            // Multiply Alpha toggle
            MaterialProperty multiplyAlphaProp = FindProperty(m_kMultiplyAlphaPropName, properties);
            if (multiplyAlphaProp != null)
            {
                materialEditor.ShaderProperty(multiplyAlphaProp, "Multiply Base Alpha");
            }

            EditorGUILayout.Space();
        }

        private void ApplyGradientToMaterial(Material material, MaterialProperty[] properties)
        {
            string json = JsonUtility.ToJson(new SerializedGradient(m_Gradient));
            material.SetOverrideTag(m_kGradientTag, json);

            for (int i = 0; i < m_kMaxGradientKeys; i++)
            {
                float t = i / (float)(m_kMaxGradientKeys - 1);
                MaterialProperty keyProp = FindProperty($"_Key{i}", properties);
                if (keyProp != null) keyProp.colorValue = m_Gradient.Evaluate(t);
            }
        }

        private void SyncGradientFromMaterial(Material material, MaterialProperty[] properties)
        {
            string json = material.GetTag(m_kGradientTag, false, "");
            if (!string.IsNullOrEmpty(json))
            {
                SerializedGradient saved = JsonUtility.FromJson<SerializedGradient>(json);
                if (saved.IsValid)
                {
                    saved.ApplyTo(m_Gradient);
                    return;
                }
            }

            // Default to black to white gradient so an untouched material preserves grayscale intensity
            m_Gradient.SetKeys(
                new[] { new GradientColorKey(Color.black, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
        }
    }
}
#endif // UNITY_EDITOR
