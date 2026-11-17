"""
生成 TextMeshPro 字体资产用的字符集文件 charset_cn.txt：
  ASCII 可见字符 + GB2312 符号区（中文标点、全角字符等）+ GB2312 一级常用汉字（3755 个）
  + 项目源码 / 配置中实际出现过的所有字符（保证游戏里的字一个不漏）。

用法：python gen_charset.py
"""
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(PROJECT, "Assets", "_Project", "Art", "Fonts", "charset_cn.txt")
SCAN_DIRS = [os.path.join(PROJECT, "Assets", "_Project")]
SCAN_EXT = {".cs", ".asset", ".json", ".txt", ".md"}


def gb2312_range(row_start, row_end):
    chars = []
    for hi in range(row_start, row_end + 1):
        for lo in range(0xA1, 0xFF):
            try:
                chars.append(bytes([hi, lo]).decode("gb2312"))
            except UnicodeDecodeError:
                pass
    return chars


def scan_project():
    found = set()
    for root_dir in SCAN_DIRS:
        for root, _, files in os.walk(root_dir):
            for name in files:
                if os.path.splitext(name)[1].lower() not in SCAN_EXT or name == os.path.basename(OUT):
                    continue
                try:
                    with open(os.path.join(root, name), encoding="utf-8") as f:
                        text = f.read()
                except (UnicodeDecodeError, OSError):
                    continue
                # Unity 序列化的 .asset 中文会写成 \uXXXX 转义
                for m in re.finditer(r"\\u([0-9a-fA-F]{4})", text):
                    found.add(chr(int(m.group(1), 16)))
                found.update(ch for ch in text if ord(ch) > 0x7F)
    return found


def main():
    ascii_chars = [chr(c) for c in range(0x20, 0x7F)]
    symbols = gb2312_range(0xA1, 0xA9)   # 中文标点、全角 ASCII、日文假名、希腊字母、制表符等
    level1 = gb2312_range(0xB0, 0xD7)    # 一级常用汉字
    project_chars = scan_project()

    ordered, seen = [], set()
    for ch in ascii_chars + symbols + level1 + sorted(project_chars):
        # 全角空格 　 在 Python 里 isprintable() 为 False，但界面文字大量用它对齐，必须保留
        if ch in seen or ch in "\r\n\t﻿" or not ch.isprintable() and ch not in " 　":
            continue
        seen.add(ch)
        ordered.append(ch)

    extra = [ch for ch in sorted(project_chars) if ch not in set(ascii_chars + symbols + level1)]
    with open(OUT, "w", encoding="utf-8") as f:
        f.write("".join(ordered))

    print(f"ASCII {len(ascii_chars)} + 符号 {len(symbols)} + 一级汉字 {len(level1)} + 项目额外字符 {len(extra)}")
    print(f"合计 {len(ordered)} 个字符 -> {OUT}")
    if extra:
        print("项目中用到但不在常用字表里的字符：", "".join(extra))


if __name__ == "__main__":
    main()
