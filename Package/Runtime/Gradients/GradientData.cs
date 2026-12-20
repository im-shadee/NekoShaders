using System;
using UnityEngine;

namespace NekoShaders.Runtime.Gradients
{
    [Serializable]
    public class GradientData
    {
        [Serializable]
        private struct SerializableColorKey
        {
            public Color color;
            public float time;
        }

        [Serializable]
        private struct SerializableAlphaKey
        {
            public float alpha;
            public float time;
        }
        
        [SerializeField] private SerializableColorKey[] m_ColorKeys;
        [SerializeField] private SerializableAlphaKey[] m_AlphaKeys;
        [SerializeField] private GradientMode m_Mode;

        public static GradientData FromGradient(Gradient gradient)
        {
            GradientColorKey[] srcColorKeys = gradient.colorKeys;
            GradientAlphaKey[] srcAlphaKeys = gradient.alphaKeys;

            SerializableColorKey[] colorKeys = new SerializableColorKey[srcColorKeys.Length];
            for (int i = 0; i < srcColorKeys.Length; i++)
            {
                colorKeys[i] = new SerializableColorKey
                {
                    color = srcColorKeys[i].color,
                    time = srcColorKeys[i].time
                };
            }

            SerializableAlphaKey[] alphaKeys = new SerializableAlphaKey[srcAlphaKeys.Length];
            for (int i = 0; i < srcAlphaKeys.Length; i++)
            {
                alphaKeys[i] = new SerializableAlphaKey
                {
                    alpha = srcAlphaKeys[i].alpha,
                    time = srcAlphaKeys[i].time
                };
            }

            return new GradientData
            {
                m_ColorKeys = colorKeys,
                m_AlphaKeys = alphaKeys,
                m_Mode = gradient.mode
            };
        }

        public Gradient ToGradient()
        {
            GradientColorKey[] colorKeys = m_ColorKeys != null
                ? new GradientColorKey[m_ColorKeys.Length]
                : Array.Empty<GradientColorKey>();

            for (int i = 0; i < colorKeys.Length; i++)
            {
                if (m_ColorKeys != null) colorKeys[i] = new GradientColorKey(m_ColorKeys[i].color, m_ColorKeys[i].time);
            }

            GradientAlphaKey[] alphaKeys = m_AlphaKeys != null
                ? new GradientAlphaKey[m_AlphaKeys.Length]
                : Array.Empty<GradientAlphaKey>();

            for (int i = 0; i < alphaKeys.Length; i++)
            {
                if (m_AlphaKeys != null) alphaKeys[i] = new GradientAlphaKey(m_AlphaKeys[i].alpha, m_AlphaKeys[i].time);
            }

            Gradient gradient = new Gradient
            {
                mode = m_Mode
            };
            gradient.SetKeys(colorKeys, alphaKeys);
            return gradient;
        }
    }
}
