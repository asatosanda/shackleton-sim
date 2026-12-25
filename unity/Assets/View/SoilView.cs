using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>Gives the ground shader a map of the soil changes around the rover.</summary>
    public sealed class SoilView : MonoBehaviour
    {
        const int Side = 1024, RecenterPoints = 256;
        const float SecondsBetweenUploads = 0.05f;

        public Session Session;

        readonly float[] heights = new float[Side * Side];
        Texture2D texture;
        SoilLayer shown;
        int version, firstCol, firstRow;
        float lastUpload;

        void Start()
        {
            texture = new Texture2D(Side, Side, TextureFormat.RFloat, false, true) { filterMode = FilterMode.Point };
            texture.SetPixelData(heights, 0);
            texture.Apply(false);
            Shader.SetGlobalTexture("_SoilMap", texture);
        }

        void LateUpdate()
        {
            SoilLayer soil = Session.Soil;
            if (soil == null)
                return;
            int col = SoilLayer.Index(Session.State.X) - Side / 2, row = SoilLayer.Index(Session.State.Y) - Side / 2;
            bool restart = soil != shown || Mathf.Abs(col - firstCol) > RecenterPoints || Mathf.Abs(row - firstRow) > RecenterPoints;
            if (!restart && (soil.Version == version || Time.time < lastUpload + SecondsBetweenUploads))
                return;
            if (restart)
            {
                System.Array.Clear(heights, 0, heights.Length);
                (shown, version, firstCol, firstRow) = (soil, 0, col, row);
                Shader.SetGlobalVector("_SoilMapPlace", new Vector4((float)(col * SoilLayer.Cell - TerrainView.StartX),
                    (float)(row * SoilLayer.Cell - TerrainView.StartY), (float)(1 / SoilLayer.Cell), Side));
            }
            soil.CopyTo(heights, Side, firstCol, firstRow, version);
            version = soil.Version;
            lastUpload = Time.time;
            texture.SetPixelData(heights, 0);
            texture.Apply(false);
        }
    }
}
