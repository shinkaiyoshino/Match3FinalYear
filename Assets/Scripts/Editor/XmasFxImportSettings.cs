using UnityEditor;
using UnityEngine;

// Import rules so replacement art / audio "just works" when dropped into these folders:
//  Assets/Textures/XmasFX/*  -> Sprite, 1 world unit across (PPU = largest side), no mipmaps, clamped
//  Assets/SFX/Xmas/*         -> short SFX: decompress on load, mono
//  Assets/SFX/Music/*        -> music: streaming
public class XmasFxImportSettings : AssetPostprocessor
{
    const string TextureFolder = "Assets/Textures/XmasFX/";
    const string SfxFolder = "Assets/SFX/Xmas/";
    const string MusicFolder = "Assets/SFX/Music/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(TextureFolder))
            return;
        var importer = (TextureImporter)assetImporter;
        if (!importer.importSettingsMissing)
            return; // keep any change the user made by hand
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.GetSourceTextureWidthAndHeight(out int w, out int h);
        importer.spritePixelsPerUnit = Mathf.Max(1, Mathf.Max(w, h));
    }

    void OnPreprocessAudio()
    {
        var importer = (AudioImporter)assetImporter;
        if (!importer.importSettingsMissing)
            return;
        if (assetPath.StartsWith(SfxFolder))
        {
            importer.forceToMono = true;
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            importer.defaultSampleSettings = s;
        }
        else if (assetPath.StartsWith(MusicFolder))
        {
            var s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
            importer.defaultSampleSettings = s;
        }
    }
}
