using System.Threading.Tasks;

namespace MHWildsChat.Services
{
    /// <summary>
    /// 音声をテキストに変換し、翻訳するサービス
    /// </summary>
    public interface IAudioTranscriptionService
    {
        /// <summary>
        /// 録音を開始する
        /// </summary>
        void StartRecording();

        /// <summary>
        /// 録音を開始する（言語指定付き）
        /// </summary>
        void StartRecording(string sourceLanguage, string targetLanguage);

        /// <summary>
        /// 録音を停止し、音声をテキストに変換して翻訳する
        /// </summary>
        /// <param name="sourceLanguage">音声の言語</param>
        /// <param name="targetLanguage">翻訳先の言語</param>
        /// <returns>元の言語のテキストと翻訳されたテキスト</returns>
        Task<(string OriginalText, string TranslatedText)> StopRecordingAndTranscribeAsync(string sourceLanguage, string targetLanguage);

        /// <summary>
        /// 録音をキャンセルする（送信せずに停止）
        /// </summary>
        void CancelRecording();

        /// <summary>
        /// 録音中かどうか
        /// </summary>
        bool IsRecording { get; }

        /// <summary>
        /// 自動的に音声認識・翻訳が完了したときに発火するイベント
        /// </summary>
        event System.EventHandler<(string OriginalText, string TranslatedText)>? AutoTranscriptionCompleted;

        /// <summary>
        /// 利用可能なオーディオデバイスを取得
        /// </summary>
        System.Collections.Generic.List<AudioDeviceInfo> GetAvailableAudioDevices();

        /// <summary>
        /// 使用するオーディオデバイスを設定
        /// </summary>
        void SetAudioDevice(int deviceNumber);
    }

    /// <summary>
    /// オーディオデバイス情報
    /// </summary>
    public class AudioDeviceInfo
    {
        public int DeviceNumber { get; set; }
        public string DeviceName { get; set; } = string.Empty;
        public int Channels { get; set; }
    }
}
