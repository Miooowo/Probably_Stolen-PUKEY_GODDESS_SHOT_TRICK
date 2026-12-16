using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SaturdayTrick
{
    internal sealed class WebpTextures
    {
        private const string IndexFile = "WebpTextures.txt";
        private const string Prefix = "Textures/Items/";

        private readonly Dictionary<string, Sprite> owned = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private LoadedMod owner;

        internal void Release()
        {
            foreach (var pair in owned)
            {
                if (owner != null && owner.Sprites.TryGetValue(pair.Key, out var current) &&
                    ReferenceEquals(current, pair.Value))
                    owner.Sprites.Remove(pair.Key);
                var sprite = pair.Value;
                if (sprite == null) continue;
                var texture = sprite.texture;
                Object.Destroy(sprite);
                if (texture != null) Object.Destroy(texture);
            }
            owned.Clear();
            owner = null;
        }

        internal void Load(LoadedMod mod, ModLog log)
        {
            if (!ReferenceEquals(owner, mod)) Release();
            owner = mod;
            string index;
            try { index = ModHelper.ReadModFileText(ModEntry.Id, IndexFile); }
            catch (Exception ex) { log.Warning("[WebP] Cannot read texture list: " + ex.Message); return; }
            if (string.IsNullOrWhiteSpace(index)) { log.Warning("[WebP] Texture list is missing or empty."); return; }

            int count = 0, expected = 0;
            foreach (var line in index.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string key = line.Trim();
                if (key.Length == 0) continue;
                expected++;
                if (!ValidKey(key))
                {
                    log.Warning("[WebP] Ignoring invalid texture key: " + key);
                    continue;
                }

                if (owned.TryGetValue(key, out var loaded) && loaded != null)
                {
                    mod.Sprites[key] = loaded;
                    count++;
                    continue;
                }

                Texture2D texture = null;
                Sprite sprite = null;
                try
                {
                    byte[] data = ModHelper.ReadModFileBytes(ModEntry.Id, Prefix + key + ".webp");
                    if (data == null) throw new InvalidOperationException("File not found.");
                    CheckStillImage(data);
                    byte[] pixels = WebpLossless.Decode(data, out int width, out int height);
                    if (width <= 0 || height <= 0 || width > 4096 || height > 4096 ||
                        pixels == null || pixels.Length != checked(width * height * 4))
                        throw new InvalidOperationException("Invalid RGBA dimensions.");

                    // Decoders return top-left first; Unity texture uploads start at bottom-left.
                    int stride = width * 4;
                    var row = new byte[stride];
                    for (int y = 0; y < height / 2; y++)
                    {
                        int top = y * stride, bottom = (height - 1 - y) * stride;
                        Buffer.BlockCopy(pixels, top, row, 0, stride);
                        Buffer.BlockCopy(pixels, bottom, pixels, top, stride);
                        Buffer.BlockCopy(row, 0, pixels, bottom, stride);
                    }

                    texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    texture.name = key;
                    texture.filterMode = FilterMode.Point;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    texture.LoadRawTextureData(pixels);
                    // Item shape calculation may inspect pixels later.
                    texture.Apply(false, false);
                    sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100f);
                    if (sprite == null) throw new InvalidOperationException("Unity could not create the sprite.");
                    sprite.name = key;
                    owned[key] = sprite;
                    mod.Sprites[key] = sprite;
                    count++;
                }
                catch (Exception ex)
                {
                    if (sprite != null) Object.Destroy(sprite);
                    if (texture != null) Object.Destroy(texture);
                    log.Warning("[WebP] " + key + ": " + ex.Message);
                }
            }

            log.Log("[WebP] Loaded " + count + "/" + expected + " item sprites from WebP.");
        }

        private static void CheckStillImage(byte[] b)
        {
            if (b.Length < 25 || b.Length > 16 * 1024 * 1024 || !Tag(b, 0, "RIFF") || !Tag(b, 8, "WEBP"))
                throw new InvalidOperationException("Invalid WebP container.");

            int pos = 12;
            bool found = false;
            while (pos + 8 <= b.Length)
            {
                int n = b[pos + 4] | b[pos + 5] << 8 | b[pos + 6] << 16 | b[pos + 7] << 24;
                int start = pos + 8;
                if (n < 0 || n > b.Length - start) throw new InvalidOperationException("Truncated WebP chunk.");
                if (Tag(b, pos, "VP8X"))
                {
                    if (n < 10 || (b[start] & 2) != 0) throw new NotSupportedException("Animated WebP is not a still texture.");
                    CheckSize(1 + Read24(b, start + 4), 1 + Read24(b, start + 7));
                }
                else if (Tag(b, pos, "VP8 "))
                {
                    if (n < 10 || b[start + 3] != 0x9d || b[start + 4] != 1 || b[start + 5] != 0x2a)
                        throw new InvalidOperationException("Invalid VP8 header.");
                    CheckSize((b[start + 6] | b[start + 7] << 8) & 0x3fff,
                              (b[start + 8] | b[start + 9] << 8) & 0x3fff);
                    found = true;
                }
                else if (Tag(b, pos, "VP8L"))
                {
                    if (n < 5 || b[start] != 0x2f) throw new InvalidOperationException("Invalid VP8L header.");
                    int dimensions = Read24(b, start + 1) | b[start + 4] << 24;
                    CheckSize(1 + (dimensions & 0x3fff), 1 + ((dimensions >> 14) & 0x3fff));
                    found = true;
                }
                else if (Tag(b, pos, "ANIM") || Tag(b, pos, "ANMF"))
                    throw new NotSupportedException("Animated WebP is not a still texture.");

                pos = start + n + (n & 1);
            }
            if (!found || pos != b.Length) throw new InvalidOperationException("Missing image data or invalid chunk padding.");
        }

        private static int Read24(byte[] b, int i) => b[i] | b[i + 1] << 8 | b[i + 2] << 16;
        private static bool Tag(byte[] b, int i, string tag) =>
            b[i] == tag[0] && b[i + 1] == tag[1] && b[i + 2] == tag[2] && b[i + 3] == tag[3];

        private static void CheckSize(int width, int height)
        {
            if (width <= 0 || height <= 0 || width > 4096 || height > 4096)
                throw new NotSupportedException("WebP dimensions exceed the 4096 pixel limit.");
        }

        private static bool ValidKey(string key)
        {
            foreach (char c in key)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') &&
                    !(c >= '0' && c <= '9') && c != '_' && c != '-')
                    return false;
            return true;
        }
    }
}
