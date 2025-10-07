using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using OpenAI.Chat;
using System.ClientModel;

namespace MHWildsChat.Services
{
    public class ChatRecognitionResult
    {
        public string OriginalText { get; set; } = string.Empty;
        public string TranslatedText { get; set; } = string.Empty;
        public string DetectedLanguage { get; set; } = string.Empty; // 検出された言語
    }

    public interface IVisionService
    {
        Task<ChatRecognitionResult> RecognizeAndTranslateChatAsync(Bitmap image, string targetLanguage = "Japanese", bool translateSameLanguage = false);
    }

    public class OpenAiVisionService : IVisionService
    {
        private ChatClient? _client;

        // デフォルトを gpt-4o-mini に変更（約17分の1のコスト）
        public void Initialize(string apiKey, string model = "gpt-4o-mini")
        {
            _client = new ChatClient(model, new ApiKeyCredential(apiKey));
        }

        public async Task<ChatRecognitionResult> RecognizeAndTranslateChatAsync(Bitmap image, string targetLanguage = "Japanese", bool translateSameLanguage = false)
        {
            if (_client == null)
                throw new InvalidOperationException("Vision service not initialized");

            try
            {
                // BitmapをBase64エンコード
                using var memoryStream = new MemoryStream();
                image.Save(memoryStream, ImageFormat.Png);
                byte[] imageBytes = memoryStream.ToArray();

                var translationInstruction = translateSameLanguage
                    ? $"Always translate to {targetLanguage}, even if the message is already in {targetLanguage}"
                    : $"If the detected language is NOT {targetLanguage}, translate it to {targetLanguage}. If it IS {targetLanguage}, keep the translation same as original";

                // Vision APIでテキストを認識・翻訳
                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage($@"You are a specialized multilingual chat message translator for Monster Hunter Wilds game.

TASK:
1. Carefully examine the game chat screenshot
2. Identify ONLY the most recent/newest chat message (usually at the bottom of the chat area)
3. Detect the language of that message
4. Extract the original text
5. {translationInstruction}
6. Return the original text, translation, and detected language in the specified format

CRITICAL RULES:
- Extract ONLY the most recent/latest chat message
- Ignore older messages that may be visible in the screenshot
- Do NOT process the same message multiple times
- If the screenshot appears identical to a previous one, return empty strings
- If no new chat message is visible, return empty strings
- Do NOT include timestamps, usernames, or UI elements
- Do NOT include phrases like 'newest message:', 'latest:', etc.
- Always detect the language accurately (English, Japanese, Chinese, Korean, Spanish, French, German, etc.)

OUTPUT FORMAT (STRICT JSON):
{{
  ""original"": ""exact text from the newest message in its original language"",
  ""translated"": ""{targetLanguage} translation"",
  ""detectedLanguage"": ""name of detected language (e.g., English, Japanese, Chinese, Korean, Spanish, etc.)""
}}

If no new message is detected, return:
{{
  ""original"": """",
  ""translated"": """",
  ""detectedLanguage"": """",
  ""probability"": 0.0
}}"),
                    new UserChatMessage(
                        ChatMessageContentPart.CreateTextPart($"Extract and translate the newest chat message to {targetLanguage}. Return JSON format."),
                        ChatMessageContentPart.CreateImagePart(new BinaryData(imageBytes), "image/png")
                    )
                };

                var response = await _client.CompleteChatAsync(messages);
                var jsonResponse = response.Value.Content[0].Text.Trim();
                
                // JSONから抽出
                return ParseJsonResponse(jsonResponse);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Vision API error: {ex.Message}");
                return new ChatRecognitionResult();
            }
        }

        private ChatRecognitionResult ParseJsonResponse(string jsonResponse)
        {
            try
            {
                // JSONブロックのマーカーを削除
                jsonResponse = jsonResponse
                    .Replace("```json", "")
                    .Replace("```", "")
                    .Trim();

                // System.Text.Jsonで解析
                var jsonDoc = System.Text.Json.JsonDocument.Parse(jsonResponse);
                var root = jsonDoc.RootElement;

                var original = root.GetProperty("original").GetString() ?? string.Empty;
                var translated = root.GetProperty("translated").GetString() ?? string.Empty;
                var detectedLanguage = string.Empty;
                
                // detectedLanguageフィールドがあれば取得
                if (root.TryGetProperty("detectedLanguage", out var langElement))
                {
                    detectedLanguage = langElement.GetString() ?? string.Empty;
                }

                // 空の応答や「no new message」などを除外
                if (string.IsNullOrWhiteSpace(original) || 
                    original.Contains("no new", StringComparison.OrdinalIgnoreCase) ||
                    original.Contains("no message", StringComparison.OrdinalIgnoreCase))
                {
                    return new ChatRecognitionResult();
                }

                return new ChatRecognitionResult
                {
                    OriginalText = original.Trim(),
                    TranslatedText = translated.Trim(),
                    DetectedLanguage = detectedLanguage.Trim()
                };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"JSON parse error: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Response was: {jsonResponse}");
                return new ChatRecognitionResult();
            }
        }
    }
}
