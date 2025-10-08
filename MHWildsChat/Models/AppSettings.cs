namespace MHWildsChat.Models
{
    public class AppSettings
    {
        /// <summary>
        /// Gets or sets the OpenAI API key.
        /// </summary>
        public string OpenAiApiKey { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the vision-specific model name.
        /// </summary>
        public string VisionModel { get; set; } = "gpt-4o-mini";

        /// <summary>
        /// Gets or sets the user's language setting.
        /// </summary>
        public string UserLanguage { get; set; } = "Japanese";

        /// <summary>
        /// Gets or sets a value indicating whether to translate messages in the same language.
        /// </summary>
        public bool TranslateSameLanguage { get; set; } = false;

        /// <summary>
        /// Gets or sets a value indicating whether to show the overlay.
        /// </summary>
        public bool ShowOverlay { get; set; } = false;

        /// <summary>
        /// Gets or sets the language for voice input.
        /// </summary>
        public string VoiceInputLanguage { get; set; } = "Japanese";

        /// <summary>
        /// Gets or sets the target language for voice translation.
        /// </summary>
        public string VoiceTargetLanguage { get; set; } = "English";

        /// <summary>
        /// Gets or sets the selected audio device number.
        /// </summary>
        public int SelectedAudioDeviceNumber { get; set; } = 0;

        /// <summary>
        /// Gets or sets the X coordinate for screen capture.
        /// </summary>
        public int CaptureX { get; set; }

        /// <summary>
        /// Gets or sets the Y coordinate for screen capture.
        /// </summary>
        public int CaptureY { get; set; }

        /// <summary>
        /// Gets or sets the width for screen capture.
        /// </summary>
        public int CaptureWidth { get; set; }

        /// <summary>
        /// Gets or sets the height for screen capture.
        /// </summary>
        public int CaptureHeight { get; set; }
    }
}
