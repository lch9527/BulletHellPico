using System;
using System.IO;
using UnityEngine;

namespace HandFleet.Tests
{
    // Size and folder for the explicit capture tests. By default they write their review renders into Docs/.
    // HANDFLEET_CAPTURE_SIZE=2560x1440 and HANDFLEET_CAPTURE_DIR=<folder> re-render them at store size into one folder,
    // and HANDFLEET_STORE_ART=1 adds the hero and icon views of the ship (VfxCaptureTests.CaptureJourney).
    static class CaptureOutput
    {
        public static bool StoreArt => Environment.GetEnvironmentVariable("HANDFLEET_STORE_ART") == "1";

        public static Vector2Int Size(int width, int height)
        {
            var value = Environment.GetEnvironmentVariable("HANDFLEET_CAPTURE_SIZE");
            var parts = string.IsNullOrEmpty(value) ? null : value.Split('x');
            return parts != null && parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h)
                ? new Vector2Int(w, h) : new Vector2Int(width, height);
        }

        public static string Folder(string docsFolder)
        {
            var value = Environment.GetEnvironmentVariable("HANDFLEET_CAPTURE_DIR");
            var folder = string.IsNullOrEmpty(value) ? Path.Combine(Application.dataPath, "../Docs", docsFolder) : value;
            Directory.CreateDirectory(folder);
            return folder;
        }

        public static void Render(Camera camera, string folder, string name, Vector2Int size)
        {
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = rt; camera.Render(); camera.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex); rt.Release(); UnityEngine.Object.Destroy(rt);
        }
    }
}
