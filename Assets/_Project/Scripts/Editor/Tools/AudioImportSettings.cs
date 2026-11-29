using System;
using UnityEditor;
using UnityEngine;

namespace Pawnshop.Editor.Tools
{
    /// <summary>
    /// 音频自动导入设置：
    /// - Art/Audio/Music（背景音乐，几分钟长）：流式加载（Streaming），播放时边读边解码，不会把整首歌解压进内存，
    ///   也不会让加载场景卡一下；压成 Vorbis。
    /// - 其他短音效：加载时解压（Decompress On Load），播放没有解码开销、延迟最低。
    /// </summary>
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        private const string AudioFolder = "Assets/_Project/Art/Audio/";
        private const string MusicFolder = AudioFolder + "Music/";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioFolder, StringComparison.Ordinal)) return;

            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            bool music = assetPath.StartsWith(MusicFolder, StringComparison.Ordinal);

            if (music)
            {
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.6f; // 背景音乐 60% 质量听不出差别，体积小一半左右
                importer.loadInBackground = true;
                settings.preloadAudioData = false;
            }
            else
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.8f;
                settings.preloadAudioData = true;
            }
            importer.defaultSampleSettings = settings;
        }
    }
}
