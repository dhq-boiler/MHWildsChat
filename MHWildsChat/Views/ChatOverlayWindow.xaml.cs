using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Prism.Mvvm;

namespace MHWildsChat.Views
{
    public class OverlayMessage : BindableBase
    {
        private string _originalText = string.Empty;
        private string _translatedText = string.Empty;
        private double _x;
        private double _y;
        private int _textWidth;
        private int _textHeight;
        private DateTime _createdAt;

        public string OriginalText
        {
            get => _originalText;
            set => SetProperty(ref _originalText, value);
        }

        public string TranslatedText
        {
            get => _translatedText;
            set => SetProperty(ref _translatedText, value);
        }

        public double X
        {
            get => _x;
            set => SetProperty(ref _x, value);
        }

        public double Y
        {
            get => _y;
            set => SetProperty(ref _y, value);
        }

        public int TextWidth
        {
            get => _textWidth;
            set => SetProperty(ref _textWidth, value);
        }

        public int TextHeight
        {
            get => _textHeight;
            set => SetProperty(ref _textHeight, value);
        }

        public DateTime CreatedAt
        {
            get => _createdAt;
            set => SetProperty(ref _createdAt, value);
        }
    }

    public partial class ChatOverlayWindow : Window
    {
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int GWL_EXSTYLE = -20;
        private const int MESSAGE_DISPLAY_DURATION_SECONDS = 10; // メッセージ表示時間（秒）

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        private string _captureRegionInfo = string.Empty;
        private DispatcherTimer _cleanupTimer;
        
        public ObservableCollection<OverlayMessage> OverlayMessages { get; } = new ObservableCollection<OverlayMessage>();

        public string CaptureRegionInfo
        {
            get => _captureRegionInfo;
            set
            {
                _captureRegionInfo = value;
                RaisePropertyChanged(nameof(CaptureRegionInfo));
            }
        }

        public ChatOverlayWindow()
        {
            InitializeComponent();
            DataContext = this;

            // ウィンドウを透過させてクリックを貫通させる
            Loaded += (s, e) =>
            {
                var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                int extendedStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, extendedStyle | WS_EX_TRANSPARENT);
            };

            // 古いメッセージを削除するタイマーを設定（1秒ごとにチェック）
            _cleanupTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _cleanupTimer.Tick += CleanupOldMessages;
            _cleanupTimer.Start();
        }

        private void CleanupOldMessages(object? sender, EventArgs e)
        {
            var now = DateTime.Now;
            var messagesToRemove = OverlayMessages
                .Where(m => (now - m.CreatedAt).TotalSeconds > MESSAGE_DISPLAY_DURATION_SECONDS)
                .ToList();

            foreach (var message in messagesToRemove)
            {
                OverlayMessages.Remove(message);
            }
        }

        // キャプチャ領域を設定（現在は使用しないが互換性のため残す）
        public void SetCaptureRegion(int x, int y, int width, int height)
        {
            // デバッグ情報は不要になったため何もしない
        }

        public void AddOverlayMessage(string original, string translated, int overlayX, int overlayY, int textWidth = 100, int textHeight = 30)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                // 渡された座標は既にオーバーレイウィンドウ内（ゲームウィンドウ基準）の座標
                var relativeX = (double)overlayX;
                var relativeY = (double)overlayY;
                
                var overlayMessage = new OverlayMessage
                {
                    OriginalText = original,
                    TranslatedText = translated,
                    X = relativeX - this.ActualWidth,
                    Y = relativeY - this.ActualHeight,
                    TextWidth = textWidth,
                    TextHeight = textHeight,
                    CreatedAt = DateTime.Now
                };
                
                OverlayMessages.Add(overlayMessage);

                // 最大件数制限は残す（念のため）
                while (OverlayMessages.Count > 10)
                {
                    OverlayMessages.RemoveAt(0);
                }
            });
        }

        public void ClearMessages()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                OverlayMessages.Clear();
            });
        }

        /// <summary>
        /// 画面左下に通知メッセージを表示
        /// </summary>
        public void ShowNotification(string message)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                // 画面左下に配置（ActualWidthとActualHeightを使用）
                var notificationX = 20.0; // 左端から20px
                var notificationY = this.ActualHeight - 80.0; // 下端から80px上

                var overlayMessage = new OverlayMessage
                {
                    OriginalText = message,
                    TranslatedText = "", // 通知メッセージは翻訳テキストを使用しない
                    X = notificationX,
                    Y = notificationY,
                    TextWidth = 400,
                    TextHeight = 50,
                    CreatedAt = DateTime.Now
                };

                OverlayMessages.Add(overlayMessage);

                // 通知メッセージは5秒後に自動削除されるようにタイマーで管理
                var timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(5)
                };
                timer.Tick += (s, e) =>
                {
                    OverlayMessages.Remove(overlayMessage);
                    timer.Stop();
                };
                timer.Start();
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            _cleanupTimer?.Stop();
            base.OnClosed(e);
        }

        private void RaisePropertyChanged(string propertyName)
        {
            System.ComponentModel.PropertyChangedEventHandler? handler = null;
            
            // DataContextがBindableBaseの場合、そのPropertyChangedイベントを発火
            if (DataContext is System.ComponentModel.INotifyPropertyChanged notifyPropertyChanged)
            {
                var field = notifyPropertyChanged.GetType().GetField("PropertyChanged", 
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                handler = field?.GetValue(notifyPropertyChanged) as System.ComponentModel.PropertyChangedEventHandler;
            }
            
            handler?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }
    }
}
