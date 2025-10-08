using OpenAI.Chat;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace MHWildsChat.Services
{
    public class ChatRecognitionResult
    {
        public string OriginalText { get; set; } = string.Empty;
        public string TranslatedText { get; set; } = string.Empty;
        public string DetectedLanguage { get; set; } = string.Empty; // Detected language
        public int TextX { get; set; } = 0; // Text X coordinate (relative)
        public int TextY { get; set; } = 0; // Text Y coordinate (relative)
        public int TextWidth { get; set; } = 0; // Text width
        public int TextHeight { get; set; } = 0; // Text height
    }

    public interface IVisionService
    {
        Task<ChatRecognitionResult> RecognizeAndTranslateChatAsync(Bitmap image, string targetLanguage = "Japanese", bool translateSameLanguage = false);
    }

    public class OpenAiVisionService : IVisionService
    {
        private ChatClient? _client;
        private string _model = "gpt-4o-mini"; // Default changed to gpt-4o-mini (about 1/17 the cost)

        public void Initialize(string apiKey, string model = "gpt-4o-mini")
        {
            _client = new ChatClient(model, apiKey);
            _model = model;
        }

        public async Task<ChatRecognitionResult> RecognizeAndTranslateChatAsync(Bitmap image, string targetLanguage = "Japanese", bool translateSameLanguage = false)
        {
            if (_client == null)
                throw new InvalidOperationException("Vision service not initialized");

            if (image == null)
                return new ChatRecognitionResult();

            try
            {
                System.Diagnostics.Debug.WriteLine($"=== Vision API call ===");
                System.Diagnostics.Debug.WriteLine($"targetLanguage: {targetLanguage}");
                System.Diagnostics.Debug.WriteLine($"translateSameLanguage: {translateSameLanguage}");

                // Encode Bitmap to Base64
                using var memoryStream = new MemoryStream();
                image.Save(memoryStream, ImageFormat.Png);
                byte[] imageBytes = memoryStream.ToArray();

                var translationInstruction = translateSameLanguage
                    ? $"Always translate to {targetLanguage}, even if the message is already in {targetLanguage}."
                    : $"IMPORTANT: If the detected language IS {targetLanguage}, return EMPTY strings for both original and translated (because we only want to translate OTHER languages to {targetLanguage}). Only process and translate messages that are NOT in {targetLanguage}.";

                System.Diagnostics.Debug.WriteLine($"Translation Instruction: {translationInstruction}");

                // Recognize and translate text with Vision API
                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage($@"You are a specialized multilingual chat message translator for Monster Hunter Wilds game.

TASK:
1. Carefully examine the game chat screenshot
2. Identify ONLY the most recent/newest PLAYER chat message (NOT system messages, NOT notifications)
3. Detect the language of that message
4. **CRITICAL**: {translationInstruction}
5. Extract the original text (only if it's not in {targetLanguage} when translateSameLanguage is false)
6. Carefully measure the position of the text in the image
7. Return the original text, translation, detected language, and exact position in the specified format

CRITICAL RULES:
- Extract ONLY PLAYER chat messages (messages from actual players)
- IGNORE ALL system-generated messages regardless of language, including:
  * Skill activations and deactivations (e.g., ""Skill activated"", ""スキル発動"", ""Effect ended"", ""効果が切れ"")
  * Item notifications and acquisition messages (e.g., ""×1"", ""obtained"", ""入手"")
  * Quest notifications (e.g., ""Quest accepted"", ""クエスト受注"", ""Quest completed"", ""達成"")
  * Target/monster notifications (e.g., ""Target sighted"", ""ターゲット発見"")
  * Supply/shop notifications (e.g., ""Supply post"", ""補給所"", ""Sale"", ""セール"")
  * Food/meal notifications (e.g., ""Meal effect"", ""食事効果"")
  * Party/session notifications (e.g., ""Waiting for players"", ""参加待機"")
  * Material/item names with quantities (e.g., ""Scale ×1"", ""上鱗×1"")
  * Any automated game notifications or UI messages
- Extract ONLY the most recent/latest PLAYER chat message
- Ignore older messages that may be visible in the screenshot
- Do NOT process the same message multiple times
- If the screenshot appears identical to a previous one, return empty strings
- If no new PLAYER chat message is visible, return empty strings
- If translateSameLanguage is FALSE and the message is in {targetLanguage}, return empty strings
- Do NOT include timestamps, usernames, or UI elements in the text
- Do NOT include phrases like 'newest message:', 'latest:', etc.
- Always detect the language accurately (English, Japanese, Chinese, Korean, Spanish, French, German, etc.)
- You MUST provide the approximate position of the chat text as percentages

POSITION MEASUREMENT:
- Carefully observe where the newest chat text is located in the image
- The chat UI in Monster Hunter Wilds typically shows messages aligned to the RIGHT side
- Measure from the LEFT edge of the image (0.0 = far left, 1.0 = far right)
- x: horizontal position of the LEFT edge of the text bounding box
- y: vertical position from top edge (0.0 = top, 1.0 = bottom)
- width: approximate width of the text (0.0 to 1.0)
- height: approximate height of the text (typically 0.03 to 0.1)
- IMPORTANT: If text appears on the right side of the image, x should be a HIGH value (e.g., 0.6-0.9), NOT a low value

OUTPUT FORMAT (STRICT JSON):
{{
  ""original"": ""exact text from the newest PLAYER message in its original language (or empty if should be ignored)"",
  ""translated"": ""{targetLanguage} translation (or empty if should be ignored)"",
  ""detectedLanguage"": ""name of detected language (e.g., English, Japanese, Chinese, Korean, Spanish, etc.)"",
  ""position"": {{
    ""x"": 0.05,
    ""y"": 0.85,
    ""width"": 0.4,
    ""height"": 0.05
  }}
}}

If no PLAYER chat message is detected, OR if the message should be ignored, return:
{{
  ""original"": """",
  ""translated"": """",
  ""detectedLanguage"": """",
  ""position"": {{
    ""x"": 0,
    ""y"": 0,
    ""width"": 0,
    ""height"": 0
  }}
}}"),
                    new UserChatMessage(
                        ChatMessageContentPart.CreateTextPart($"Extract and translate the newest PLAYER chat message to {targetLanguage}. translateSameLanguage={translateSameLanguage}. Return JSON format with EXACT position information."),
                        ChatMessageContentPart.CreateImagePart(new BinaryData(imageBytes), "image/png")
                    )
                };

                var response = await _client.CompleteChatAsync(messages);
                var jsonResponse = response.Value.Content[0].Text.Trim();
                
                // Extract from JSON
                return ParseJsonResponse(jsonResponse, image.Width, image.Height);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Vision API error: {ex.Message}");
                return new ChatRecognitionResult();
            }
        }

        private ChatRecognitionResult ParseJsonResponse(string jsonResponse, int imageWidth, int imageHeight)
        {
            try
            {
                // Remove JSON block markers
                jsonResponse = jsonResponse
                    .Replace("```json", "")
                    .Replace("```", "")
                    .Trim();

                System.Diagnostics.Debug.WriteLine($"Vision API Response: {jsonResponse}");

                // Parse with System.Text.Json
                var jsonDoc = System.Text.Json.JsonDocument.Parse(jsonResponse);
                var root = jsonDoc.RootElement;

                var original = root.GetProperty("original").GetString() ?? string.Empty;
                var translated = root.GetProperty("translated").GetString() ?? string.Empty;
                var detectedLanguage = string.Empty;
                
                // Get detectedLanguage field if exists
                if (root.TryGetProperty("detectedLanguage", out var langElement))
                {
                    detectedLanguage = langElement.GetString() ?? string.Empty;
                }

                // Get position information
                int textX = 0, textY = 0, textWidth = 0, textHeight = 0;
                if (root.TryGetProperty("position", out var posElement))
                {
                    var x = posElement.GetProperty("x").GetDouble();
                    var y = posElement.GetProperty("y").GetDouble();
                    var width = posElement.GetProperty("width").GetDouble();
                    var height = posElement.GetProperty("height").GetDouble();

                    System.Diagnostics.Debug.WriteLine($"Position info (percentage): x={x}, y={y}, width={width}, height={height}");

                    // Convert percentage to pixels
                    textX = (int)(x * imageWidth);
                    textY = (int)(y * imageHeight);
                    textWidth = (int)(width * imageWidth);
                    textHeight = (int)(height * imageHeight);

                    System.Diagnostics.Debug.WriteLine($"Position info (pixels): TextX={textX}, TextY={textY}, TextWidth={textWidth}, TextHeight={textHeight} (image size: {imageWidth}x{imageHeight})");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("Warning: Position information not included");
                }

                // Exclude empty responses or "no new message", etc.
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
                    DetectedLanguage = detectedLanguage.Trim(),
                    TextX = textX,
                    TextY = textY,
                    TextWidth = textWidth,
                    TextHeight = textHeight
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
