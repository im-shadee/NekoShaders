#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.Rendering;

namespace NekoShaders.Editor
{
    public class GradientOverlayEditor : ShaderGUI
    {
        private const string m_kGradientDirPropName = "_GradientDir";
        private const string m_kMultiplyAlphaPropName = "_MultiplyAlpha";
        private const string m_kGradientTag = "GradientOverlayData";

        private const string m_kLitShaderType =
            "UnityEditor.Rendering.Universal.ShaderGUI.LitShader, Unity.RenderPipelines.Universal.Editor";
        
        private const int m_kMaxGradientKeys = 8;
        private static bool s_ShowSurfaceOptions = true;
        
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
        
        public GradientOverlayEditor()
        {
            // Access LitShader and instantiate it using reflection
            Type litShaderType = Type.GetType(m_kLitShaderType);
            if (litShaderType != null) m_LitShaderGUI = Activator.CreateInstance(litShaderType) as ShaderGUI;
        }
        
        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            Material material = materialEditor.target as Material;
            if (material == null) return;
            
            // Reconstruct the Gradient UI from saved _Key0..7 when selecting a new material or undoing
            if (m_LastTarget != material ||
                (Event.current.type == EventType.ValidateCommand && Event.current.commandName == "UndoRedoPerformed"))
            {
                m_LastTarget = material;
                SyncGradientFromMaterial(material, properties);
            }
            
            // Draw the LitShader UI if it exists, else draw using ShaderGUI
            if (m_LitShaderGUI != null) m_LitShaderGUI.OnGUI(materialEditor, properties);
            else base.OnGUI(materialEditor, properties);
            
            DrawOverlayProperties(material, materialEditor, properties);
        }
        
        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material);
            m_LitShaderGUI?.ValidateMaterial(material);
        }

        private void DrawOverlayProperties(Material material, MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            CoreEditorUtils.DrawSplitter(); // Draws a thin 1px dark separator line above the header
            
            // Draw a foldout for the options
            s_ShowSurfaceOptions = CoreEditorUtils.DrawHeaderFoldout("Gradient Overlay Settings", s_ShowSurfaceOptions);
            
            // Only draw fields when the foldout is active
            if (!s_ShowSurfaceOptions) return;
            
            EditorGUILayout.Space(10);
            
            // Draw Gradient Direction as a Vector2 field
            MaterialProperty gradientDirProp = FindProperty(m_kGradientDirPropName, properties);
            if (gradientDirProp != null)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 dir = EditorGUILayout.Vector3Field("Gradient Direction", gradientDirProp.vectorValue);

                if (EditorGUI.EndChangeCheck())
                {
                    materialEditor.RegisterPropertyChangeUndo("Edit Gradient Direction");
                    gradientDirProp.vectorValue = new Vector4(dir.x, dir.y, dir.z, 0f);
                }
            }
            
            EditorGUILayout.Space(5);
            
            // Draw native Unity Gradient field, hiding _Key0..7
            EditorGUI.BeginChangeCheck();
            m_Gradient = EditorGUILayout.GradientField("Gradient Colors", m_Gradient);
            
            if (EditorGUI.EndChangeCheck())
            {
                materialEditor.RegisterPropertyChangeUndo("Edit Gradient");
                ApplyGradientToMaterial(material, properties);
            }
            
            // Draw Multiply Alpha toggle
            MaterialProperty multiplyAlphaProp = FindProperty(m_kMultiplyAlphaPropName, properties);
            if (multiplyAlphaProp != null)
            {
                materialEditor.ShaderProperty(multiplyAlphaProp, "Multiply Base Alpha");
            }

            EditorGUILayout.Space();
        }

        private void ApplyGradientToMaterial(Material material, MaterialProperty[] properties)
        {
            // Save exact user-authored gradient keys & positions into the .mat file
            string json = JsonUtility.ToJson(new SerializedGradient(m_Gradient));
            material.SetOverrideTag(m_kGradientTag, json);

            // Bake [m_kMaxGradientKeys] evenly spaced samples into _Key0..7 for the shader
            for (int i = 0; i < m_kMaxGradientKeys; i++)
            {
                float t = i / (float)(m_kMaxGradientKeys - 1);
                MaterialProperty keyProp = FindProperty($"_Key{i}", properties);
                if (keyProp != null) keyProp.colorValue = m_Gradient.Evaluate(t);
            }
        }

        private void SyncGradientFromMaterial(Material material, MaterialProperty[] properties)
        {
            // Load exact keys if saved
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

            // Fallback for older materials that haven't saved tag data yet
            GradientColorKey[] colorKeys = new GradientColorKey[m_kMaxGradientKeys];
            GradientAlphaKey[] alphaKeys = new GradientAlphaKey[m_kMaxGradientKeys];

            for (int i = 0; i < m_kMaxGradientKeys; i++)
            {
                float t = i / (float)(m_kMaxGradientKeys - 1);
                MaterialProperty keyProp = FindProperty($"_Key{i}", properties);
                Color color = keyProp?.colorValue ?? Color.white;

                colorKeys[i] = new GradientColorKey(color, t);
                alphaKeys[i] = new GradientAlphaKey(color.a, t);
            }

            m_Gradient.SetKeys(colorKeys, alphaKeys);
        }
    }
}
#endif // UNITY_EDITOR
