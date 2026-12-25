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
        readonly byte[] blocks = new byte[Side / SoilLayer.BlockSide * (Side / SoilLayer.BlockSide)];
        Texture2D texture, blockTexture;
        SoilLayer shown;
        int version, firstCol, firstRow;
        float lastUpload;

        void Start()
        {
            texture = new Texture2D(Side, Side, TextureFormat.RFloat, false, true) { filterMode = FilterMode.Point };
            const int blockCount = Side / SoilLayer.BlockSide;
            blockTexture = new Texture2D(blockCount, blockCount, TextureFormat.R8, false, true) { filterMode = FilterMode.Point };
            Upload();
            Shader.SetGlobalTexture("_SoilMap", texture);
            Shader.SetGlobalTexture("_SoilBlocks", blockTexture);
        }

        void Upload()
        {
            texture.SetPixelData(heights, 0);
            texture.Apply(false);
            blockTexture.SetPixelData(blocks, 0);
            blockTexture.Apply(false);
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
                System.Array.Clear(blocks, 0, blocks.Length);
                (shown, version, firstCol, firstRow) = (soil, 0, col, row);
                Shader.SetGlobalVector("_SoilMapPlace", new Vector4((float)(col * SoilLayer.Cell - TerrainView.StartX),
                    (float)(row * SoilLayer.Cell - TerrainView.StartY), (float)(1 / SoilLayer.Cell), Side));
            }
            soil.CopyTo(heights, Side, firstCol, firstRow, version, blocks);
            version = soil.Version;
            lastUpload = Time.time;
            Upload();
        }
    }
}
