using MHWildsChat.Models;
using MHWildsChat.Services;
using MHWildsChat.Views;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Collections.ObjectModel;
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
        private readonly IKeyboardInputService _keyboardInputService;
        private readonly ISettingsService _settingsService;
        private readonly IVisionService _visionService;

        private string _openAiApiKey = string.Empty;
        private string _processStatus = "プロセス未検出";
        private int? _processId;
        private int _captureX;
        private int _captureY;
        private int _captureWidth = 400;
        private int _captureHeight = 600;
        private bool _isCapturing;
        private string _inputText = string.Empty;
        private string _selectedVisionModel = "gpt-4o-mini";
        private string _selectedUserLanguage = "Japanese";
        private bool _translateSameLanguage = false; // 同じ言語も翻訳するかどうか
        private bool _showOverlay = false; // オーバーレイ表示ON/OFF
        private ChatOverlayWindow? _overlayWindow;

        // 利用可能なモデルのリスト
        public ObservableCollection<VisionModelInfo> AvailableModels { get; } = new ObservableCollection<VisionModelInfo>
        {
            new VisionModelInfo { Name = "gpt-4o-mini", DisplayName = "GPT-4o Mini (推奨・低コスト)", Cost = "$0.15/1M tokens" },
            new VisionModelInfo { Name = "gpt-4o", DisplayName = "GPT-4o (高精度・高コスト)", Cost = "$2.50/1M tokens" },
            new VisionModelInfo { Name = "gpt-4-turbo", DisplayName = "GPT-4 Turbo (最高精度)", Cost = "$10.00/1M tokens" }
        };

        // 利用可能な言語のリスト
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

        public MainWindowViewModel(
            IProcessService processService,
            IScreenCaptureService screenCaptureService,
            ITranslationService translationService,
            IChatMonitorService chatMonitorService,
            IKeyboardInputService keyboardInputService,
            ISettingsService settingsService,
            IVisionService visionService)
        {
            _processService = processService;
            _screenCaptureService = screenCaptureService;
            _translationService = translationService;
            _chatMonitorService = chatMonitorService;
            _keyboardInputService = keyboardInputService;
            _settingsService = settingsService;
            _visionService = visionService;

            ChatMessages = new ObservableCollection<ChatMessage>();

            _chatMonitorService.ChatDetected += OnChatDetected;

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

            // 設定を読み込み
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
                    // モデル変更時にサービスを再初期化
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

        public ICommand FindProcessCommand { get; }
        public ICommand SaveApiKeyCommand { get; }
        public ICommand StartCaptureCommand { get; }
        public ICommand StopCaptureCommand { get; }
        public ICommand TestCaptureCommand { get; }
        public ICommand SendMessageCommand { get; }
        public ICommand SelectRegionCommand { get; }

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
                CaptureX = settings.CaptureX;
                CaptureY = settings.CaptureY;
                CaptureWidth = settings.CaptureWidth > 0 ? settings.CaptureWidth : 400;
                CaptureHeight = settings.CaptureHeight > 0 ? settings.CaptureHeight : 600;

                // APIキーが保存されている場合は自動的に初期化
                if (!string.IsNullOrWhiteSpace(OpenAiApiKey))
                {
                    InitializeServices();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"設定の読み込みに失敗しました: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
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

                ReinitializeVisionService();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"サービス初期化エラー: {ex.Message}");
            }
        }

        private void ReinitializeVisionService()
        {
            try
            {
                if (_visionService is OpenAiVisionService visionService)
                {
                    visionService.Initialize(OpenAiApiKey, SelectedVisionModel);
                    System.Diagnostics.Debug.WriteLine($"Vision モデルを {SelectedVisionModel} に変更しました");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Vision サービス初期化エラー: {ex.Message}");
            }
        }

        private void OnChatDetected(object? sender, ChatMessage message)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                ChatMessages.Insert(0, message);
                
                // メッセージ数を制限（最大100件）
                while (ChatMessages.Count > 100)
                {
                    ChatMessages.RemoveAt(ChatMessages.Count - 1);
                }

                // オーバーレイ表示が有効な場合
                if (ShowOverlay && message.IsFromGame && _overlayWindow != null)
                {
                    var gameProcess = _processService.FindMonsterHunterProcess();
                    if (gameProcess != null && gameProcess.MainWindowHandle != IntPtr.Zero)
                    {
                        if (RegionSelectorWindow.GetWindowRect(gameProcess.MainWindowHandle, out var rect))
                        {
                            // LLMが返した座標はキャプチャ領域内の相対座標
                            // キャプチャ領域の左上がゲームウィンドウのどこにあるか計算
                            int captureRegionLeftInWindow = CaptureX - rect.Left;
                            int captureRegionTopInWindow = CaptureY - rect.Top;

                            // オーバーレイウィンドウはゲームウィンドウと同じ位置・サイズ
                            // テキストのウィンドウ内座標 = キャプチャ領域のウィンドウ内位置 + テキストのキャプチャ領域内位置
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
                ProcessStatus = $"MonsterHunterWilds.exe 検出 (PID: {process.Id})";
            }
            else
            {
                ProcessId = null;
                ProcessStatus = "MonsterHunterWilds.exeが見つかりません";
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

                // 設定を保存
                var settings = new AppSettings
                {
                    OpenAiApiKey = OpenAiApiKey,
                    VisionModel = SelectedVisionModel,
                    UserLanguage = SelectedUserLanguage,
                    TranslateSameLanguage = TranslateSameLanguage,
                    ShowOverlay = ShowOverlay,
                    CaptureX = CaptureX,
                    CaptureY = CaptureY,
                    CaptureWidth = CaptureWidth,
                    CaptureHeight = CaptureHeight
                };
                _settingsService.SaveSettings(settings);

                MessageBox.Show("APIキーと設定を保存しました", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"APIキーの保存に失敗しました: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool CanStartCapture()
        {
            return ProcessId.HasValue && !IsCapturing;
        }

        private void StartCapture()
        {
            IsCapturing = true;
            _chatMonitorService.Start(CaptureX, CaptureY, CaptureWidth, CaptureHeight, 5000, true, SelectedUserLanguage, TranslateSameLanguage); // 2秒→5秒に変更
            
            // キャプチャ設定を保存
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
                _settingsService.SaveSettings(settings);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"キャプチャ設定の保存エラー: {ex.Message}");
            }
        }

        private async void TestCapture()
        {
            try
            {
                var bitmap = _screenCaptureService.CaptureRegion(CaptureX, CaptureY, CaptureWidth, CaptureHeight);
                if (bitmap is not null)
                {
                    // Vision APIでテキスト認識と翻訳
                    var result = await _visionService.RecognizeAndTranslateChatAsync(bitmap, SelectedUserLanguage, TranslateSameLanguage);
                    var resultText = $"【使用モデル】\n{SelectedVisionModel}\n\n【検出言語】\n{result.DetectedLanguage}\n\n【原文】\n{result.OriginalText}\n\n【{SelectedUserLanguage}翻訳】\n{result.TranslatedText}\n\n【同言語翻訳】\n{(TranslateSameLanguage ? "有効" : "無効")}";
                    
                    MessageBox.Show(resultText, "テストキャプチャ", MessageBoxButton.OK, MessageBoxImage.Information);
                    bitmap.Dispose();
                }
                else
                {
                    MessageBox.Show("キャプチャに失敗しました", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"エラー: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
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
                // 日本語を英語に翻訳
                var translatedText = await _translationService.TranslateToEnglishAsync(InputText);

                // ゲーム内チャットに送信
                _keyboardInputService.SendText(translatedText);
                await Task.Delay(100);
                _keyboardInputService.PressEnter();

                // チャットリストに追加
                var message = new ChatMessage
                {
                    OriginalText = InputText,
                    TranslatedText = translatedText,
                    Timestamp = DateTime.Now,
                    IsFromGame = false
                };

                ChatMessages.Insert(0, message);
                InputText = string.Empty;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"送信エラー: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SelectRegion()
        {
            // ゲームプロセスを取得
            var gameProcess = _processService.FindMonsterHunterProcess();
            if (gameProcess == null)
            {
                MessageBox.Show(
                    "MonsterHunterWilds.exeが見つかりません。\n先にゲームプロセスを検出してください。",
                    "エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var selector = new RegionSelectorWindow(gameProcess);
            
            // ウィンドウを最小化してゲーム画面を見やすくする
            var mainWindow = Application.Current.MainWindow;
            var previousState = mainWindow.WindowState;
            mainWindow.WindowState = WindowState.Minimized;

            // 少し待ってから領域選択ウィンドウを表示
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

                        // 領域設定を保存
                        SaveCaptureSettings();

                        // オーバーレイウィンドウの位置も更新
                        UpdateOverlayPosition();

                        MessageBox.Show(
                            $"領域を設定しました:\nX: {CaptureX}, Y: {CaptureY}\n幅: {CaptureWidth}, 高さ: {CaptureHeight}",
                            "領域選択完了",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }

                    // メインウィンドウを元に戻す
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

                        // キャプチャ領域をオーバーレイに設定（スクリーン座標として渡す）
                        _overlayWindow.SetCaptureRegion(CaptureX, CaptureY, CaptureWidth, CaptureHeight);

                        // 位置設定後に表示
                        if (!_overlayWindow.IsVisible)
                        {
                            _overlayWindow.Show();
                        }
                    }
                }
            }
        }
    }

    // モデル情報を保持するクラス
    public class VisionModelInfo
    {
        public string Name { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string Cost { get; set; } = string.Empty;
    }

    // 言語情報を保持するクラス
    public class LanguageInfo
    {
        public string Code { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
    }
}
