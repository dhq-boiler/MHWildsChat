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
        private readonly IOcrService _ocrService;
        private readonly ITranslationService _translationService;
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
            IOcrService ocrService,
            ITranslationService translationService,
            IVisionService visionService)
        {
            _captureService = captureService;
            _ocrService = ocrService;
            _translationService = translationService;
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

            // 開始時に履歴をクリア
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

                    if (_useVision)
                    {
                        // Vision APIで直接認識・翻訳（1回の呼び出しで両方取得）
                        var result = await _visionService.RecognizeAndTranslateChatAsync(bitmap, _targetLanguage, _translateSameLanguage);
                        
                        // 空の応答は無視
                        if (string.IsNullOrWhiteSpace(result.OriginalText) && 
                            string.IsNullOrWhiteSpace(result.TranslatedText))
                        {
                            System.Diagnostics.Debug.WriteLine("Vision API: 新しいメッセージなし");
                            return;
                        }
                        
                        detectedText = result.OriginalText;
                        translatedText = result.TranslatedText;
                        detectedLanguage = result.DetectedLanguage;
                        
                        System.Diagnostics.Debug.WriteLine($"Vision API検出: [{detectedLanguage}] [{detectedText}] -> [{translatedText}]");
                    }
                    else
                    {
                        // 従来のOCR + 翻訳
                        detectedText = await _ocrService.RecognizeTextAsync(bitmap);
                        
                        if (string.IsNullOrWhiteSpace(detectedText))
                            return;
                        
                        // 英語以外は翻訳しない（OCRモードでは英語→日本語のみ対応）
                        translatedText = await _translationService.TranslateToJapaneseAsync(detectedText);
                        
                        System.Diagnostics.Debug.WriteLine($"OCR検出: [{detectedText}] -> [{translatedText}]");
                    }
                    
                    // 正規化（空白、改行を統一）
                    var normalizedDetected = NormalizeText(detectedText);
                    var normalizedTranslated = NormalizeText(translatedText);
                    
                    // 重複チェック（3つの条件で判定）
                    if (normalizedDetected == _lastDetectedText || 
                        normalizedTranslated == _lastTranslatedText ||
                        _processedMessages.Contains(normalizedDetected) ||
                        _processedMessages.Contains(normalizedTranslated))
                    {
                        System.Diagnostics.Debug.WriteLine($"重複メッセージを検出: {normalizedDetected}");
                        return;
                    }

                    // 最後のメッセージを更新
                    _lastDetectedText = normalizedDetected;
                    _lastTranslatedText = normalizedTranslated;
                    
                    // 履歴に追加（最大100件まで保持）
                    _processedMessages.Add(normalizedDetected);
                    _processedMessages.Add(normalizedTranslated);
                    
                    if (_processedMessages.Count > 200) // 原文と翻訳で2倍になるため200
                    {
                        // 古いメッセージを削除（簡易的にクリア）
                        var tempMessages = _processedMessages.Skip(100).ToHashSet();
                        _processedMessages = tempMessages;
                    }

                    var chatMessage = new ChatMessage
                    {
                        OriginalText = detectedText.Trim(),
                        TranslatedText = translatedText.Trim(),
                        DetectedLanguage = detectedLanguage,
                        Timestamp = DateTime.Now,
                        IsFromGame = true
                    };

                    System.Diagnostics.Debug.WriteLine($"新しいチャット検出: [{chatMessage.DetectedLanguage}] [{chatMessage.OriginalText}] -> [{chatMessage.TranslatedText}]");
                    ChatDetected?.Invoke(this, chatMessage);
                }
            }
            catch (Exception ex)
            {
                // ログ出力など
                System.Diagnostics.Debug.WriteLine($"Chat monitor error: {ex.Message}");
            }
        }

        private string NormalizeText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;
            
            // 空白、改行を統一して正規化
            return text
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Trim()
                .ToLowerInvariant(); // 大文字小文字を無視
        }
    }
}
