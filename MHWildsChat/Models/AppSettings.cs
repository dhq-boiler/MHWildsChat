namespace MHWildsChat.Models
{
    public class AppSettings
    {
        public string OpenAiApiKey { get; set; } = string.Empty;
        public string OpenAiModel { get; set; } = "gpt-4o-mini"; // デフォルトを廉価モデルに
        public string VisionModel { get; set; } = "gpt-4o-mini"; // Vision専用モデル設定
        public string UserLanguage { get; set; } = "Japanese"; // ユーザーの言語設定
        public bool TranslateSameLanguage { get; set; } = false; // 同じ言語も翻訳するか
        public bool ShowOverlay { get; set; } = false; // オーバーレイ表示
        public int CaptureX { get; set; }
        public int CaptureY { get; set; }
        public int CaptureWidth { get; set; }
        public int CaptureHeight { get; set; }
    }
}
