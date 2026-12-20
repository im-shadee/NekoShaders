using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class GradientOverlayScroll : MonoBehaviour
{
    private const string m_kOffsetPropName = "_GradOffset";
    private static readonly int m_OffsetId = Shader.PropertyToID(m_kOffsetPropName);

    private MaterialPropertyBlock m_PropertyBlock = null;
    private readonly List<int> m_TargetMaterialIndices = new List<int>();
    
    private Renderer m_Renderer = null;
    private float m_CurrentOffset = 0f;
    
    [SerializeField, Tooltip("The speed at which to offset the gradient.")]
    private float m_ScrollSpeed = 0.5f;
    
    private void Awake()
    {
        m_Renderer = GetComponent<Renderer>();
        m_PropertyBlock = new MaterialPropertyBlock();
        
        Material[] shared = m_Renderer.sharedMaterials;
        for (int i = 0; i < shared.Length; i++)
        {
            Material material = shared[i];
            if (material != null && material.HasProperty(m_OffsetId))
            {
                m_TargetMaterialIndices.Add(i);
            }
        }
    }

    private void Update()
    {
        if (Mathf.Approximately(m_ScrollSpeed, 0f)) return;
        
        m_CurrentOffset += m_ScrollSpeed * Time.deltaTime;
        ApplyOffset();
    }

    private void ApplyOffset()
    {
        foreach (int materialIndex in m_TargetMaterialIndices)
        {
            m_Renderer.GetPropertyBlock(m_PropertyBlock, materialIndex);
            m_PropertyBlock.SetFloat(m_OffsetId, m_CurrentOffset);
            m_Renderer.SetPropertyBlock(m_PropertyBlock, materialIndex);
        }
    }
}
