using System.Drawing;
using System.Timers;
using MHWildsChat.Models;

namespace MHWildsChat.Services
{
    public interface IChatMonitorService
    {
        event EventHandler<ChatMessage>? ChatDetected;
        void Start(int x, int y, int width, int height, int intervalMs = 2000, bool useVision = true, string targetLanguage = "Japanese", bool translateSameLanguage = false);
        void Stop();
        bool IsRunning { get; }
    }

    public class ChatMonitorService : IChatMonitorService
    {
        private readonly IScreenCaptureService _captureService;
        private readonly IVisionService _visionService;
        private System.Timers.Timer? _timer;
        private string _lastDetectedText = string.Empty;
        private string _lastTranslatedText = string.Empty;
        private HashSet<string> _processedMessages = new HashSet<string>();
        private int _captureX;
        private int _captureY;
        private int _captureWidth;
        private int _captureHeight;
        private bool _useVision;
        private string _targetLanguage = "Japanese";
        private bool _translateSameLanguage = false;

        public event EventHandler<ChatMessage>? ChatDetected;
        public bool IsRunning => _timer?.Enabled ?? false;

        public ChatMonitorService(
            IScreenCaptureService captureService,
            IVisionService visionService)
        {
            _captureService = captureService;
            _visionService = visionService;
        }

        public void Start(int x, int y, int width, int height, int intervalMs = 2000, bool useVision = true, string targetLanguage = "Japanese", bool translateSameLanguage = false)
        {
            _captureX = x;
            _captureY = y;
            _captureWidth = width;
            _captureHeight = height;
            _useVision = useVision;
            _targetLanguage = targetLanguage;
            _translateSameLanguage = translateSameLanguage;

            // Clear history on start
            _processedMessages.Clear();
            _lastDetectedText = string.Empty;
            _lastTranslatedText = string.Empty;

            _timer = new System.Timers.Timer(intervalMs);
            _timer.Elapsed += OnTimerElapsed;
            _timer.AutoReset = true;
            _timer.Start();
        }

        public void Stop()
        {
            _timer?.Stop();
            _timer?.Dispose();
            _timer = null;
        }

        private async void OnTimerElapsed(object? sender, ElapsedEventArgs e)
        {
            try
            {
                var bitmap = _captureService.CaptureRegion(_captureX, _captureY, _captureWidth, _captureHeight);
                if (bitmap is null)
                    return;

                using (bitmap)
                {
                    string detectedText;
                    string translatedText;
                    string detectedLanguage = string.Empty;

                    // Recognize and translate directly with Vision API (get both in one call)
                    var result = await _visionService.RecognizeAndTranslateChatAsync(bitmap, _targetLanguage, _translateSameLanguage);
                    
                    // Ignore empty responses
                    if (string.IsNullOrWhiteSpace(result.OriginalText) && 
                        string.IsNullOrWhiteSpace(result.TranslatedText))
                    {
                        System.Diagnostics.Debug.WriteLine("Vision API: No new messages");
                        return;
                    }
                    
                    detectedText = result.OriginalText;
                    translatedText = result.TranslatedText;
                    detectedLanguage = result.DetectedLanguage;
                    
                    // When translateSameLanguage=false, exclude messages in targetLanguage
                    if (!_translateSameLanguage && 
                        !string.IsNullOrWhiteSpace(detectedLanguage) &&
                        detectedLanguage.Equals(_targetLanguage, StringComparison.OrdinalIgnoreCase))
                    {
                        System.Diagnostics.Debug.WriteLine($"Excluding same language message: [{detectedLanguage}] {detectedText} (translateSameLanguage={_translateSameLanguage})");
                        return;
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"Vision API detected: [{detectedLanguage}] [{detectedText}] -> [{translatedText}]");
                    
                    // Normalize (unify spaces and line breaks)
                    var normalizedDetected = NormalizeText(detectedText);
                    var normalizedTranslated = NormalizeText(translatedText);
                    
                    // Duplicate check (judge with 3 conditions)
                    if (normalizedDetected == _lastDetectedText || 
                        normalizedTranslated == _lastTranslatedText ||
                        _processedMessages.Contains(normalizedDetected) ||
                        _processedMessages.Contains(normalizedTranslated))
                    {
                        System.Diagnostics.Debug.WriteLine($"Duplicate message detected: {normalizedDetected}");
                        return;
                    }

                    // Update last message
                    _lastDetectedText = normalizedDetected;
                    _lastTranslatedText = normalizedTranslated;
                    
                    // Add to history (keep maximum 100 items)
                    _processedMessages.Add(normalizedDetected);
                    _processedMessages.Add(normalizedTranslated);
                    
                    if (_processedMessages.Count > 200) // 200 because it doubles with original and translation
                    {
                        // Remove old messages (simple clear)
                        var tempMessages = _processedMessages.Skip(100).ToHashSet();
                        _processedMessages = tempMessages;
                    }

                    var chatMessage = new ChatMessage
                    {
                        OriginalText = detectedText.Trim(),
                        TranslatedText = translatedText.Trim(),
                        DetectedLanguage = detectedLanguage,
                        TextX = result.TextX,
                        TextY = result.TextY,
                        TextWidth = result.TextWidth,
                        TextHeight = result.TextHeight,
                        Timestamp = DateTime.Now,
                        IsFromGame = true
                    };

                    System.Diagnostics.Debug.WriteLine($"New chat detected: [{chatMessage.DetectedLanguage}] position=({result.TextX},{result.TextY}) [{chatMessage.OriginalText}] -> [{chatMessage.TranslatedText}]");
                    ChatDetected?.Invoke(this, chatMessage);
                }
            }
            catch (Exception ex)
            {
                // Log output, etc.
                System.Diagnostics.Debug.WriteLine($"Chat monitor error: {ex.Message}");
            }
        }

        private string NormalizeText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;
            
            // Normalize by unifying spaces and line breaks
            return text
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Trim()
                .ToLowerInvariant(); // Ignore case
        }
    }
}
