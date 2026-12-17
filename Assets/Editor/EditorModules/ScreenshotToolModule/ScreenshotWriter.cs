using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Game.ScreenshotTool
{
    internal static class ScreenshotWriter
    {
        /// <summary>
        /// Writes a render texture to a PNG. Goes through a plain copy first, so the result is the final, resolved image
        /// without alpha whatever the source texture was (multisampled, transparent clear colour).
        /// </summary>
        public static void SavePng(RenderTexture source, string path, bool flipVertically)
        {
            int width = source.width;
            int height = source.height;

            RenderTexture copy = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture previous = RenderTexture.active;
            Texture2D texture = null;

            try
            {
                Graphics.Blit(source, copy);
                RenderTexture.active = copy;

                texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);

                if (flipVertically)
                    FlipRows(texture, width, height);

                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(copy);
                if (texture != null)
                    Object.DestroyImmediate(texture);
            }
        }

        /// <summary>The next free path in <paramref name="folder"/>: "name.png", then "name_2.png", "name_3.png"...</summary>
        public static string UniquePath(string folder, string fileName)
        {
            string path = Path.Combine(folder, fileName);
            if (!File.Exists(path))
                return path;

            string name = Path.GetFileNameWithoutExtension(fileName);
            string extension = Path.GetExtension(fileName);
            for (int i = 2; ; i++)
            {
                path = Path.Combine(folder, $"{name}_{i}{extension}");
                if (!File.Exists(path))
                    return path;
            }
        }

        private static void FlipRows(Texture2D texture, int width, int height)
        {
            NativeArray<byte> data = texture.GetRawTextureData<byte>();
            int stride = width * 3;
            var row = new byte[stride];

            for (int y = 0; y < height / 2; y++)
            {
                int top = y * stride;
                int bottom = (height - 1 - y) * stride;
                NativeArray<byte>.Copy(data, top, row, 0, stride);
                NativeArray<byte>.Copy(data, bottom, data, top, stride);
                NativeArray<byte>.Copy(row, 0, data, bottom, stride);
            }
        }
    }
}
