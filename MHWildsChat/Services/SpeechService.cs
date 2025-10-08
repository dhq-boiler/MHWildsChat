using OpenAI.Audio;
using System.ClientModel;
using System.IO;

namespace MHWildsChat.Services
{
    public interface ISpeechService
    {
        Task<string> RecognizeSpeechAsync(byte[] audioData);
    }

    public class OpenAiSpeechService : ISpeechService
    {
        private AudioClient? _client;

        public void Initialize(string apiKey)
        {
            _client = new AudioClient("whisper-1", new ApiKeyCredential(apiKey));
        }

        public async Task<string> RecognizeSpeechAsync(byte[] audioData)
        {
            if (_client == null)
                throw new InvalidOperationException("Speech service not initialized");

            try
            {
                using var stream = new MemoryStream(audioData);
                var result = await _client.TranscribeAudioAsync(stream, "audio.wav");
                return result.Value.Text;
            }
            catch (Exception ex)
            {
                return $"Speech recognition error: {ex.Message}";
            }
        }
    }
}
