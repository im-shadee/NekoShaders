#if UNITY_EDITOR
using System;
using NekoShaders.Runtime.Gradients;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace NekoShaders.Editor.Gradients.GradientOverlay
{
    public class GradientOverlayEditor : ShaderGUI
    {
        private enum GradientWrapMode
        {
            Clamp = 0,
            Mirror = 1,
            MirrorOnce = 2,
            Repeat = 3
        }

        private const string m_kGradDirPropName = "_GradDirection";
        private const string m_kGradOffsetPropName = "_GradOffset";
        private const string m_kGradScalePropName = "_GradScale";
        private const string m_kGradWrapModePropName = "_GradWrapMode";
        private const string m_kGradKeyPrefix = "_Key"; // Prefix of the hidden key variables in the blackboard (e.g. Key #1 => Key0).
        
        private static readonly GUIContent s_ScaleGUIContent = new GUIContent(
            "Scale", 
            "Multiplier controlling the size/tiling of the gradient along the direction of the gradient."
        );

        private static readonly GUIContent s_OffsetGUIContent = new GUIContent(
            "Offset",
            ""
        );

        private static readonly GUIContent s_WrapModeGUIContent = new GUIContent(
            "Wrap Mode",
            "Controls how the gradient repeats or clamps beyond [0, 1]."
        );

        private static readonly GUIContent s_DirectionGUIContent = new GUIContent(
            "Gradient Direction",
            "Local 3D axis along which the gradient is projected (e.g., (0, 1, 0) for bottom-to-top)."
        );
    
        private const string m_kLitShaderType =
            "UnityEditor.Rendering.Universal.ShaderGUI.LitShader, Unity.RenderPipelines.Universal.Editor";

        private const int m_kMaxGradKeys = 8;

        private readonly ShaderGUI m_LitShader = null;
        private Material m_LastTarget = null;
        private bool m_bRefreshGradient = false; // Whether to refresh the gradient (e.g. after undo/redo)
        private bool m_bPendingReimport = false; // Deferred reimport flag to avoid lag while dragging
        private bool m_bShowGradientOverlay = true; // Whether the foldout is collapsed or visible

        private Gradient m_Gradient = new Gradient();
        private readonly GradientColorKey[] m_ColorKeys = new GradientColorKey[m_kMaxGradKeys];
        private readonly GradientAlphaKey[] m_AlphaKeys = new GradientAlphaKey[m_kMaxGradKeys];

        public GradientOverlayEditor()
        {
            // Access LitShader and instantiate it using reflection
            Type litShaderType = Type.GetType(m_kLitShaderType);
            if (litShaderType != null) m_LitShader = Activator.CreateInstance(litShaderType) as ShaderGUI;
            
            Undo.undoRedoPerformed += OnUndoRedo;
        }
        
        // Unsubscribe from undoRedoPerformed event on GC collection
        ~GradientOverlayEditor()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
        }

        private void OnUndoRedo() => m_bRefreshGradient = true;
        
        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            Material material = materialEditor.target as Material;
            if (material == null) return;
            
            // Draw URP Lit inspector first (if not null), else default to ShaderGUI
            if (m_LitShader != null) m_LitShader.OnGUI(materialEditor, properties);
            else base.OnGUI(materialEditor, properties);
            
            // Re-sync cached gradient when selecting a different material (or if undo/redo was pressed)
            if (m_LastTarget != material || m_bRefreshGradient)
            {
                // Flush any pending metadata reimport for the previous material before switching
                if (m_LastTarget != null && m_LastTarget != material)
                {
                    FlushPendingReimport(m_LastTarget);
                }
                
                m_LastTarget = material;
                m_bRefreshGradient = false;
                LoadGradientFromMaterial(material);
            }
            
            // Draw the gradient overlay section
            DrawGradientOverlay(material, materialEditor, properties);
        }
        
        public override void OnClosed(Material material)
        {
            base.OnClosed(material);
            m_LitShader?.OnClosed(material);
            FlushPendingReimport(material);
        }
        
        public override void ValidateMaterial(Material material)
        {
            base.ValidateMaterial(material);
            m_LitShader?.ValidateMaterial(material);
        }
        
        private void DrawGradientOverlay(Material material, MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            CoreEditorUtils.DrawSplitter();
            m_bShowGradientOverlay = CoreEditorUtils.DrawHeaderFoldout("Gradient Overlay Settings", m_bShowGradientOverlay);
            if (!m_bShowGradientOverlay) return; // Only draw fields when the foldout is active
            
            EditorGUILayout.Space(10);
            
            // Draw Gradient Direction as a Vector3 field
            MaterialProperty gradientDirProp = FindProperty(m_kGradDirPropName, properties);
            if (gradientDirProp != null)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 dir = EditorGUILayout.Vector3Field(s_DirectionGUIContent, gradientDirProp.vectorValue);

                if (EditorGUI.EndChangeCheck())
                {
                    materialEditor.RegisterPropertyChangeUndo($"Edit {material.name} (Gradient Direction)");
                    gradientDirProp.vectorValue = new Vector4(dir.x, dir.y, dir.z, 0f);
                }
            }
            EditorGUILayout.Space(5);
            
            DrawProperty(materialEditor, properties, m_kGradScalePropName, s_ScaleGUIContent);
            DrawProperty(materialEditor, properties, m_kGradOffsetPropName, s_OffsetGUIContent);
            
            // Draw the wrapping mode as an enum foldout
            MaterialProperty wrapProp = FindProperty(m_kGradWrapModePropName, properties);
            if (wrapProp == null) return;
            
            EditorGUI.showMixedValue = wrapProp.hasMixedValue; // Handle multi-material selection mixed values
            
            int rawValue = Mathf.RoundToInt(wrapProp.floatValue);
            GradientWrapMode currentMode = Enum.IsDefined(typeof(GradientWrapMode), rawValue)
                ? (GradientWrapMode)rawValue
                : GradientWrapMode.Clamp; // Default to 'Clamp' (0) if the mode is set to an invalid value
            
            EditorGUI.BeginChangeCheck();
            
            GradientWrapMode newMode = 
                (GradientWrapMode)EditorGUILayout.EnumPopup(s_WrapModeGUIContent, currentMode);
            
            if (EditorGUI.EndChangeCheck())
            {
                materialEditor.RegisterPropertyChangeUndo($"Edit {material.name} (Wrap Mode)");
                wrapProp.floatValue = (float)newMode;
            }
            EditorGUI.showMixedValue = false;
            
            // Draw the Gradient bar
            EditorGUI.BeginChangeCheck();
            Gradient updatedGradient = EditorGUILayout.GradientField("Gradient", m_Gradient);

            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(material, $"Edit {material.name} (Gradient Overlay)");
            m_Gradient = updatedGradient;
            SaveGradientToMaterial(material, m_Gradient);
        }

        private void DrawProperty(MaterialEditor materialEditor, MaterialProperty[] properties, 
            string propName, GUIContent content)
        {
            MaterialProperty prop = FindProperty(propName, properties);
            if (prop != null) materialEditor.ShaderProperty(prop, content);
        }

        private void SaveGradientToMaterial(Material material, Gradient gradient)
        {
            // Bake all 8 keys into the material for the shader
            for (int i = 0; i < m_kMaxGradKeys; i++)
            {
                string propName = $"{m_kGradKeyPrefix}{i}";
                if (!material.HasProperty(propName)) continue;
                
                Color sampled = gradient.Evaluate(i / (float)(m_kMaxGradKeys - 1));
                material.SetColor(propName, sampled);
            }
            EditorUtility.SetDirty(material);
            
            // Save exact key count, positions, and mode into material metadata
            string assetPath = AssetDatabase.GetAssetPath(material);
            AssetImporter importer = AssetImporter.GetAtPath(assetPath);
            if (importer == null) return;

            Undo.RecordObject(importer, $"Apply gradient to {material.name}");
            
            importer.userData = JsonUtility.ToJson(GradientData.FromGradient(gradient));
            EditorUtility.SetDirty(importer);
            
            m_bPendingReimport = true;
        }
        
        private void FlushPendingReimport(Material material)
        {
            if (!m_bPendingReimport || material == null) return;
            m_bPendingReimport = false;
            
            string assetPath = AssetDatabase.GetAssetPath(material);
            if (string.IsNullOrEmpty(assetPath)) return;

            EditorApplication.delayCall += () =>
            {
                AssetImporter importer = AssetImporter.GetAtPath(assetPath);
                importer?.SaveAndReimport();
            };
        }
        
        private void LoadGradientFromMaterial(Material material)
        {
            // Try restoring exact keys from material metadata first
            string assetPath = AssetDatabase.GetAssetPath(material);
            AssetImporter importer = AssetImporter.GetAtPath(assetPath);
            if (importer != null && !string.IsNullOrEmpty(importer.userData))
            {
                GradientData data = JsonUtility.FromJson<GradientData>(importer.userData);
                if (data != null)
                {
                    m_Gradient = data.ToGradient();
                    return;
                }
            }
            
            // Otherwise, reconstruct the full 8-key gradient from material colors
            for (int i = 0; i < m_kMaxGradKeys; i++)
            {
                float t = i / (float)(m_kMaxGradKeys - 1);
                string propName = $"{m_kGradKeyPrefix}{i}";
                Color col = material.HasProperty(propName) ? material.GetColor(propName) : Color.white;

                m_ColorKeys[i] = new GradientColorKey(col, t);
                m_AlphaKeys[i] = new GradientAlphaKey(col.a, t);
            }
            m_Gradient.SetKeys(m_ColorKeys, m_AlphaKeys);
        }
    }
}
#endif
