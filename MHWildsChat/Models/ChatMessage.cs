namespace MHWildsChat.Models
{
    public class ChatMessage
    {
        public string OriginalText { get; set; } = string.Empty;
        public string TranslatedText { get; set; } = string.Empty;
        public string DetectedLanguage { get; set; } = string.Empty; // ŒŸo‚³‚ê‚½Œ¾Œê
        public DateTime Timestamp { get; set; }
        public bool IsFromGame { get; set; }
    }
}
