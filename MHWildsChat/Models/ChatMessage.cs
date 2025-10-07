namespace MHWildsChat.Models
{
    public class ChatMessage
    {
        public string OriginalText { get; set; } = string.Empty;
        public string TranslatedText { get; set; } = string.Empty;
        public string DetectedLanguage { get; set; } = string.Empty; // 検出された言語
        public DateTime Timestamp { get; set; }
        public bool IsFromGame { get; set; }
        public int TextX { get; set; } = 0; // テキストのX座標（キャプチャ領域内での相対位置）
        public int TextY { get; set; } = 0; // テキストのY座標（キャプチャ領域内での相対位置）
        public int TextWidth { get; set; } = 0; // テキストの幅
        public int TextHeight { get; set; } = 0; // テキストの高さ
    }
}
