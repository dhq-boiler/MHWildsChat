using NAudio.Wave;
using OpenAI.Audio;
using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace MHWildsChat.Services
{
    /// <summary>
    /// Service to convert speech to text using OpenAI Whisper API
    /// </summary>
    public class OpenAiAudioTranscriptionService : IAudioTranscriptionService
    {
        private WaveInEvent? _waveIn;
        private MemoryStream? _audioStream;
        private WaveFileWriter? _waveWriter;
        private AudioClient? _audioClient;
        private readonly ITranslationService _translationService;
        
        // For silence detection
        private DateTime _lastSoundTime;
        private DateTime _firstSoundTime; // Time when sound was first detected
        private const int SilenceThresholdMs = 2000; // Auto-stop after 2 seconds of silence
        private const float SilenceVolumeThreshold = 0.01f; // Volume threshold
        private const int MinimumSpeechDurationMs = 500; // Minimum speech duration (0.5 seconds)
        private System.Threading.Timer? _silenceDetectionTimer;
        private bool _isProcessing = false;
        private readonly object _lockObject = new object(); // Lock for thread safety
        private bool _hasSoundDetected = false; // Whether sound has been detected
        private bool _isSpeaking = false; // Whether currently speaking
        
        // Hold current recording settings
        private string _currentSourceLanguage = "Japanese";
        private string _currentTargetLanguage = "English";
        private int _selectedDeviceNumber = 0; // Selected device number

        public bool IsRecording { get; private set; }

        public event EventHandler<(string OriginalText, string TranslatedText)>? AutoTranscriptionCompleted;

        public OpenAiAudioTranscriptionService(ITranslationService translationService)
        {
            _translationService = translationService;
        }

        /// <summary>
        /// Initialize service with OpenAI API key
        /// </summary>
        public void Initialize(string apiKey)
        {
            _audioClient = new AudioClient(model: "whisper-1", apiKey: apiKey);
        }

        /// <summary>
        /// Start recording
        /// </summary>
        public void StartRecording()
        {
            StartRecording("Japanese", "English");
        }

        /// <summary>
        /// Start recording with language specification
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
                    throw new InvalidOperationException("AudioTranscriptionService is not initialized. Please call Initialize method first.");
                }

                try
                {
                    // Save language settings
                    _currentSourceLanguage = sourceLanguage;
                    _currentTargetLanguage = targetLanguage;

                    // Create WaveInEvent (WaveWriter will be created when speech starts)
                    _waveIn = new WaveInEvent
                    {
                        DeviceNumber = _selectedDeviceNumber, // Use selected device
                        WaveFormat = new WaveFormat(16000, 1) // 16kHz, Mono (Whisper recommended)
                    };

                    _lastSoundTime = DateTime.Now;
                    _firstSoundTime = DateTime.MinValue; // Initialize
                    _isProcessing = false;
                    _hasSoundDetected = false; // Reset on recording start
                    _isSpeaking = false; // Reset speaking flag
                    
                    // WaveWriter and AudioStream remain null (will be created when speech starts)
                    _waveWriter = null;
                    _audioStream = null;

                    _waveIn.DataAvailable += OnDataAvailable;

                    _waveIn.StartRecording();
                    IsRecording = true;

                    // Start silence detection timer
                    _silenceDetectionTimer = new System.Threading.Timer(
                        CheckSilence, 
                        null, 
                        100, // Start after 100ms
                        100  // Check every 100ms
                    );

                    System.Diagnostics.Debug.WriteLine($"Recording started: {sourceLanguage} Å® {targetLanguage} (waiting for silence)");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Recording start error: {ex.GetType().Name} - {ex.Message}");
                    System.Diagnostics.Debug.WriteLine($"Stack trace: {ex.StackTrace}");
                    
                    // Cleanup
                    CleanupResources();
                    
                    throw new InvalidOperationException($"Failed to start audio recording: {ex.Message}", ex);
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
                    // Check volume level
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

                    // When sound is detected
                    if (max > SilenceVolumeThreshold)
                    {
                        _lastSoundTime = DateTime.Now;
                        
                        // First sound detection
                        if (!_isSpeaking)
                        {
                            _isSpeaking = true;
                            _firstSoundTime = DateTime.Now;
                            
                            // Create new WaveWriter when speech starts
                            if (_waveWriter == null)
                            {
                                _audioStream = new MemoryStream();
                                _waveWriter = new WaveFileWriter(_audioStream, _waveIn!.WaveFormat);
                            }
                            
                            System.Diagnostics.Debug.WriteLine($"Speech started: {max:F4}");
                        }
                        
                        // Write to buffer only while speaking
                        if (_isSpeaking && _waveWriter != null)
                        {
                            _waveWriter.Write(e.Buffer, 0, e.BytesRecorded);
                        }
                        
                        _hasSoundDetected = true;
                    }
                    else
                    {
                        // Don't write to buffer if not speaking or silence
                        if (_isSpeaking && _waveWriter != null)
                        {
                            // While speaking, also write silence parts (to preserve short pauses in speech)
                            _waveWriter.Write(e.Buffer, 0, e.BytesRecorded);
                        }
                        // Discard data when not speaking (do nothing)
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"OnDataAvailable error: {ex.GetType().Name} - {ex.Message}");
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
                
                // Auto-stop when speaking and silence duration exceeds threshold
                if (_isSpeaking && silenceDuration > SilenceThresholdMs)
                {
                    // Check speech duration (only send if above minimum speech duration)
                    var speechDuration = (_lastSoundTime - _firstSoundTime).TotalMilliseconds;
                    
                    if (speechDuration >= MinimumSpeechDurationMs)
                    {
                        System.Diagnostics.Debug.WriteLine($"Speech ended: {silenceDuration:F0}ms silence detected (speech duration: {speechDuration:F0}ms)");
                        
                        // Set processing flag
                        _isProcessing = true;
                        shouldStop = true;
                    }
                    else
                    {
                        // Reset if speech duration is too short
                        System.Diagnostics.Debug.WriteLine($"Speech duration too short ({speechDuration:F0}ms < {MinimumSpeechDurationMs}ms). Returning to silence wait.");
                        
                        // Clear buffer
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
                // Execute async processing outside of lock
                var result = await StopRecordingInternalAsync(_currentSourceLanguage, _currentTargetLanguage);
                
                // Fire event to notify result
                if (!string.IsNullOrEmpty(result.TranslatedText))
                {
                    AutoTranscriptionCompleted?.Invoke(this, result);
                }
                else
                {
                    // Fire event even for empty results to start next recording
                    AutoTranscriptionCompleted?.Invoke(this, (string.Empty, string.Empty));
                }
            }
        }

        /// <summary>
        /// Stop recording and convert speech to text with translation (for manual stop)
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
        /// Cancel recording (stop without sending)
        /// </summary>
        public void CancelRecording()
        {
            lock (_lockObject)
            {
                if (!IsRecording)
                {
                    return;
                }

                System.Diagnostics.Debug.WriteLine("Canceling recording");

                // Stop timer
                _silenceDetectionTimer?.Dispose();
                _silenceDetectionTimer = null;

                // Stop recording
                try
                {
                    _waveIn?.StopRecording();
                    _waveIn?.Dispose();
                    _waveIn = null;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Recording stop error: {ex.Message}");
                }

                // Cleanup resources
                CleanupResources();
                
                // Reset sound detection flag
                _hasSoundDetected = false;
                _isSpeaking = false;
                _firstSoundTime = DateTime.MinValue;

                System.Diagnostics.Debug.WriteLine("Recording cancel completed");
            }
        }

        /// <summary>
        /// Internally stop recording and perform speech recognition and translation
        /// </summary>
        private async Task<(string OriginalText, string TranslatedText)> StopRecordingInternalAsync(
            string? sourceLanguage = null, 
            string? targetLanguage = null)
        {
            byte[]? audioData = null;

            // Stop recording and get data within lock
            lock (_lockObject)
            {
                // Stop timer
                _silenceDetectionTimer?.Dispose();
                _silenceDetectionTimer = null;

                if (_waveIn == null || _audioStream == null || _waveWriter == null || _audioClient == null)
                {
                    IsRecording = false;
                    _isProcessing = false;
                    return (string.Empty, string.Empty);
                }

                // Set default values
                sourceLanguage ??= _currentSourceLanguage;
                targetLanguage ??= _currentTargetLanguage;

                try
                {
                    // Stop recording (stop event handler calls)
                    _waveIn.StopRecording();
                    
                    // Unsubscribe event handler
                    _waveIn.DataAvailable -= OnDataAvailable;
                    
                    // Wait a bit for event processing to complete
                    System.Threading.Thread.Sleep(100);
                    
                    // Flush WaveWriter (don't close yet)
                    _waveWriter.Flush();

                    IsRecording = false;

                    // Get audio data (before closing WaveWriter)
                    _audioStream.Position = 0;
                    audioData = _audioStream.ToArray();

                    // Close WaveWriter here
                    _waveWriter.Dispose();
                    _waveWriter = null;

                    // Close stream
                    _audioStream.Dispose();
                    _audioStream = null;
                    
                    // Dispose WaveIn
                    _waveIn.Dispose();
                    _waveIn = null;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Recording stop error: {ex.Message}");
                    CleanupResources();
                    _isProcessing = false;
                    return (string.Empty, string.Empty);
                }
            }

            // Perform speech recognition and translation outside of lock
            try
            {
                // Skip if no sound was detected
                if (!_hasSoundDetected)
                {
                    System.Diagnostics.Debug.WriteLine("No sound detected. Skipping speech recognition.");
                    _isProcessing = false;
                    return (string.Empty, string.Empty);
                }

                if (audioData == null || audioData.Length < 1000) // Minimum size check
                {
                    System.Diagnostics.Debug.WriteLine("Audio data too short");
                    _isProcessing = false;
                    return (string.Empty, string.Empty);
                }

                System.Diagnostics.Debug.WriteLine($"Starting speech recognition: {audioData.Length} bytes");

                // Save to temp file (Whisper API requires audio file)
                var tempFile = Path.Combine(Path.GetTempPath(), $"audio_{Guid.NewGuid()}.wav");
                await File.WriteAllBytesAsync(tempFile, audioData);

                try
                {
                    // Speech recognition with Whisper API (language specification)
                    var transcriptionOptions = new AudioTranscriptionOptions
                    {
                        Language = ConvertLanguageCode(sourceLanguage!),
                        ResponseFormat = AudioTranscriptionFormat.Text
                    };

                    var transcription = await _audioClient!.TranscribeAudioAsync(tempFile, transcriptionOptions);
                    var originalText = transcription.Value.Text.Trim();

                    System.Diagnostics.Debug.WriteLine($"Recognition result: {originalText}");

                    if (string.IsNullOrWhiteSpace(originalText))
                    {
                        _isProcessing = false;
                        return (string.Empty, string.Empty);
                    }

                    // Translation
                    string translatedText;
                    if (sourceLanguage!.Equals(targetLanguage, StringComparison.OrdinalIgnoreCase))
                    {
                        // Do not translate if same language
                        translatedText = originalText;
                    }
                    else
                    {
                        translatedText = await _translationService.TranslateAsync(originalText, sourceLanguage!, targetLanguage!);
                    }

                    System.Diagnostics.Debug.WriteLine($"Translation result: {translatedText}");

                    _isProcessing = false;
                    return (originalText, translatedText);
                }
                finally
                {
                    // Delete temp file
                    if (File.Exists(tempFile))
                    {
                        File.Delete(tempFile);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Speech recognition error: {ex.Message}");
                _isProcessing = false;
                throw;
            }
        }

        /// <summary>
        /// Cleanup resources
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
        /// Convert language code to Whisper API format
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
        /// Get available audio devices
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
        /// Set audio device to use
        /// </summary>
        public void SetAudioDevice(int deviceNumber)
        {
            if (deviceNumber < 0 || deviceNumber >= WaveInEvent.DeviceCount)
            {
                throw new ArgumentOutOfRangeException(nameof(deviceNumber), "Invalid device number.");
            }
            
            _selectedDeviceNumber = deviceNumber;
            System.Diagnostics.Debug.WriteLine($"Audio device set: {deviceNumber}");
        }
    }
}
