"""
《边境补给站》UI 音效合成脚本（纯 numpy/scipy 合成，无外部素材，无版权问题）。

整体风格：沉闷、柔和、偏木质 / 金属垫片的手感（v2，v1 偏高频刺耳）。
做法：基频压到几百 Hz 以内、去掉高频噪声、所有声音过低通滤波、起音稍微放缓。

输出 44.1kHz / 16bit / 单声道 wav 到 Assets/_Project/Art/Audio：
- sfx_ui_hover      悬停：很轻的低频「噗」
- sfx_ui_press      按下：闷闷的「咚」
- sfx_ui_release    松开：短促的木质「笃」，和按下组成一次完整的按键声
- sfx_ui_deny       点了不可用的按钮：两下低沉的「嗡」
- sfx_money_up      进账：两声被捂住的「叮」
- sfx_money_down    出账：短促下沉音

用法：python gen_sfx.py [输出目录]
"""
import os
import sys
import wave

import numpy as np
from scipy.signal import butter, lfilter

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..", "Assets", "_Project", "Art", "Audio")
RNG = np.random.default_rng(7)  # 固定种子：每次生成结果一致


def t_axis(duration):
    return np.arange(int(SR * duration)) / SR


def sweep(f0, f1, duration, curve=3.0):
    """频率从 f0 指数式滑到 f1，返回相位累积后的正弦。"""
    t = t_axis(duration)
    freq = f1 + (f0 - f1) * np.exp(-curve * t / duration)
    phase = 2 * np.pi * np.cumsum(freq) / SR
    return np.sin(phase)


def decay(duration, rate):
    return np.exp(-rate * t_axis(duration))


def attack(x, ms):
    """柔化起音：前 ms 毫秒线性淡入（起音越硬听起来越「扎」）。"""
    x = x.copy()
    n = max(1, int(SR * ms / 1000))
    x[:n] *= np.linspace(0, 1, n)
    return x


def fade_out(x, ms=6):
    x = x.copy()
    n = int(SR * ms / 1000)
    x[-n:] *= np.linspace(1, 0, n)
    return x


def lowpass(x, cutoff, order=2):
    """巴特沃斯低通：沉闷感的关键，削掉 2kHz 以上让人觉得刺的成分。"""
    b, a = butter(order, cutoff / (SR / 2), btype="low")
    return lfilter(b, a, x)


def soft_noise(duration, rate, cutoff):
    """低通过的噪声：模拟「碰」的质感，但不发脆。"""
    return lowpass(RNG.standard_normal(int(SR * duration)), cutoff) * decay(duration, rate)


def normalize(x, peak):
    m = np.max(np.abs(x))
    return x * (peak / m) if m > 0 else x


def place(total, clip, start):
    out = np.zeros(int(SR * total))
    i = int(SR * start)
    n = min(len(clip), len(out) - i)
    out[i:i + n] += clip[:n]
    return out


def finish(x, peak, attack_ms=2, cutoff=None):
    if cutoff:
        x = lowpass(x, cutoff)
    return normalize(fade_out(attack(x, attack_ms)), peak)


# ---------------------------------------------------------------- 音色

def hover():
    d = 0.04
    x = sweep(520, 440, d) * np.sin(np.pi * t_axis(d) / d) ** 2  # 升余弦包络，很柔
    return finish(x, 0.18, attack_ms=0, cutoff=1200)


def press():
    d = 0.11
    body = sweep(240, 120, d, curve=5) * decay(d, 38)
    knock = soft_noise(d, 120, 700) * 0.5
    return finish(body + knock, 0.75, attack_ms=3, cutoff=1400)


def release():
    d = 0.07
    t = t_axis(d)
    body = sweep(430, 360, d, curve=4) * decay(d, 65)
    body += 0.25 * np.sin(2 * np.pi * 720 * t) * decay(d, 110)  # 一点木头的泛音
    knock = soft_noise(d, 200, 1200) * 0.3
    return finish(body + knock, 0.45, attack_ms=2, cutoff=1800)


def deny():
    def thud():
        d = 0.09
        s = sweep(130, 100, d)
        return np.tanh(s * 1.6) * decay(d, 22)  # 轻微削波 → 有点「嗡」，但不刺
    x = place(0.24, thud(), 0.0) + place(0.24, thud(), 0.12)
    return finish(x, 0.55, attack_ms=4, cutoff=600)


def muted_bell(freq, duration=0.4):
    """被捂住的铃：泛音少、衰减快，再过低通，听起来像隔着布敲金属片。"""
    t = t_axis(duration)
    partials = [(1.0, 1.0, 9), (2.0, 0.2, 16), (2.76, 0.08, 24)]
    return sum(a * np.sin(2 * np.pi * freq * r * t) * np.exp(-k * t) for r, a, k in partials)


def money_up():
    x = place(0.5, muted_bell(659), 0.0) + place(0.5, muted_bell(880), 0.08)  # E5 → A5，上行
    return finish(x, 0.45, attack_ms=3, cutoff=2200)


def money_down():
    d = 0.18
    x = sweep(300, 160, d, curve=2) * decay(d, 16)
    return finish(x, 0.4, attack_ms=4, cutoff=900)


SOUNDS = {
    "sfx_ui_hover": hover,
    "sfx_ui_press": press,
    "sfx_ui_release": release,
    "sfx_ui_deny": deny,
    "sfx_money_up": money_up,
    "sfx_money_down": money_down,
}


def write_wav(path, x):
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(pcm.tobytes())


def spectral_centroid(x):
    """频谱质心（Hz）：越低听起来越闷，用来和 v1 对比。"""
    spectrum = np.abs(np.fft.rfft(x))
    freqs = np.fft.rfftfreq(len(x), 1 / SR)
    return float(np.sum(freqs * spectrum) / np.sum(spectrum))


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for name, fn in SOUNDS.items():
        x = fn()
        write_wav(os.path.join(OUT_DIR, name + ".wav"), x)
        print(f"{name}.wav  {len(x) / SR * 1000:.0f} ms  峰值 {np.max(np.abs(x)):.2f}  频谱质心 {spectral_centroid(x):.0f} Hz")


if __name__ == "__main__":
    main()
