using MHWildsChat.Models;
using MHWildsChat.Services;
using MHWildsChat.Views;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace MHWildsChat.ViewModels
{
    public class MainWindowViewModel : BindableBase
    {
        private readonly IProcessService _processService;
        private readonly IScreenCaptureService _screenCaptureService;
        private readonly ITranslationService _translationService;
        private readonly IChatMonitorService _chatMonitorService;
        private readonly ISettingsService _settingsService;
        private readonly IVisionService _visionService;
        private readonly IAudioTranscriptionService _audioTranscriptionService;

        private string _openAiApiKey = string.Empty;
        private string _processStatus = "Process not detected";
        private int? _processId;
        private int _captureX;
        private int _captureY;
        private int _captureWidth = 400;
        private int _captureHeight = 600;
        private bool _isCapturing;
        private string _inputText = string.Empty;
        private string _selectedVisionModel = "gpt-4o-mini";
        private string _selectedUserLanguage = "Japanese";
        private bool _translateSameLanguage = false; // Whether to translate same language
        private bool _showOverlay = false; // Overlay display ON/OFF
        private ChatOverlayWindow? _overlayWindow;
        private bool _isRecording = false; // Whether voice recording is in progress
        private bool _isContinuousMode = false; // Whether continuous recording mode
        private string _voiceInputLanguage = "Japanese"; // Voice input language
        private string _voiceTargetLanguage = "English"; // Voice translation target language
        private AudioDeviceInfo? _selectedAudioDevice; // Selected audio device

        // List of available models
        public ObservableCollection<VisionModelInfo> AvailableModels { get; } = new ObservableCollection<VisionModelInfo>
        {
            new VisionModelInfo { Name = "gpt-4o-mini", DisplayName = "GPT-4o Mini (Recommended・Low Cost)", Cost = "$0.15/1M tokens" },
            new VisionModelInfo { Name = "gpt-4o", DisplayName = "GPT-4o (High Accuracy・High Cost)", Cost = "$2.50/1M tokens" },
            new VisionModelInfo { Name = "gpt-4-turbo", DisplayName = "GPT-4 Turbo (Highest Accuracy)", Cost = "$10.00/1M tokens" }
        };

        // List of available languages
        public ObservableCollection<LanguageInfo> AvailableLanguages { get; } = new ObservableCollection<LanguageInfo>
        {
            new LanguageInfo { Code = "Japanese", DisplayName = "日本語 (Japanese)" },
            new LanguageInfo { Code = "English", DisplayName = "英語 (English)" },
            new LanguageInfo { Code = "Chinese", DisplayName = "中国語 (Chinese)" },
            new LanguageInfo { Code = "Korean", DisplayName = "韓国語 (Korean)" },
            new LanguageInfo { Code = "Spanish", DisplayName = "スペイン語 (Spanish)" },
            new LanguageInfo { Code = "French", DisplayName = "フランス語 (French)" },
            new LanguageInfo { Code = "German", DisplayName = "ドイツ語 (German)" },
            new LanguageInfo { Code = "Italian", DisplayName = "イタリア語 (Italian)" },
            new LanguageInfo { Code = "Portuguese", DisplayName = "ポルトガル語 (Portuguese)" },
            new LanguageInfo { Code = "Russian", DisplayName = "ロシア語 (Russian)" }
        };

        // List of available audio devices
        public ObservableCollection<AudioDeviceInfo> AvailableAudioDevices { get; } = new ObservableCollection<AudioDeviceInfo>();

        public MainWindowViewModel(
            IProcessService processService,
            IScreenCaptureService screenCaptureService,
            ITranslationService translationService,
            IChatMonitorService chatMonitorService,
            ISettingsService settingsService,
            IVisionService visionService,
            IAudioTranscriptionService audioTranscriptionService)
        {
            _processService = processService;
            _screenCaptureService = screenCaptureService;
            _translationService = translationService;
            _chatMonitorService = chatMonitorService;
            _settingsService = settingsService;
            _visionService = visionService;
            _audioTranscriptionService = audioTranscriptionService;

            ChatMessages = new ObservableCollection<ChatMessage>();

            _chatMonitorService.ChatDetected += OnChatDetected;
            _audioTranscriptionService.AutoTranscriptionCompleted += OnAutoTranscriptionCompleted;

            FindProcessCommand = new DelegateCommand(FindProcess);
            SaveApiKeyCommand = new DelegateCommand(SaveApiKey, CanSaveApiKey)
                .ObservesProperty(() => OpenAiApiKey);
            StartCaptureCommand = new DelegateCommand(StartCapture, CanStartCapture)
                .ObservesProperty(() => ProcessId);
            StopCaptureCommand = new DelegateCommand(StopCapture, () => IsCapturing)
                .ObservesProperty(() => IsCapturing);
            TestCaptureCommand = new DelegateCommand(TestCapture);
            SendMessageCommand = new DelegateCommand(SendMessage, CanSendMessage)
                .ObservesProperty(() => InputText);
            SelectRegionCommand = new DelegateCommand(SelectRegion);
            StartVoiceRecordingCommand = new DelegateCommand(StartVoiceRecording, CanStartVoiceRecording)
                .ObservesProperty(() => IsRecording);

            // Load settings
            LoadSettings();
        }

        public ObservableCollection<ChatMessage> ChatMessages { get; }

        public string OpenAiApiKey
        {
            get => _openAiApiKey;
            set => SetProperty(ref _openAiApiKey, value);
        }

        public string ProcessStatus
        {
            get => _processStatus;
            set => SetProperty(ref _processStatus, value);
        }

        public int? ProcessId
        {
            get => _processId;
            set => SetProperty(ref _processId, value);
        }

        public int CaptureX
        {
            get => _captureX;
            set => SetProperty(ref _captureX, value);
        }

        public int CaptureY
        {
            get => _captureY;
            set => SetProperty(ref _captureY, value);
        }

        public int CaptureWidth
        {
            get => _captureWidth;
            set => SetProperty(ref _captureWidth, value);
        }

        public int CaptureHeight
        {
            get => _captureHeight;
            set => SetProperty(ref _captureHeight, value);
        }

        public bool IsCapturing
        {
            get => _isCapturing;
            set => SetProperty(ref _isCapturing, value);
        }

        public string InputText
        {
            get => _inputText;
            set => SetProperty(ref _inputText, value);
        }

        public string SelectedVisionModel
        {
            get => _selectedVisionModel;
            set
            {
                if (SetProperty(ref _selectedVisionModel, value))
                {
                    // Reinitialize service when model changes
                    if (!string.IsNullOrWhiteSpace(OpenAiApiKey))
                    {
                        ReinitializeVisionService();
                    }
                }
            }
        }

        public string SelectedUserLanguage
        {
            get => _selectedUserLanguage;
            set => SetProperty(ref _selectedUserLanguage, value);
        }

        public bool TranslateSameLanguage
        {
            get => _translateSameLanguage;
            set => SetProperty(ref _translateSameLanguage, value);
        }

        public bool ShowOverlay
        {
            get => _showOverlay;
            set
            {
                if (SetProperty(ref _showOverlay, value))
                {
                    if (value)
                    {
                        ShowOverlayWindow();
                        UpdateOverlayPosition();
                    }
                    else
                    {
                        HideOverlayWindow();
                    }
                }
            }
        }

        public bool IsRecording
        {
            get => _isRecording;
            set => SetProperty(ref _isRecording, value);
        }

        public bool IsContinuousMode
        {
            get => _isContinuousMode;
            set
            {
                if (SetProperty(ref _isContinuousMode, value))
                {
                    if (value)
                    {
                        // Start continuous mode
                        StartContinuousRecording();
                    }
                    else
                    {
                        // Stop continuous mode
                        StopContinuousRecording();
                    }
                }
            }
        }

        public string VoiceInputLanguage
        {
            get => _voiceInputLanguage;
            set => SetProperty(ref _voiceInputLanguage, value);
        }

        public string VoiceTargetLanguage
        {
            get => _voiceTargetLanguage;
            set => SetProperty(ref _voiceTargetLanguage, value);
        }

        public AudioDeviceInfo? SelectedAudioDevice
        {
            get => _selectedAudioDevice;
            set
            {
                if (SetProperty(ref _selectedAudioDevice, value) && value != null)
                {
                    // Set device to service when changed
                    _audioTranscriptionService.SetAudioDevice(value.DeviceNumber);
                    System.Diagnostics.Debug.WriteLine($"Audio device changed: {value.DeviceName}");
                }
            }
        }

        public ICommand FindProcessCommand { get; }
        public ICommand SaveApiKeyCommand { get; }
        public ICommand StartCaptureCommand { get; }
        public ICommand StopCaptureCommand { get; }
        public ICommand TestCaptureCommand { get; }
        public ICommand SendMessageCommand { get; }
        public ICommand SelectRegionCommand { get; }
        public ICommand StartVoiceRecordingCommand { get; }

        private void LoadSettings()
        {
            try
            {
                var settings = _settingsService.LoadSettings();
                
                OpenAiApiKey = settings.OpenAiApiKey;
                SelectedVisionModel = settings.VisionModel ?? "gpt-4o-mini";
                SelectedUserLanguage = settings.UserLanguage ?? "Japanese";
                TranslateSameLanguage = settings.TranslateSameLanguage;
                ShowOverlay = settings.ShowOverlay;
                VoiceInputLanguage = settings.VoiceInputLanguage ?? "Japanese";
                VoiceTargetLanguage = settings.VoiceTargetLanguage ?? "English";
                CaptureX = settings.CaptureX;
                CaptureY = settings.CaptureY;
                CaptureWidth = settings.CaptureWidth > 0 ? settings.CaptureWidth : 400;
                CaptureHeight = settings.CaptureHeight > 0 ? settings.CaptureHeight : 600;

                // Automatically initialize if API key is saved
                if (!string.IsNullOrWhiteSpace(OpenAiApiKey))
                {
                    InitializeServices();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to load settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void InitializeServices()
        {
            try
            {
                if (_translationService is OpenAiTranslationService translationService)
                {
                    translationService.Initialize(OpenAiApiKey);
                }

                if (_audioTranscriptionService is OpenAiAudioTranscriptionService audioService)
                {
                    audioService.Initialize(OpenAiApiKey);
                    
                    // Get audio device list
                    LoadAudioDevices();
                }

                ReinitializeVisionService();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Service initialization error: {ex.Message}");
            }
        }

        private void ReinitializeVisionService()
        {
            try
            {
                if (_visionService is OpenAiVisionService visionService)
                {
                    visionService.Initialize(OpenAiApiKey, SelectedVisionModel);
                    System.Diagnostics.Debug.WriteLine($"Vision model changed to {SelectedVisionModel}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Vision service initialization error: {ex.Message}");
            }
        }

        private void OnChatDetected(object? sender, ChatMessage message)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                ChatMessages.Insert(0, message);
                
                // Limit message count (max 100)
                while (ChatMessages.Count > 100)
                {
                    ChatMessages.RemoveAt(ChatMessages.Count - 1);
                }

                // When overlay display is enabled
                if (ShowOverlay && message.IsFromGame && _overlayWindow != null)
                {
                    var gameProcess = _processService.FindMonsterHunterProcess();
                    if (gameProcess != null && gameProcess.MainWindowHandle != IntPtr.Zero)
                    {
                        if (RegionSelectorWindow.GetWindowRect(gameProcess.MainWindowHandle, out var rect))
                        {
                            // Coordinates returned by LLM are relative coordinates within capture region
                            // Calculate where the capture region's top-left is in the game window
                            int captureRegionLeftInWindow = CaptureX - rect.Left;
                            int captureRegionTopInWindow = CaptureY - rect.Top;

                            // Overlay window is at same position/size as game window
                            // Text's window coordinates = capture region's window position + text's capture region position
                            int overlayX = captureRegionLeftInWindow + message.TextX + captureRegionLeftInWindow + CaptureWidth;
                            int overlayY = captureRegionTopInWindow + message.TextY + captureRegionTopInWindow + CaptureHeight;

                            _overlayWindow.AddOverlayMessage(
                                message.OriginalText,
                                message.TranslatedText,
                                overlayX,
                                overlayY,
                                message.TextWidth,
                                message.TextHeight
                            );
                        }
                    }
                }
            });
        }

        private void FindProcess()
        {
            var process = _processService.FindMonsterHunterProcess();
            if (process != null)
            {
                ProcessId = process.Id;
                ProcessStatus = $"MonsterHunterWilds.exe detected (PID: {process.Id})";
            }
            else
            {
                ProcessId = null;
                ProcessStatus = "MonsterHunterWilds.exe not found";
            }
        }

        private bool CanSaveApiKey()
        {
            return !string.IsNullOrWhiteSpace(OpenAiApiKey);
        }

        private void SaveApiKey()
        {
            try
            {
                InitializeServices();

                // Save settings
                var settings = new AppSettings
                {
                    OpenAiApiKey = OpenAiApiKey,
                    VisionModel = SelectedVisionModel,
                    UserLanguage = SelectedUserLanguage,
                    TranslateSameLanguage = TranslateSameLanguage,
                    ShowOverlay = ShowOverlay,
                    VoiceInputLanguage = VoiceInputLanguage,
                    VoiceTargetLanguage = VoiceTargetLanguage,
                    SelectedAudioDeviceNumber = SelectedAudioDevice?.DeviceNumber ?? 0,
                    CaptureX = CaptureX,
                    CaptureY = CaptureY,
                    CaptureWidth = CaptureWidth,
                    CaptureHeight = CaptureHeight
                };
                _settingsService.SaveSettings(settings);

                MessageBox.Show("API key and settings saved", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save API key: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool CanStartCapture()
        {
            return ProcessId.HasValue && !IsCapturing;
        }

        private void StartCapture()
        {
            IsCapturing = true;
            _chatMonitorService.Start(CaptureX, CaptureY, CaptureWidth, CaptureHeight, 5000, true, SelectedUserLanguage, TranslateSameLanguage); // Changed from 2s to 5s
            
            // Save capture settings
            SaveCaptureSettings();
        }

        private void StopCapture()
        {
            IsCapturing = false;
            _chatMonitorService.Stop();
        }

        private void SaveCaptureSettings()
        {
            try
            {
                var settings = _settingsService.LoadSettings();
                settings.CaptureX = CaptureX;
                settings.CaptureY = CaptureY;
                settings.CaptureWidth = CaptureWidth;
                settings.CaptureHeight = CaptureHeight;
                settings.VisionModel = SelectedVisionModel;
                settings.UserLanguage = SelectedUserLanguage;
                settings.TranslateSameLanguage = TranslateSameLanguage;
                settings.ShowOverlay = ShowOverlay;
                settings.VoiceInputLanguage = VoiceInputLanguage;
                settings.VoiceTargetLanguage = VoiceTargetLanguage;
                settings.SelectedAudioDeviceNumber = SelectedAudioDevice?.DeviceNumber ?? 0;
                _settingsService.SaveSettings(settings);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Capture settings save error: {ex.Message}");
            }
        }

        private async void TestCapture()
        {
            try
            {
                var bitmap = _screenCaptureService.CaptureRegion(CaptureX, CaptureY, CaptureWidth, CaptureHeight);
                if (bitmap is not null)
                {
                    // Text recognition and translation with Vision API
                    var result = await _visionService.RecognizeAndTranslateChatAsync(bitmap, SelectedUserLanguage, TranslateSameLanguage);
                    var resultText = $"【Model Used】\n{SelectedVisionModel}\n\n【Detected Language】\n{result.DetectedLanguage}\n\n【Original Text】\n{result.OriginalText}\n\n【{SelectedUserLanguage} Translation】\n{result.TranslatedText}\n\n【Same Language Translation】\n{(TranslateSameLanguage ? "Enabled" : "Disabled")}";
                    
                    MessageBox.Show(resultText, "Test Capture", MessageBoxButton.OK, MessageBoxImage.Information);
                    bitmap.Dispose();
                }
                else
                {
                    MessageBox.Show("Capture failed", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool CanSendMessage()
        {
            return !string.IsNullOrWhiteSpace(InputText);
        }

        private async void SendMessage()
        {
            try
            {
                // Translate Japanese to English
                var translatedText = await _translationService.TranslateToEnglishAsync(InputText);

                Clipboard.SetText(translatedText);

                // Display "Copied to clipboard: (translatedText)" at bottom-left corner of overlay window
                if (_overlayWindow != null && _overlayWindow.IsVisible)
                {
                    _overlayWindow.ShowNotification($"Copied to clipboard:\n{translatedText}");
                }
                else
                {
                    MessageBox.Show($"Copied to clipboard:\n{translatedText}", "Notification", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                InputText = string.Empty;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Send error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SelectRegion()
        {
            // Get game process
            var gameProcess = _processService.FindMonsterHunterProcess();
            if (gameProcess == null)
            {
                MessageBox.Show(
                    "MonsterHunterWilds.exe not found.\nPlease detect the game process first.",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var selector = new RegionSelectorWindow(gameProcess);
            
            // Minimize window to make game screen easier to see
            var mainWindow = Application.Current.MainWindow;
            var previousState = mainWindow.WindowState;
            mainWindow.WindowState = WindowState.Minimized;

            // Wait a bit before showing region selection window
            Task.Delay(500).ContinueWith(_ =>
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (selector.ShowDialog() == true)
                    {
                        CaptureX = selector.SelectedX;
                        CaptureY = selector.SelectedY;
                        CaptureWidth = selector.SelectedWidth;
                        CaptureHeight = selector.SelectedHeight;

                        // Save region settings
                        SaveCaptureSettings();

                        // Update overlay window position
                        UpdateOverlayPosition();

                        MessageBox.Show(
                            $"Region set:\nX: {CaptureX}, Y: {CaptureY}\nWidth: {CaptureWidth}, Height: {CaptureHeight}",
                            "Region Selection Complete",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }

                    // Restore main window
                    mainWindow.WindowState = previousState;
                    mainWindow.Activate();
                });
            });
        }

        private void ShowOverlayWindow()
        {
            if (_overlayWindow == null)
            {
                _overlayWindow = new ChatOverlayWindow();
            }
        }

        private void HideOverlayWindow()
        {
            if (_overlayWindow != null)
            {
                _overlayWindow.Close();
                _overlayWindow = null;
            }
        }

        private void UpdateOverlayPosition()
        {
            if (_overlayWindow != null)
            {
                var gameProcess = _processService.FindMonsterHunterProcess();
                if (gameProcess != null && gameProcess.MainWindowHandle != IntPtr.Zero)
                {
                    if (RegionSelectorWindow.GetWindowRect(gameProcess.MainWindowHandle, out var rect))
                    {
                        _overlayWindow.Left = rect.Left;
                        _overlayWindow.Top = rect.Top;
                        _overlayWindow.Width = rect.Right - rect.Left;
                        _overlayWindow.Height = rect.Bottom - rect.Top;

                        // Set capture region to overlay (pass as screen coordinates)
                        _overlayWindow.SetCaptureRegion(CaptureX, CaptureY, CaptureWidth, CaptureHeight);

                        // Show after setting position
                        if (!_overlayWindow.IsVisible)
                        {
                            _overlayWindow.Show();
                        }
                    }
                }
            }
        }

        // Voice recording methods
        private bool CanStartVoiceRecording()
        {
            return !IsRecording && !string.IsNullOrWhiteSpace(OpenAiApiKey);
        }

        private void StartVoiceRecording()
        {
            try
            {
                _audioTranscriptionService.StartRecording(VoiceInputLanguage, VoiceTargetLanguage);
                IsRecording = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Recording start error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Start continuous recording mode
        /// </summary>
        private void StartContinuousRecording()
        {
            System.Diagnostics.Debug.WriteLine("Starting continuous recording mode");
            
            if (string.IsNullOrWhiteSpace(OpenAiApiKey))
            {
                MessageBox.Show("API key is not set", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                IsContinuousMode = false;
                return;
            }

            // Start first recording
            StartVoiceRecording();
        }

        /// <summary>
        /// Stop continuous recording mode
        /// </summary>
        private void StopContinuousRecording()
        {
            System.Diagnostics.Debug.WriteLine("Stopping continuous recording mode");
            
            // Cancel recording if in progress
            if (IsRecording)
            {
                _audioTranscriptionService.CancelRecording();
                IsRecording = false;
            }
        }

        private async void StopVoiceRecording()
        {
            try
            {
                IsRecording = false;
                
                // Stop recording and perform speech recognition/translation
                var (originalText, translatedText) = await _audioTranscriptionService.StopRecordingAndTranscribeAsync(
                    VoiceInputLanguage, 
                    VoiceTargetLanguage);

                if (string.IsNullOrWhiteSpace(translatedText))
                {
                    MessageBox.Show("Voice could not be recognized", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // Send to in-game chat
                SendTranscribedTextAsync(originalText, translatedText);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Speech recognition error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Event handler for auto-transcription completion
        /// </summary>
        private async void OnAutoTranscriptionCompleted(object? sender, (string OriginalText, string TranslatedText) result)
        {
            await Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    IsRecording = false;
                    
                    // Send only if result is not empty
                    if (!string.IsNullOrEmpty(result.TranslatedText))
                    {
                        SendTranscribedTextAsync(result.OriginalText, result.TranslatedText);
                    }
                    
                    // Start next recording if continuous mode is enabled
                    if (IsContinuousMode)
                    {
                        System.Diagnostics.Debug.WriteLine("Continuous mode: Starting next recording");
                        await Task.Delay(500); // Wait a bit before starting next recording
                        StartVoiceRecording();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Auto send error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    
                    // Stop continuous mode if error occurs
                    if (IsContinuousMode)
                    {
                        IsContinuousMode = false;
                    }
                }
            });
        }

        /// <summary>
        /// Send transcribed text to in-game chat
        /// </summary>
        private void SendTranscribedTextAsync(string originalText, string translatedText)
        {
            System.Diagnostics.Debug.WriteLine($"Starting voice input send: {translatedText}");
            
            try
            {
                Clipboard.SetText(translatedText);

                // Display "Copied to clipboard: (translatedText)" at bottom-left corner of overlay window
                if (_overlayWindow != null && _overlayWindow.IsVisible)
                {
                    _overlayWindow.ShowNotification($"🎤 Voice input - Copied to clipboard:\n{translatedText}");
                }
                else
                {
                    MessageBox.Show($"🎤 Voice input\nCopied to clipboard:\n{translatedText}", "Notification", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                
                System.Diagnostics.Debug.WriteLine($"Voice input send complete");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Voice input send error: {ex.Message}");
                MessageBox.Show($"In-game chat send error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Load audio device list
        /// </summary>
        private void LoadAudioDevices()
        {
            try
            {
                AvailableAudioDevices.Clear();
                var devices = _audioTranscriptionService.GetAvailableAudioDevices();
                
                foreach (var device in devices)
                {
                    AvailableAudioDevices.Add(device);
                }

                // Restore saved device, or select first device
                var settings = _settingsService.LoadSettings();
                var savedDeviceNumber = settings.SelectedAudioDeviceNumber;
                
                var savedDevice = AvailableAudioDevices.FirstOrDefault(d => d.DeviceNumber == savedDeviceNumber);
                if (savedDevice != null)
                {
                    SelectedAudioDevice = savedDevice;
                }
                else if (AvailableAudioDevices.Count > 0)
                {
                    SelectedAudioDevice = AvailableAudioDevices[0];
                }

                System.Diagnostics.Debug.WriteLine($"Detected {devices.Count} audio devices");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Audio device loading error: {ex.Message}");
            }
        }
    }

    // Class to hold model information
    public class VisionModelInfo
    {
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Cost { get; set; } = string.Empty;
    }

    // Class to hold language information
    public class LanguageInfo
    {
        public string Code { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
    }
}
