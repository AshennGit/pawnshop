using UnityEngine;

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
    /// 用几个 AudioSource 轮流播放：每个声音可以单独设置音高（随机微调音高，连点时不会听起来像复读机），
    /// 而 PlayOneShot 共用一个 AudioSource 的 pitch，做不到这一点。
    /// </summary>
    public sealed class UISound : MonoBehaviour
    {
        public static UISound Instance { get; private set; }

        [SerializeField] private AudioClip hover;
        [SerializeField] private AudioClip press;
        [SerializeField] private AudioClip release;
        [SerializeField] private AudioClip deny;
        [SerializeField] private AudioClip moneyUp;
        [SerializeField] private AudioClip moneyDown;

        [Range(0f, 1f)] [SerializeField] private float volume = 0.8f;
        [Range(0f, 1f)] [SerializeField] private float hoverVolume = 0.35f;
        [Tooltip("每次播放随机偏移的音高比例")]
        [Range(0f, 0.2f)] [SerializeField] private float pitchJitter = 0.05f;
        [Tooltip("悬停音的最短间隔（秒），鼠标快速划过一排按钮时不会糊成一片")]
        [SerializeField] private float hoverCooldown = 0.05f;

        private const int VoiceCount = 6;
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
                volumeScale *= hoverVolume;
            }

            var clip = GetClip(type);
            if (clip == null) return;

            var voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.clip = clip;
            voice.volume = volume * volumeScale;
            voice.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
            voice.Play();
        }

        private AudioClip GetClip(UISoundType type) => type switch
        {
            UISoundType.Hover => hover,
            UISoundType.Press => press,
            UISoundType.Release => release,
            UISoundType.Deny => deny,
            UISoundType.MoneyUp => moneyUp,
            UISoundType.MoneyDown => moneyDown,
            _ => null,
        };
    }
}
