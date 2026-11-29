using System;
using System.Collections;
using UnityEngine;

namespace Pawnshop.Runtime.UI
{
    /// <summary>
    /// 背景音乐播放器，挂在 GameUI 上。
    /// - 两个 AudioSource 交替使用：切歌时旧的淡出、新的淡入（交叉淡化），不会突然断掉。
    /// - 选中的曲目记在 PlayerPrefs 里，下次打开游戏接着放同一首。
    /// - 曲子是 Streaming 导入的（见 Editor/Tools/AudioImportSettings），不占一整首的内存。
    /// - 只在主菜单播放：<see cref="Resume"/> 淡入（第一次调用时开始播放），<see cref="Pause"/> 淡出后暂停，
    ///   回到主菜单时从暂停的位置接着放。由 GameUIRoot 在显示 / 隐藏主菜单时调用。
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        [Serializable]
        public sealed class Track
        {
            public string title = "";
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 1f;
        }

        private const string PrefKey = "Pawnshop.MusicTrack";
        private const string VolumeKey = "Pawnshop.MusicVolume";

        public static MusicPlayer Instance { get; private set; }

        [SerializeField] private Track[] tracks = Array.Empty<Track>();
        [Range(0f, 1f)] [SerializeField] private float volume = 0.45f;
        [SerializeField, Min(0f)] private float fadeSeconds = 1.2f;

        private AudioSource[] _sources;
        private int _active; // 当前正在放的是 _sources[_active]
        private Coroutine _fade;
        private int _startIndex;
        private bool _paused;

        /// <summary>切歌后触发，参数是新曲目的序号。</summary>
        public event Action<int> TrackChanged;

        public int TrackCount => tracks.Length;

        /// <summary>总音量 0~1，立即生效（淡入淡出中也会跟着变），并记在 PlayerPrefs。</summary>
        public float Volume
        {
            get => volume;
            set
            {
                volume = Mathf.Clamp01(value);
                try { PlayerPrefs.SetFloat(VolumeKey, volume); } catch { /* 存不了只影响下次启动 */ }
                if (_fade == null && !_paused && CurrentIndex >= 0) _sources[_active].volume = TargetVolume(CurrentIndex);
            }
        }

        public int CurrentIndex { get; private set; } = -1;
        /// <summary>当前曲名；还没开始播放时（Start 之前）返回将要播放的那首，界面初始化时就能显示。</summary>
        public string CurrentTitle
        {
            get
            {
                int i = CurrentIndex >= 0 ? CurrentIndex : _startIndex;
                return i >= 0 && i < tracks.Length ? tracks[i].title : "";
            }
        }

        private void Awake()
        {
            Instance = this;
            _sources = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.priority = 0; // 音乐优先级最高，音效多的时候不会被挤掉
                source.volume = 0f;
                _sources[i] = source;
            }

            int saved = 0;
            try { saved = PlayerPrefs.GetInt(PrefKey, 0); } catch { /* 读不到就从第一首开始 */ }
            _startIndex = tracks.Length > 0 ? Mathf.Clamp(saved, 0, tracks.Length - 1) : -1;
            try { volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, volume)); } catch { /* 用默认音量 */ }
        }

        /// <summary>开始或继续播放（淡入）。</summary>
        public void Resume()
        {
            if (CurrentIndex < 0)
            {
                _paused = false;
                if (_startIndex >= 0) Play(_startIndex, fadeIn: true);
                return;
            }
            if (!_paused) return;
            _paused = false;
            var source = _sources[_active];
            source.UnPause();
            if (!source.isPlaying) source.Play();
            StartFade(null, source, TargetVolume(CurrentIndex), fadeSeconds);
        }

        /// <summary>淡出后暂停，下次 <see cref="Resume"/> 从这里接着放。</summary>
        public void Pause()
        {
            if (CurrentIndex < 0 || _paused) return;
            _paused = true;
            StartFade(_sources[_active], null, 0f, fadeSeconds);
        }

        private float TargetVolume(int index) => volume * tracks[index].volume;

        private void StartFade(AudioSource from, AudioSource to, float targetVolume, float duration)
        {
            if (_fade != null) StopCoroutine(_fade);
            // 上一次淡化被打断时，没在用的那个音源直接停掉，避免两首叠在一起
            foreach (var s in _sources)
                if (s != from && s != to && s.isPlaying) { s.Stop(); s.volume = 0f; }
            _fade = StartCoroutine(Fade(from, to, targetVolume, duration));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>切到下一首（循环）。</summary>
        public void Next()
        {
            if (tracks.Length == 0) return;
            int current = CurrentIndex >= 0 ? CurrentIndex : _startIndex;
            Play((current + 1) % tracks.Length, fadeIn: true);
        }

        public void Play(int index, bool fadeIn)
        {
            if (index < 0 || index >= tracks.Length || tracks[index].clip == null) return;
            if (index == CurrentIndex && _sources[_active].isPlaying) return;

            var from = CurrentIndex >= 0 ? _sources[_active] : null;
            _active = CurrentIndex >= 0 ? 1 - _active : _active;
            var to = _sources[_active];
            to.clip = tracks[index].clip;
            to.volume = 0f;
            CurrentIndex = index;
            try { PlayerPrefs.SetInt(PrefKey, index); } catch { /* 存不了就算了，只影响下次启动 */ }

            if (_paused)
            {
                // 暂停中换了曲目：只换好，等回到主菜单再放
                if (from != null) { from.Stop(); from.volume = 0f; }
            }
            else
            {
                to.Play();
                StartFade(from, to, TargetVolume(index), fadeIn ? fadeSeconds : 0f);
            }
            TrackChanged?.Invoke(index);
        }

        /// <summary>from 从当前音量淡到 0（淡完后：是当前曲目且处于暂停就 Pause，否则 Stop），to 从当前音量淡到 targetVolume。</summary>
        private IEnumerator Fade(AudioSource from, AudioSource to, float targetVolume, float duration)
        {
            float fromStart = from != null ? from.volume : 0f;
            float toStart = to != null ? to.volume : 0f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                // 淡入当前曲目时每帧重新取目标音量：淡入过程中拖音量条也能立刻听到变化
                if (to != null && to == _sources[_active] && !_paused) targetVolume = TargetVolume(CurrentIndex);
                if (to != null) to.volume = Mathf.Lerp(toStart, targetVolume, k);
                if (from != null) from.volume = fromStart * (1f - k);
                yield return null;
            }
            if (to != null) to.volume = targetVolume;
            if (from != null && from != to)
            {
                from.volume = 0f;
                if (from == _sources[_active] && _paused) from.Pause();
                else from.Stop();
            }
            _fade = null;
        }
    }
}
