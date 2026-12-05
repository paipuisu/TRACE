using UnityEngine;

namespace MazePuzzle
{
    // UI 全体で共通して使うカラーパレットの定数定義
    public static class DesignTokens
    {
        public static readonly Color Black = Hex(0x141414);
        public static readonly Color Bg = Hex(0x181818);
        public static readonly Color Editor = Hex(0x1F1F1F);
        public static readonly Color ActiveLine = Hex(0x33332F);
        public static readonly Color ErrorBg = Hex(0x361F20);
        public static readonly Color Line = Hex(0x565550);
        public static readonly Color Muted = Hex(0x777670);
        public static readonly Color Dim = Hex(0xA6A39E);
        public static readonly Color Ink = Hex(0xF0EFE9);
        public static readonly Color Blue = Hex(0x4B87F5);
        public static readonly Color SkyBlue = Hex(0x82C7FF);
        public static readonly Color StageGray = Hex(0x7B7B7B);
        public static readonly Color PassGreen = Hex(0x54FD81);
        public static readonly Color HintYellow = Hex(0xFFE547);
        public static readonly Color Red = Hex(0xF04B4D);
        public static readonly Color ReferencePath = Hex(0x9B9990);
        public static readonly Color LockedStageInk = new Color(0xF0 / 255f, 0xEF / 255f, 0xE9 / 255f, 0.48f);
        public static readonly Color LogoShadow = new Color(1f, 1f, 1f, 0.25f);

        // 16進数 RGB（例: 0x181818）を Unity の Color（0〜1）へ変換する
        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
    }
}
