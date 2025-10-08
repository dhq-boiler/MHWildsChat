using NAudio.Wave;
using OpenAI.Audio;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace MHWildsChat.Services
{
    /// <summary>
    /// OpenAI Whisper APIを使用して音声をテキストに変換するサービス
    /// </summary>
    public class OpenAiAudioTranscriptionService : IAudioTranscriptionService
    {
        private WaveInEvent? _waveIn;
        private MemoryStream? _audioStream;
        private WaveFileWriter? _waveWriter;
        private AudioClient? _audioClient;
        private readonly ITranslationService _translationService;
        
        // 無音検出用
        private DateTime _lastSoundTime;
        private DateTime _firstSoundTime; // 最初に音声が検出された時刻
        private const int SilenceThresholdMs = 2000; // 2秒間無音で自動停止
        private const float SilenceVolumeThreshold = 0.01f; // 音量閾値
        private const int MinimumSpeechDurationMs = 500; // 最小発話時間（0.5秒）
        private System.Threading.Timer? _silenceDetectionTimer;
        private bool _isProcessing = false;
        private readonly object _lockObject = new object(); // スレッドセーフ用のロック
        private bool _hasSoundDetected = false; // 音声が検出されたかどうか
        private bool _isSpeaking = false; // 現在発話中かどうか
        
        // 現在の録音設定を保持
        private string _currentSourceLanguage = "Japanese";
        private string _currentTargetLanguage = "English";
        private int _selectedDeviceNumber = 0; // 選択されたデバイス番号

        public bool IsRecording { get; private set; }

        public event EventHandler<(string OriginalText, string TranslatedText)>? AutoTranscriptionCompleted;

        public OpenAiAudioTranscriptionService(ITranslationService translationService)
        {
            _translationService = translationService;
        }

        /// <summary>
        /// OpenAI APIキーでサービスを初期化
        /// </summary>
        public void Initialize(string apiKey)
        {
            _audioClient = new AudioClient(model: "whisper-1", apiKey: apiKey);
        }

        /// <summary>
        /// 録音を開始
        /// </summary>
        public void StartRecording()
        {
            StartRecording("Japanese", "English");
        }

        /// <summary>
        /// 録音を開始（言語指定付き）
        /// </summary>
        public void StartRecording(string sourceLanguage, string targetLanguage)
        {
            lock (_lockObject)
            {
                if (IsRecording)
                {
                    return;
                }

                if (_audioClient == null)
                {
                    throw new InvalidOperationException("AudioTranscriptionServiceが初期化されていません。先にInitializeメソッドを呼び出してください。");
                }

                try
                {
                    // 言語設定を保存
                    _currentSourceLanguage = sourceLanguage;
                    _currentTargetLanguage = targetLanguage;

                    // WaveInEventを作成（WaveWriterは発話開始時に作成）
                    _waveIn = new WaveInEvent
                    {
                        DeviceNumber = _selectedDeviceNumber, // 選択されたデバイスを使用
                        WaveFormat = new WaveFormat(16000, 1) // 16kHz, モノラル（Whisper推奨）
                    };

                    _lastSoundTime = DateTime.Now;
                    _firstSoundTime = DateTime.MinValue; // 初期化
                    _isProcessing = false;
                    _hasSoundDetected = false; // 録音開始時にリセット
                    _isSpeaking = false; // 発話中フラグをリセット
                    
                    // WaveWriterとAudioStreamはnullのまま（発話開始時に作成）
                    _waveWriter = null;
                    _audioStream = null;

                    _waveIn.DataAvailable += OnDataAvailable;

                    _waveIn.StartRecording();
                    IsRecording = true;

                    // 無音検出タイマーを開始
                    _silenceDetectionTimer = new System.Threading.Timer(
                        CheckSilence, 
                        null, 
                        100, // 100ms後に開始
                        100  // 100msごとにチェック
                    );

                    System.Diagnostics.Debug.WriteLine($"録音開始: {sourceLanguage} → {targetLanguage} (無音待機中)");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"録音開始エラー: {ex.GetType().Name} - {ex.Message}");
                    System.Diagnostics.Debug.WriteLine($"スタックトレース: {ex.StackTrace}");
                    
                    // クリーンアップ
                    CleanupResources();
                    
                    throw new InvalidOperationException($"音声録音の開始に失敗しました: {ex.Message}", ex);
                }
            }
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            lock (_lockObject)
            {
                if (_isProcessing || !IsRecording)
                    return;

                try
                {
                    // 音量レベルをチェック
                    float max = 0;
                    for (int index = 0; index < e.BytesRecorded; index += 2)
                    {
                        short sample = (short)((e.Buffer[index + 1] << 8) | e.Buffer[index]);
                        float sample32 = sample / 32768f;
                        if (Math.Abs(sample32) > max)
                        {
                            max = Math.Abs(sample32);
                        }
                    }

                    // 音が検出されたら
                    if (max > SilenceVolumeThreshold)
                    {
                        _lastSoundTime = DateTime.Now;
                        
                        // 最初の音声検出
                        if (!_isSpeaking)
                        {
                            _isSpeaking = true;
                            _firstSoundTime = DateTime.Now;
                            
                            // 発話開始時にWaveWriterを新規作成
                            if (_waveWriter == null)
                            {
                                _audioStream = new MemoryStream();
                                _waveWriter = new WaveFileWriter(_audioStream, _waveIn!.WaveFormat);
                            }
                            
                            System.Diagnostics.Debug.WriteLine($"発話開始: {max:F4}");
                        }
                        
                        // 発話中の場合のみバッファに書き込む
                        if (_isSpeaking && _waveWriter != null)
                        {
                            _waveWriter.Write(e.Buffer, 0, e.BytesRecorded);
                        }
                        
                        _hasSoundDetected = true;
                    }
                    else
                    {
                        // 無音の場合、発話中でない場合はバッファに書き込まない
                        if (_isSpeaking && _waveWriter != null)
                        {
                            // 発話中は無音部分も書き込む（発話の間の短い無音を保持）
                            _waveWriter.Write(e.Buffer, 0, e.BytesRecorded);
                        }
                        // 発話していない場合はデータを捨てる（何もしない）
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"OnDataAvailable エラー: {ex.GetType().Name} - {ex.Message}");
                }
            }
        }

        private async void CheckSilence(object? state)
        {
            bool shouldStop = false;
            
            lock (_lockObject)
            {
                if (!IsRecording || _isProcessing)
                    return;

                var silenceDuration = (DateTime.Now - _lastSoundTime).TotalMilliseconds;
                
                // 発話中で、無音期間が閾値を超えたら自動停止
                if (_isSpeaking && silenceDuration > SilenceThresholdMs)
                {
                    // 発話時間をチェック（最小発話時間以上の場合のみ送信）
                    var speechDuration = (_lastSoundTime - _firstSoundTime).TotalMilliseconds;
                    
                    if (speechDuration >= MinimumSpeechDurationMs)
                    {
                        System.Diagnostics.Debug.WriteLine($"発話終了: 無音{silenceDuration:F0}ms検出（発話時間: {speechDuration:F0}ms）");
                        
                        // 処理中フラグを立てる
                        _isProcessing = true;
                        shouldStop = true;
                    }
                    else
                    {
                        // 発話時間が短すぎる場合はリセット
                        System.Diagnostics.Debug.WriteLine($"発話時間が短すぎます（{speechDuration:F0}ms < {MinimumSpeechDurationMs}ms）。無音待機に戻ります。");
                        
                        // バッファをクリア
                        if (_waveWriter != null)
                        {
                            _waveWriter.Dispose();
                            _waveWriter = null;
                        }
                        if (_audioStream != null)
                        {
                            _audioStream.Dispose();
                            _audioStream = null;
                        }
                        
                        _isSpeaking = false;
                        _hasSoundDetected = false;
                        _firstSoundTime = DateTime.MinValue;
                    }
                }
            }

            if (shouldStop)
            {
                // ロックの外で非同期処理を実行
                var result = await StopRecordingInternalAsync(_currentSourceLanguage, _currentTargetLanguage);
                
                // イベントを発火して結果を通知
                if (!string.IsNullOrEmpty(result.TranslatedText))
                {
                    AutoTranscriptionCompleted?.Invoke(this, result);
                }
                else
                {
                    // 空の結果の場合も次の録音を開始するためにイベントを発火
                    AutoTranscriptionCompleted?.Invoke(this, (string.Empty, string.Empty));
                }
            }
        }

        /// <summary>
        /// 録音を停止し、音声をテキストに変換して翻訳（手動停止用）
        /// </summary>
        public async Task<(string OriginalText, string TranslatedText)> StopRecordingAndTranscribeAsync(
            string sourceLanguage, 
            string targetLanguage)
        {
            lock (_lockObject)
            {
                if (!IsRecording || _isProcessing)
                {
                    return (string.Empty, string.Empty);
                }

                _isProcessing = true;
            }

            return await StopRecordingInternalAsync(sourceLanguage, targetLanguage);
        }

        /// <summary>
        /// 録音をキャンセルする（送信せずに停止）
        /// </summary>
        public void CancelRecording()
        {
            lock (_lockObject)
            {
                if (!IsRecording)
                {
                    return;
                }

                System.Diagnostics.Debug.WriteLine("録音をキャンセル");

                // タイマーを停止
                _silenceDetectionTimer?.Dispose();
                _silenceDetectionTimer = null;

                // 録音を停止
                try
                {
                    _waveIn?.StopRecording();
                    _waveIn?.Dispose();
                    _waveIn = null;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"録音停止エラー: {ex.Message}");
                }

                // リソースをクリーンアップ
                CleanupResources();
                
                // 音声検出フラグもリセット
                _hasSoundDetected = false;
                _isSpeaking = false;
                _firstSoundTime = DateTime.MinValue;

                System.Diagnostics.Debug.WriteLine("録音キャンセル完了");
            }
        }

        /// <summary>
        /// 内部的に録音を停止して音声認識・翻訳を実行
        /// </summary>
        private async Task<(string OriginalText, string TranslatedText)> StopRecordingInternalAsync(
            string? sourceLanguage = null, 
            string? targetLanguage = null)
        {
            byte[]? audioData = null;

            // ロック内で録音を停止してデータを取得
            lock (_lockObject)
            {
                // タイマーを停止
                _silenceDetectionTimer?.Dispose();
                _silenceDetectionTimer = null;

                if (_waveIn == null || _audioStream == null || _waveWriter == null || _audioClient == null)
                {
                    IsRecording = false;
                    _isProcessing = false;
                    return (string.Empty, string.Empty);
                }

                // デフォルト値を設定
                sourceLanguage ??= _currentSourceLanguage;
                targetLanguage ??= _currentTargetLanguage;

                try
                {
                    // 録音を停止（イベントハンドラの呼び出しを止める）
                    _waveIn.StopRecording();
                    
                    // イベントハンドラを解除
                    _waveIn.DataAvailable -= OnDataAvailable;
                    
                    // イベント処理が完全に終わるまで少し待機
                    System.Threading.Thread.Sleep(100);
                    
                    // WaveWriterをフラッシュ（まだ閉じない）
                    _waveWriter.Flush();

                    IsRecording = false;

                    // 音声データを取得（WaveWriterを閉じる前に）
                    _audioStream.Position = 0;
                    audioData = _audioStream.ToArray();

                    // ここでWaveWriterを閉じる
                    _waveWriter.Dispose();
                    _waveWriter = null;

                    // ストリームを閉じる
                    _audioStream.Dispose();
                    _audioStream = null;
                    
                    // WaveInを破棄
                    _waveIn.Dispose();
                    _waveIn = null;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"録音停止エラー: {ex.Message}");
                    CleanupResources();
                    _isProcessing = false;
                    return (string.Empty, string.Empty);
                }
            }

            // ロックの外で音声認識・翻訳を実行
            try
            {
                // 音声が検出されなかった場合はスキップ
                if (!_hasSoundDetected)
                {
                    System.Diagnostics.Debug.WriteLine("音声が検出されませんでした。音声認識をスキップします。");
                    _isProcessing = false;
                    return (string.Empty, string.Empty);
                }

                if (audioData == null || audioData.Length < 1000) // 最小サイズチェック
                {
                    System.Diagnostics.Debug.WriteLine("音声データが短すぎます");
                    _isProcessing = false;
                    return (string.Empty, string.Empty);
                }

                System.Diagnostics.Debug.WriteLine($"音声認識開始: {audioData.Length} bytes");

                // 一時ファイルに保存（Whisper APIは音声ファイルが必要）
                var tempFile = Path.Combine(Path.GetTempPath(), $"audio_{Guid.NewGuid()}.wav");
                await File.WriteAllBytesAsync(tempFile, audioData);

                try
                {
                    // Whisper APIで音声認識（言語指定）
                    var transcriptionOptions = new AudioTranscriptionOptions
                    {
                        Language = ConvertLanguageCode(sourceLanguage!),
                        ResponseFormat = AudioTranscriptionFormat.Text
                    };

                    var transcription = await _audioClient!.TranscribeAudioAsync(tempFile, transcriptionOptions);
                    var originalText = transcription.Value.Text.Trim();

                    System.Diagnostics.Debug.WriteLine($"認識結果: {originalText}");

                    if (string.IsNullOrWhiteSpace(originalText))
                    {
                        _isProcessing = false;
                        return (string.Empty, string.Empty);
                    }

                    // 翻訳
                    string translatedText;
                    if (sourceLanguage!.Equals(targetLanguage, StringComparison.OrdinalIgnoreCase))
                    {
                        // 同じ言語の場合は翻訳しない
                        translatedText = originalText;
                    }
                    else
                    {
                        translatedText = await _translationService.TranslateAsync(originalText, sourceLanguage!, targetLanguage!);
                    }

                    System.Diagnostics.Debug.WriteLine($"翻訳結果: {translatedText}");

                    _isProcessing = false;
                    return (originalText, translatedText);
                }
                finally
                {
                    // 一時ファイルを削除
                    if (File.Exists(tempFile))
                    {
                        File.Delete(tempFile);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"音声認識エラー: {ex.Message}");
                _isProcessing = false;
                throw;
            }
        }

        /// <summary>
        /// リソースをクリーンアップ
        /// </summary>
        private void CleanupResources()
        {
            _silenceDetectionTimer?.Dispose();
            _silenceDetectionTimer = null;
            
            _waveWriter?.Dispose();
            _waveWriter = null;
            
            _waveIn?.Dispose();
            _waveIn = null;
            
            _audioStream?.Dispose();
            _audioStream = null;
            
            IsRecording = false;
            _isProcessing = false;
        }

        /// <summary>
        /// 言語コードをWhisper APIの形式に変換
        /// </summary>
        private static string ConvertLanguageCode(string language)
        {
            return language.ToLowerInvariant() switch
            {
                "japanese" => "ja",
                "english" => "en",
                "chinese" => "zh",
                "korean" => "ko",
                "spanish" => "es",
                "french" => "fr",
                "german" => "de",
                "italian" => "it",
                "portuguese" => "pt",
                "russian" => "ru",
                _ => "en"
            };
        }

        /// <summary>
        /// 利用可能なオーディオデバイスを取得
        /// </summary>
        public List<AudioDeviceInfo> GetAvailableAudioDevices()
        {
            var devices = new List<AudioDeviceInfo>();
            
            for (int i = 0; i < WaveInEvent.DeviceCount; i++)
            {
                var capabilities = WaveInEvent.GetCapabilities(i);
                devices.Add(new AudioDeviceInfo
                {
                    DeviceNumber = i,
                    DeviceName = capabilities.ProductName,
                    Channels = capabilities.Channels
                });
            }
            
            return devices;
        }

        /// <summary>
        /// 使用するオーディオデバイスを設定
        /// </summary>
        public void SetAudioDevice(int deviceNumber)
        {
            if (deviceNumber < 0 || deviceNumber >= WaveInEvent.DeviceCount)
            {
                throw new ArgumentOutOfRangeException(nameof(deviceNumber), "無効なデバイス番号です。");
            }
            
            _selectedDeviceNumber = deviceNumber;
            System.Diagnostics.Debug.WriteLine($"オーディオデバイスを設定: {deviceNumber}");
        }
    }
}
