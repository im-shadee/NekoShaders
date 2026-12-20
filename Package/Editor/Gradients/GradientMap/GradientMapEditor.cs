#if UNITY_EDITOR
using System;
using NekoShaders.Runtime.Gradients;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace NekoShaders.Editor.Gradients.GradientMap
{
    public class GradientMapEditor : ShaderGUI
    {
        private const string m_kGradKeyPrefix = "_Key"; // Prefix of the hidden key variables in the blackboard (e.g. Key #1 => Key0).
    
        private const string m_kLitShaderType =
            "UnityEditor.Rendering.Universal.ShaderGUI.LitShader, Unity.RenderPipelines.Universal.Editor";

        private const int m_kMaxGradKeys = 8;

        private readonly ShaderGUI m_LitShader = null;
        private Material m_LastTarget = null;
        private bool m_bRefreshGradient = false; // Whether to refresh the gradient (e.g. after undo/redo)
        private bool m_bPendingReimport = false; // Deferred reimport flag to avoid lag while dragging
        private bool m_bShowGradientMap = true; // Whether the foldout is collapsed or visible

        private Gradient m_Gradient = new Gradient();
        private readonly GradientColorKey[] m_ColorKeys = new GradientColorKey[m_kMaxGradKeys];
        private readonly GradientAlphaKey[] m_AlphaKeys = new GradientAlphaKey[m_kMaxGradKeys];

        public GradientMapEditor()
        {
            // Access LitShader and instantiate it using reflection
            Type litShaderType = Type.GetType(m_kLitShaderType);
            if (litShaderType != null) m_LitShader = Activator.CreateInstance(litShaderType) as ShaderGUI;
            
            Undo.undoRedoPerformed += OnUndoRedo;
        }
        
        // Unsubscribe from undoRedoPerformed event on GC collection
        ~GradientMapEditor()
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
            
            // Draw the gradient map section
            DrawGradientMap(material, materialEditor, properties);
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
        
        private void DrawGradientMap(Material material, MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            CoreEditorUtils.DrawSplitter();
            m_bShowGradientMap = CoreEditorUtils.DrawHeaderFoldout("Gradient Map Settings", m_bShowGradientMap);
            if (!m_bShowGradientMap) return; // Only draw fields when the foldout is active
            
            EditorGUILayout.Space(10);
            
            // Draw the Gradient bar
            EditorGUI.BeginChangeCheck();
            Gradient updatedGradient = EditorGUILayout.GradientField("Gradient", m_Gradient);

            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(material, $"Edit {material.name} (Gradient Map)");
            m_Gradient = updatedGradient;
            SaveGradientToMaterial(material, m_Gradient);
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
