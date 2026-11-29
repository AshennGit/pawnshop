using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Pawnshop.Runtime.UI
{
    public enum UISoundType
    {
        Hover,
        Press,
        Release,
        Deny,
        MoneyUp,
        MoneyDown,
    }

    /// <summary>
    /// UI 音效播放器，挂在 Canvas 上。
    /// - 每种声音可以配几个变体，播放时随机挑一个（不和上一次重复），再随机微调音高，连点时不会像复读机。
    /// - 同一组素材靠不同的基础音高和音量区分用途：按钮按下和松开用同一组木头敲击声，
    ///   松开时音高更高、音量更小，两声连起来就是「嗒嗒」。
    /// - 用几个 AudioSource 轮流播放：每个声音能单独设置音高，PlayOneShot 共用一个 AudioSource 的 pitch 做不到。
    /// </summary>
    public sealed class UISound : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("变体，播放时随机挑一个")]
            public AudioClip[] clips = Array.Empty<AudioClip>();
            [Range(0f, 1f)] public float volume = 1f;
            [Range(0.3f, 3f)] public float pitch = 1f;

            [NonSerialized] public int LastIndex = -1;
        }

        public static UISound Instance { get; private set; }

        [SerializeField] private Entry hoverSound = new Entry();
        [SerializeField] private Entry pressSound = new Entry();
        [SerializeField] private Entry releaseSound = new Entry();
        [SerializeField] private Entry denySound = new Entry();
        [SerializeField] private Entry moneyUpSound = new Entry();
        [SerializeField] private Entry moneyDownSound = new Entry();

        // 旧版界面的单个音效（字段名和旧版一致，旧 Prefab 里的引用还能读出来）；对应的 Entry 没配素材时用它
        [SerializeField, HideInInspector] private AudioClip hover;
        [SerializeField, HideInInspector] private AudioClip press;
        [SerializeField, HideInInspector] private AudioClip release;
        [SerializeField, HideInInspector] private AudioClip deny;
        [SerializeField, HideInInspector] private AudioClip moneyUp;
        [SerializeField, HideInInspector] private AudioClip moneyDown;
        [SerializeField, HideInInspector] private float hoverVolume = 0.35f;

        [Tooltip("编辑器配置默认音效时写入的版本号；低于当前版本时编辑器会自动换成新的默认音效。改成 -1 可以防止自动覆盖手调的音效")]
        [SerializeField] private int presetVersion;

        [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;
        [Tooltip("每次播放随机偏移的音高比例")]
        [Range(0f, 0.2f)] [SerializeField] private float pitchJitter = 0.05f;
        [Tooltip("悬停音的最短间隔（秒），鼠标快速划过一排按钮时不会糊成一片")]
        [SerializeField] private float hoverCooldown = 0.05f;

        private const int VoiceCount = 8;
        private AudioSource[] _voices;
        private int _nextVoice;
        private float _lastHoverTime = -1f;

        private void Awake()
        {
            Instance = this;
            _voices = new AudioSource[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                _voices[i] = source;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>场景里没有 UISound 时静默忽略，方便 View 直接调用。</summary>
        public static void Play(UISoundType type, float volumeScale = 1f, float pitch = 1f)
        {
            if (Instance != null) Instance.PlayInternal(type, volumeScale, pitch);
        }

        private void PlayInternal(UISoundType type, float volumeScale, float pitch)
        {
            if (type == UISoundType.Hover)
            {
                if (Time.unscaledTime - _lastHoverTime < hoverCooldown) return;
                _lastHoverTime = Time.unscaledTime;
            }

            var entry = GetEntry(type);
            var clip = PickClip(entry);
            float entryVolume = entry.volume, entryPitch = entry.pitch;
            if (clip == null)
            {
                clip = GetLegacyClip(type);
                entryVolume = type == UISoundType.Hover ? hoverVolume : 1f;
                entryPitch = 1f;
            }
            if (clip == null) return;

            var voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.clip = clip;
            voice.volume = volume * entryVolume * volumeScale;
            voice.pitch = entryPitch * pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
            voice.Play();
        }

        private AudioClip GetLegacyClip(UISoundType type) => type switch
        {
            UISoundType.Hover => hover,
            UISoundType.Press => press,
            UISoundType.Release => release,
            UISoundType.Deny => deny,
            UISoundType.MoneyUp => moneyUp,
            UISoundType.MoneyDown => moneyDown,
            _ => null,
        };

        /// <summary>随机挑一个变体，尽量不和上一次相同。</summary>
        private static AudioClip PickClip(Entry entry)
        {
            var clips = entry.clips;
            if (clips == null || clips.Length == 0) return null;
            int index = Random.Range(0, clips.Length);
            if (clips.Length > 1 && index == entry.LastIndex) index = (index + 1 + Random.Range(0, clips.Length - 1)) % clips.Length;
            entry.LastIndex = index;
            return clips[index];
        }

        private Entry GetEntry(UISoundType type) => type switch
        {
            UISoundType.Hover => hoverSound,
            UISoundType.Press => pressSound,
            UISoundType.Release => releaseSound,
            UISoundType.Deny => denySound,
            UISoundType.MoneyUp => moneyUpSound,
            UISoundType.MoneyDown => moneyDownSound,
            _ => hoverSound,
        };
    }
}
