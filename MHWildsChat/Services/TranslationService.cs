using OpenAI.Chat;
using System.ClientModel;

namespace MHWildsChat.Services
{
    public interface ITranslationService
    {
        Task<string> TranslateToJapaneseAsync(string englishText);
        Task<string> TranslateToEnglishAsync(string japaneseText);
        Task<string> TranslateAsync(string text, string sourceLanguage, string targetLanguage);
    }

    public class OpenAiTranslationService : ITranslationService
    {
        private ChatClient? _client;
        private string _model = "gpt-4o-mini";

        public void Initialize(string apiKey, string model = "gpt-4o-mini")
        {
            _client = new ChatClient(model, new ApiKeyCredential(apiKey));
            _model = model;
        }

        public async Task<string> TranslateToJapaneseAsync(string englishText)
        {
            if (_client == null)
                throw new InvalidOperationException("Translation service not initialized");

            if (string.IsNullOrWhiteSpace(englishText))
                return string.Empty;

            try
            {
                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage("You are a translator. Translate the given English text to Japanese. Return only the translation without any explanation."),
                    new UserChatMessage(englishText)
                };

                var response = await _client.CompleteChatAsync(messages);
                return response.Value.Content[0].Text;
            }
            catch (Exception ex)
            {
                return $"Translation error: {ex.Message}";
            }
        }

        public async Task<string> TranslateToEnglishAsync(string japaneseText)
        {
            if (_client == null)
                throw new InvalidOperationException("Translation service not initialized");

            if (string.IsNullOrWhiteSpace(japaneseText))
                return string.Empty;

            try
            {
                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage("You are a translator. Translate the given Japanese text to English. Return only the translation without any explanation."),
                    new UserChatMessage(japaneseText)
                };

                var response = await _client.CompleteChatAsync(messages);
                return response.Value.Content[0].Text;
            }
            catch (Exception ex)
            {
                return $"Translation error: {ex.Message}";
            }
        }

        public async Task<string> TranslateAsync(string text, string sourceLanguage, string targetLanguage)
        {
            if (_client == null)
                throw new InvalidOperationException("Translation service not initialized");

            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            try
            {
                var messages = new List<ChatMessage>
                {
                    new SystemChatMessage($"You are a translator. Translate the given {sourceLanguage} text to {targetLanguage}. Return only the translation without any explanation."),
                    new UserChatMessage(text)
                };

                var response = await _client.CompleteChatAsync(messages);
                return response.Value.Content[0].Text;
            }
            catch (Exception ex)
            {
                return $"Translation error: {ex.Message}";
            }
        }
    }
}
