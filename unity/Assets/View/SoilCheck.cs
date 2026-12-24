using System;
using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>
    /// Compares the soil shader, as this graphics card runs it, with the C# model. Runs when the
    /// page address contains check=soil, and writes the brightness curve to the console.
    /// </summary>
    public sealed class SoilCheck : MonoBehaviour
    {
        const int Side = 90;

        void Start()
        {
            if (!Application.absoluteURL.Contains("check=soil"))
                return;
            var target = new RenderTexture(Side, Side, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var material = new Material(Resources.Load<Shader>("SoilCheck"));
            var pixels = new Texture2D(Side, Side, TextureFormat.RGBAFloat, false, true);
            double worst = 0;
            string where = "";
            foreach (int azimuth in new[] { 0, 5, 45, 90, 135, 180 })
            {
                material.SetFloat("_Azimuth", azimuth * Mathf.Deg2Rad);
                Graphics.Blit(null, target, material);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Side, Side), 0, 0);
                RenderTexture.active = null;
                Color[] values = pixels.GetPixels();
                for (int e = 0; e < Side; e++)
                    for (int i = 0; i < Side; i++)
                    {
                        // Texel centers are at half degrees.
                        double a = (i + 0.5) * Math.PI / 180, b = (e + 0.5) * Math.PI / 180;
                        double cosPhase = Math.Cos(a) * Math.Cos(b) + Math.Sin(a) * Math.Sin(b) * Math.Cos(azimuth * Math.PI / 180);
                        double model = Hapke.RadianceFactor(Math.Cos(a), Math.Cos(b), cosPhase);
                        double drawn = values[e * Side + i].r;
                        if (Math.Abs(drawn - model) > worst)
                        {
                            worst = Math.Abs(drawn - model);
                            where = $"incidence {i + 0.5}, emission {e + 0.5}, azimuth {azimuth}";
                        }
                        if (i == 30 && azimuth % 180 == 0 && e % 5 == 0)
                            Debug.Log(FormattableString.Invariant($"soil,{azimuth},{e + 0.5},{drawn:R},{model:R}"));
                    }
            }
            Debug.Log(FormattableString.Invariant($"Soil check: largest difference {worst:E2} in radiance factor, at {where}"));
        }
    }
}
